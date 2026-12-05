using System.Text.RegularExpressions;
using ClosedXML.Excel;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.ViewModels.Personal;

namespace GestionIntegralObras.Web.Services.Importacion
{
    /// <summary>Revisa los trabajadores leídos de un archivo y guarda los elegidos.</summary>
    public class ImportadorTrabajadores
    {
        private static readonly Regex FormatoCuil = new(@"^\d{2}-\d{7,8}-\d$");

        private readonly IPersonalRepository _repo;
        private readonly IAsistenciaRepository _auditoria;

        public ImportadorTrabajadores(IPersonalRepository repo, IAsistenciaRepository auditoria)
        {
            _repo = repo;
            _auditoria = auditoria;
        }

        /// <summary>Completa los datos que faltan y marca errores, avisos y trabajadores que ya existen.</summary>
        public async Task RevisarAsync(List<FilaImportada> filas)
        {
            Revisar(filas, await _repo.ObtenerTodosAsync());
        }

        private static void Revisar(List<FilaImportada> filas, List<Trabajador> existentes)
        {
            var documentos = existentes.Select(t => Documento(t.DNI)).Where(d => d.Length > 0).ToHashSet();
            var cuiles = existentes.Select(t => Digitos(t.CUIL)).Where(d => d.Length > 0).ToHashSet();
            var nombres = existentes.Select(t => ClaveNombre(t.Apellido, t.Nombre)).ToHashSet();
            var legajos = existentes.Select(t => t.Legajo).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var vistos = new HashSet<string>();

            foreach (var fila in filas)
            {
                fila.Errores = new();
                fila.Avisos = new(fila.AvisosLectura);
                fila.Notas = new(fila.NotasLectura);
                fila.YaCargado = false;

                fila.Apellido = (fila.Apellido ?? string.Empty).Trim();
                fila.Nombre = (fila.Nombre ?? string.Empty).Trim();
                var dni = Documento(fila.DNI);
                // Un texto sin ningún número ("no tiene", "-") equivale a no tener CUIL
                var cuil = Digitos(fila.CUIL).Length == 0 ? null : fila.CUIL!.Trim();

                // Un CUIL escrito en la columna del DNI
                if (cuil == null && dni.Length >= 10)
                {
                    cuil = dni;
                    dni = string.Empty;
                }
                if (cuil != null)
                {
                    var d = Digitos(cuil);
                    if (d.Length is 10 or 11) cuil = $"{d[..2]}-{d[2..^1]}-{d[^1]}";
                    if (dni.Length == 0 && FormatoCuil.IsMatch(cuil)) dni = Documento(cuil.Split('-')[1]);
                }
                fila.DNI = dni;
                fila.CUIL = cuil;

                if (fila.Apellido.Length == 0 || fila.Nombre.Length == 0) fila.Errores.Add("Falta el apellido o el nombre.");
                if (dni.Length == 0) fila.Errores.Add("Falta el DNI o un CUIL completo.");
                else if (dni.Length < 7 || dni.Length > 9) fila.Avisos.Add("el DNI tiene una cantidad de dígitos poco común");

                if (fila.Apellido.Length > 80 || fila.Nombre.Length > 80 || dni.Length > 20 || (cuil?.Length ?? 0) > 13
                    || (fila.Legajo?.Length ?? 0) > 30 || (fila.Sector?.Length ?? 0) > 80 || (fila.Puesto?.Length ?? 0) > 80)
                    fila.Errores.Add("Algún dato es demasiado largo.");

                if (cuil != null)
                {
                    if (!FormatoCuil.IsMatch(cuil)) fila.Avisos.Add("el CUIL está incompleto o mal escrito");
                    else
                    {
                        if (!Trabajador.CuilValido(cuil)) fila.Avisos.Add("el dígito verificador del CUIL no cuadra");
                        if (dni.Length > 0 && Documento(cuil.Split('-')[1]) != dni) fila.Avisos.Add("el DNI no coincide con el CUIL");
                    }
                }

                if (fila.FechaNacimiento is DateTime nacimiento)
                {
                    var edad = new Trabajador { FechaNacimiento = nacimiento }.Edad ?? 0;
                    if (edad < 18 || edad > 80) fila.Avisos.Add($"confirmar la fecha de nacimiento (daría {edad} años)");
                }

                if (dni.Length == 0) continue;

                if (documentos.Contains(dni) || (cuil != null && cuiles.Contains(Digitos(cuil))))
                {
                    fila.YaCargado = true;
                    continue;
                }
                if (!vistos.Add(dni)) fila.Errores.Add("El DNI está repetido dentro del archivo.");
                if (nombres.Contains(ClaveNombre(fila.Apellido, fila.Nombre))) fila.Avisos.Add("ya hay otro trabajador con el mismo nombre");
                if (fila.Legajo != null && legajos.Contains(fila.Legajo)) fila.Notas.Add($"El legajo {fila.Legajo} ya está usado: se asignará uno nuevo.");
            }
        }

        /// <summary>Guarda las filas elegidas (todas o ninguna) y devuelve cuántas fueron.</summary>
        public async Task<int> ImportarAsync(List<FilaImportada> filas, IReadOnlyCollection<int> elegidas, int usuarioId)
        {
            var existentes = await _repo.ObtenerTodosAsync();
            Revisar(filas, existentes);

            var aGuardar = filas.Where((f, indice) => elegidas.Contains(indice) && f.SePuedeImportar).ToList();
            if (aGuardar.Count == 0) throw new InvalidOperationException("No quedó ningún trabajador para importar.");

            var usados = existentes.Select(t => t.Legajo).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var ultimo = usados.Concat(aGuardar.Select(f => f.Legajo ?? string.Empty))
                .Select(NumeroDeLegajo)
                .DefaultIfEmpty(0)
                .Max();

            // Primero se reservan los legajos que vienen en el archivo; después se numeran los que faltan
            var legajos = new string?[aGuardar.Count];
            for (var i = 0; i < aGuardar.Count; i++)
            {
                var propio = aGuardar[i].Legajo?.Trim();
                if (!string.IsNullOrEmpty(propio) && usados.Add(propio)) legajos[i] = propio;
            }
            for (var i = 0; i < aGuardar.Count; i++)
            {
                while (legajos[i] == null)
                {
                    var nuevo = $"LEG-{++ultimo:000}";
                    if (usados.Add(nuevo)) legajos[i] = nuevo;
                }
            }

            var trabajadores = aGuardar.Select((f, i) => new Trabajador
            {
                Apellido = f.Apellido,
                Nombre = f.Nombre,
                DNI = f.DNI,
                CUIL = f.CUIL,
                FechaNacimiento = f.FechaNacimiento,
                FechaIngreso = f.FechaIngreso,
                Legajo = legajos[i]!,
                Sector = string.IsNullOrWhiteSpace(f.Sector) ? "Obra" : f.Sector.Trim(),
                Puesto = string.IsNullOrWhiteSpace(f.Puesto) ? "Obrero" : f.Puesto.Trim(),
                Estado = "Activo",
                Observaciones = ArmarObservaciones(f)
            }).ToList();

            await _repo.CrearVariosAsync(trabajadores);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Personal", "Importación", "Trabajador", null, $"Importación de {trabajadores.Count} trabajador(es) desde un archivo");
            return trabajadores.Count;
        }

        private static string? ArmarObservaciones(FilaImportada fila)
        {
            var partes = new List<string>();
            if (fila.Avisos.Count > 0) partes.Add("REVISAR: " + string.Join("; ", fila.Avisos) + ".");
            if (!string.IsNullOrWhiteSpace(fila.Observaciones)) partes.Add(fila.Observaciones.Trim());
            if (partes.Count == 0) return null;
            var texto = string.Join(" ", partes);
            return texto.Length <= 500 ? texto : texto[..500];
        }

        /// <summary>Planilla vacía con los títulos que la importación reconoce.</summary>
        public static byte[] CrearPlantilla()
        {
            string[] titulos = { "Apellido", "Nombre", "DNI", "CUIL", "Fecha de nacimiento", "Legajo", "Sector", "Puesto", "Fecha de ingreso", "Observaciones" };
            using var libro = new XLWorkbook();
            var hoja = libro.Worksheets.Add("Trabajadores");
            for (var i = 0; i < titulos.Length; i++)
            {
                var celda = hoja.Cell(1, i + 1);
                celda.Value = titulos[i];
                celda.Style.Font.Bold = true;
                celda.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A5F");
                celda.Style.Font.FontColor = XLColor.White;
                hoja.Column(i + 1).Width = 20;
            }
            hoja.Column(3).Style.NumberFormat.Format = "@";
            hoja.Column(4).Style.NumberFormat.Format = "@";
            hoja.Column(5).Style.DateFormat.Format = "dd/mm/yyyy";
            hoja.Column(9).Style.DateFormat.Format = "dd/mm/yyyy";
            hoja.SheetView.FreezeRows(1);

            var ayuda = libro.Worksheets.Add("Instrucciones");
            ayuda.Cell(1, 1).Value = "Completá la hoja Trabajadores, un trabajador por fila.";
            ayuda.Cell(2, 1).Value = "Obligatorio: Apellido, Nombre y DNI o CUIL. Si falta el legajo se asigna solo.";
            ayuda.Cell(3, 1).Value = "Ejemplo (datos inventados):";
            string[] ejemplo = { "EJEMPLO", "Juan", "99000001", "20-99000001-9", "15/03/1990", "", "Obra", "Obrero", "", "" };
            for (var i = 0; i < titulos.Length; i++)
            {
                ayuda.Cell(4, i + 1).Value = titulos[i];
                ayuda.Cell(4, i + 1).Style.Font.Bold = true;
                ayuda.Cell(5, i + 1).Value = ejemplo[i];
                ayuda.Column(i + 1).Width = 20;
            }

            using var ms = new MemoryStream();
            libro.SaveAs(ms);
            return ms.ToArray();
        }

        private static string Digitos(string? texto) => new((texto ?? string.Empty).Where(char.IsDigit).ToArray());

        private static string Documento(string? texto) => Digitos(texto).TrimStart('0');

        private static string ClaveNombre(string apellido, string nombre) => $"{apellido.Trim()}|{nombre.Trim()}".ToUpperInvariant();

        private static int NumeroDeLegajo(string legajo)
            => legajo.StartsWith("LEG-", StringComparison.OrdinalIgnoreCase) && int.TryParse(legajo.AsSpan(4), out var n) && n > 0 && n < 1000000 ? n : 0;
    }
}
