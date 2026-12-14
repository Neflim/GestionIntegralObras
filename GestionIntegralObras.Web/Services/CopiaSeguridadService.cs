using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using GestionIntegralObras.Web.Data;
using Microsoft.Data.SqlClient;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Services
{
    /// <summary>
    /// Arma una copia de seguridad descargable usando solo consultas de lectura, por lo que
    /// funciona también en un hosting donde no se permite hacer BACKUP de SQL Server.
    /// </summary>
    public class CopiaSeguridadService
    {
        // En este orden se pueden volver a cargar sin romper las relaciones entre tablas
        private static readonly string[] Tablas =
        {
            "Roles", "Usuarios", "Trabajadores", "Obras",
            "CategoriasHerramientas", "Herramientas", "EntregasHerramientas", "DevolucionesHerramientas",
            "CategoriasMateriales", "UnidadesMedida", "Proveedores", "Materiales", "MovimientosMateriales",
            "Asistencias", "ViandasJornada", "EntregasViandas", "Auditoria"
        };

        // Tablas que se crean vacías al restaurar y no hace falta copiar: OperacionesApp solo
        // recuerda por 30 días los envíos del celular para no cargarlos dos veces
        private static readonly string[] TablasTemporales = { "OperacionesApp" };

        private const int FilasPorLote = 500;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly Conexion _conexion;

        public CopiaSeguridadService(Conexion conexion)
        {
            _conexion = conexion;
        }

        private sealed class TablaCopiada
        {
            public string Nombre = string.Empty;
            public bool TieneIdentidad;
            public List<string> Columnas = new();
            public List<string> Tipos = new();
            public List<object[]> Filas = new();
        }

        public async Task<DateTime?> UltimaDescargaAsync()
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT MAX(FechaHora) FROM dbo.Auditoria WHERE Modulo = 'Copias' AND Accion = 'Descarga'", conn);
            return await cmd.ExecuteScalarAsync() as DateTime?;
        }

        /// <summary>Devuelve un ZIP con el script para restaurar, los datos en Excel y las instrucciones.</summary>
        public async Task<byte[]> CrearAsync()
        {
            var (tablas, sinCopiar) = await LeerTablasAsync();
            var script = CrearScript(tablas);
            var excel = CrearExcel(tablas);
            var instrucciones = CrearInstrucciones(tablas, sinCopiar);

            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                Agregar(zip, "restaurar.sql", ConMarcaUtf8(script));
                Agregar(zip, "datos.xlsx", excel);
                Agregar(zip, "LEEME.txt", ConMarcaUtf8(instrucciones));
            }
            return ms.ToArray();
        }

        private async Task<(List<TablaCopiada> Tablas, List<string> SinCopiar)> LeerTablasAsync()
        {
            using var conn = await _conexion.AbrirConexionAsync();
            // La transacción evita que la copia quede a medias si alguien guarda algo mientras se lee
            using var tx = conn.BeginTransaction(IsolationLevel.Serializable);

            var existentes = new List<string>();
            using (var cmd = new SqlCommand("SELECT name FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo') AND name <> 'sysdiagrams'", conn, tx))
            using (var r = await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync()) existentes.Add(r.GetString(0));
            }

            var faltan = Tablas.Where(t => !existentes.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();
            if (faltan.Count > 0)
                throw new InvalidOperationException("La base de datos no tiene estas tablas: " + string.Join(", ", faltan));

            var tablas = new List<TablaCopiada>();
            foreach (var nombre in Tablas)
            {
                var tabla = new TablaCopiada { Nombre = nombre };

                using (var cmd = new SqlCommand("SELECT ISNULL(OBJECTPROPERTY(OBJECT_ID(@Tabla), 'TableHasIdentity'), 0)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@Tabla", "dbo." + nombre);
                    tabla.TieneIdentidad = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
                }

                // El nombre sale de la lista fija de arriba, nunca de lo que escribe un usuario
                using (var cmd = new SqlCommand($"SELECT * FROM dbo.[{nombre}] ORDER BY 1", conn, tx))
                using (var r = await cmd.ExecuteReaderAsync())
                {
                    for (int i = 0; i < r.FieldCount; i++)
                    {
                        tabla.Columnas.Add(r.GetName(i));
                        tabla.Tipos.Add(r.GetDataTypeName(i).ToLowerInvariant());
                    }
                    while (await r.ReadAsync())
                    {
                        var fila = new object[r.FieldCount];
                        r.GetValues(fila);
                        tabla.Filas.Add(fila);
                    }
                }
                tablas.Add(tabla);
            }

            tx.Commit();
            var sinCopiar = existentes.Where(t => !Tablas.Contains(t, StringComparer.OrdinalIgnoreCase)
                                               && !TablasTemporales.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();
            return (tablas, sinCopiar);
        }

        private static string CrearScript(List<TablaCopiada> tablas)
        {
            var sql = new StringBuilder();
            sql.AppendLine($"-- Copia de seguridad de Gestión Integral de Obras - {Reloj.Ahora.ToString("dd/MM/yyyy HH:mm", Inv)}");
            sql.AppendLine("-- Ejecutar COMPLETO sobre una base de datos NUEVA y VACÍA (elegida en la lista de bases de SSMS).");
            sql.AppendLine("SET XACT_ABORT ON;");
            sql.AppendLine("SET NOCOUNT ON;");
            sql.AppendLine("IF OBJECT_ID(N'tempdb..#paso') IS NOT NULL DROP TABLE #paso;");
            sql.AppendLine("CREATE TABLE #paso (n INT NOT NULL);");
            sql.AppendLine("INSERT INTO #paso VALUES (0);");
            sql.AppendLine("IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb') OR EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)");
            sql.AppendLine("BEGIN");
            sql.AppendLine("    RAISERROR(N'Elegí una base de datos nueva y vacía antes de ejecutar este script.', 16, 1);");
            sql.AppendLine("    SET NOEXEC ON;");
            sql.AppendLine("END");
            sql.AppendLine("ELSE");
            sql.AppendLine("    BEGIN TRANSACTION;");
            sql.AppendLine("GO");

            var paso = 0;

            // Cada bloque comprueba que el anterior haya terminado bien; si no, deshace todo
            void AbrirBloque()
            {
                ComprobarPaso(sql, paso);
                paso++;
            }
            void CerrarBloque()
            {
                sql.AppendLine($"UPDATE #paso SET n = {paso};");
                sql.AppendLine("GO");
            }

            AbrirBloque();
            sql.AppendLine(LeerEstructura());
            CerrarBloque();

            foreach (var tabla in tablas)
            {
                var columnas = string.Join(", ", tabla.Columnas.Select(c => "[" + c.Replace("]", "]]") + "]"));
                foreach (var lote in tabla.Filas.Chunk(FilasPorLote))
                {
                    AbrirBloque();
                    if (tabla.TieneIdentidad) sql.AppendLine($"SET IDENTITY_INSERT dbo.[{tabla.Nombre}] ON;");
                    foreach (var fila in lote)
                    {
                        var valores = string.Join(", ", fila.Select((v, i) => Literal(v, tabla.Tipos[i])));
                        sql.AppendLine($"INSERT INTO dbo.[{tabla.Nombre}] ({columnas}) VALUES ({valores});");
                    }
                    if (tabla.TieneIdentidad) sql.AppendLine($"SET IDENTITY_INSERT dbo.[{tabla.Nombre}] OFF;");
                    CerrarBloque();
                }
            }

            ComprobarPaso(sql, paso);
            sql.AppendLine("COMMIT TRANSACTION;");
            sql.AppendLine("PRINT N'Restauración terminada correctamente.';");
            sql.AppendLine("GO");
            sql.AppendLine("SET NOEXEC OFF;");
            sql.AppendLine("IF OBJECT_ID(N'tempdb..#paso') IS NOT NULL DROP TABLE #paso;");
            sql.AppendLine("GO");
            return sql.ToString();
        }

        private static void ComprobarPaso(StringBuilder sql, int esperado)
        {
            sql.AppendLine($"IF (SELECT n FROM #paso) <> {esperado}");
            sql.AppendLine("BEGIN");
            sql.AppendLine("    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;");
            sql.AppendLine("    RAISERROR(N'La restauración se detuvo por un error anterior. No se guardó nada.', 16, 1);");
            sql.AppendLine("    SET NOEXEC ON;");
            sql.AppendLine("END");
            sql.AppendLine("GO");
        }

        private static string LeerEstructura()
        {
            using var stream = typeof(CopiaSeguridadService).Assembly.GetManifestResourceStream("Esquema.sql")
                ?? throw new InvalidOperationException("No se encontró la estructura de la base (Database/Esquema.sql).");
            using var lector = new StreamReader(stream, Encoding.UTF8);
            return lector.ReadToEnd();
        }

        private static string Literal(object valor, string tipo)
        {
            return valor switch
            {
                DBNull => "NULL",
                bool b => b ? "1" : "0",
                string s => Texto(s),
                DateTime f when tipo == "date" => "'" + f.ToString("yyyyMMdd", Inv) + "'",
                DateTime f when tipo == "datetime" || tipo == "smalldatetime" => "'" + f.ToString("yyyy-MM-dd'T'HH':'mm':'ss'.'fff", Inv) + "'",
                DateTime f => "CAST('" + f.ToString("yyyy-MM-dd'T'HH':'mm':'ss'.'fffffff", Inv) + "' AS datetime2)",
                TimeSpan t => "'" + t.ToString(@"hh\:mm\:ss\.fffffff", Inv) + "'",
                byte or short or int or long or decimal => Convert.ToString(valor, Inv)!,
                double d => d.ToString("R", Inv),
                float n => n.ToString("R", Inv),
                Guid g => "'" + g.ToString() + "'",
                byte[] datos => "0x" + Convert.ToHexString(datos),
                _ => throw new InvalidOperationException($"No se puede copiar un dato de tipo {tipo}.")
            };
        }

        // Los saltos de línea se escriben aparte para que ninguna nota se confunda con un "GO" del script
        private static string Texto(string s)
            => "N'" + s.Replace("'", "''").Replace("\r", "' + NCHAR(13) + N'").Replace("\n", "' + NCHAR(10) + N'") + "'";

        private static byte[] CrearExcel(List<TablaCopiada> tablas)
        {
            using var libro = new XLWorkbook();
            foreach (var tabla in tablas)
            {
                var hoja = libro.Worksheets.Add(tabla.Nombre);
                var columna = 0;
                for (int i = 0; i < tabla.Columnas.Count; i++)
                {
                    // El Excel es para consultar: no lleva las contraseñas
                    if (tabla.Columnas[i] == "PasswordHash") continue;
                    columna++;
                    hoja.Cell(1, columna).Value = tabla.Columnas[i];
                    hoja.Cell(1, columna).Style.Font.Bold = true;
                    for (int f = 0; f < tabla.Filas.Count; f++)
                    {
                        var valor = tabla.Filas[f][i];
                        if (valor is not DBNull) hoja.Cell(f + 2, columna).Value = ACelda(valor);
                    }
                }
                hoja.SheetView.FreezeRows(1);
                hoja.Columns().AdjustToContents(1, Math.Min(tabla.Filas.Count + 1, 200));
            }

            using var ms = new MemoryStream();
            libro.SaveAs(ms);
            return ms.ToArray();
        }

        private static XLCellValue ACelda(object valor)
        {
            switch (valor)
            {
                case string s: return s;
                case bool b: return b;
                case DateTime f: return f;
                case TimeSpan t: return t;
                case byte or short or int or long or decimal or float or double: return Convert.ToDouble(valor, Inv);
                default: return valor.ToString() ?? string.Empty;
            }
        }

        private static string CrearInstrucciones(List<TablaCopiada> tablas, List<string> sinCopiar)
        {
            var texto = new StringBuilder();
            texto.AppendLine($"Copia de seguridad del {Reloj.Ahora.ToString("dd/MM/yyyy HH:mm", Inv)}");
            texto.AppendLine();
            texto.AppendLine("ATENCIÓN: contiene datos personales y las contraseñas cifradas. Guardala en un lugar seguro y no la subas a GitHub.");
            texto.AppendLine();
            texto.AppendLine("Archivos:");
            texto.AppendLine("  restaurar.sql  Vuelve a armar la base completa.");
            texto.AppendLine("  datos.xlsx     Los mismos datos para consultar en Excel (sin contraseñas).");
            texto.AppendLine();
            texto.AppendLine("Cómo restaurar:");
            texto.AppendLine("  1. En SQL Server Management Studio, crear una base de datos nueva y vacía.");
            texto.AppendLine("  2. Abrir restaurar.sql y elegir esa base en la lista de arriba a la izquierda.");
            texto.AppendLine("  3. Ejecutar el script completo. Al final tiene que decir que terminó correctamente.");
            texto.AppendLine("  4. Poner el nombre de esa base en la cadena de conexión de la aplicación.");
            texto.AppendLine();
            texto.AppendLine("Registros incluidos:");
            foreach (var tabla in tablas) texto.AppendLine($"  {tabla.Nombre}: {tabla.Filas.Count}");
            if (sinCopiar.Count > 0)
            {
                texto.AppendLine();
                texto.AppendLine("AVISO: la base tiene tablas que esta copia NO incluye: " + string.Join(", ", sinCopiar));
            }
            return texto.ToString();
        }

        private static byte[] ConMarcaUtf8(string texto)
            => Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(texto)).ToArray();

        private static void Agregar(ZipArchive zip, string nombre, byte[] contenido)
        {
            using var salida = zip.CreateEntry(nombre, CompressionLevel.Optimal).Open();
            salida.Write(contenido, 0, contenido.Length);
        }
    }
}
