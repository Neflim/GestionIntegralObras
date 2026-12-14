using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Repositories
{
    public class HerramientasRepository : IHerramientasRepository
    {
        private readonly Conexion _conexion;

        private const string SelectHerramienta = @"SELECT h.Id, h.Codigo, h.Nombre, h.Descripcion, h.CategoriaId, c.Nombre,
                               h.CantidadTotal, h.CantidadDisponible, h.Estado, h.Observaciones, h.FechaCreacion,
                               ISNULL((SELECT SUM(eh.Cantidad - eh.CantidadDevuelta)
                                       FROM dbo.EntregasHerramientas eh
                                       WHERE eh.HerramientaId = h.Id), 0)
                        FROM dbo.Herramientas h
                        INNER JOIN dbo.CategoriasHerramientas c ON h.CategoriaId = c.Id";

        public HerramientasRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Herramienta>> ObtenerTodasAsync(string? busqueda = null, int? categoriaId = null)
        {
            var lista = new List<Herramienta>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = SelectHerramienta + @"
                        WHERE (@Busqueda IS NULL OR h.Nombre LIKE @Busqueda OR h.Codigo LIKE @Busqueda)
                          AND (@CategoriaId IS NULL OR h.CategoriaId = @CategoriaId)
                        ORDER BY h.Nombre";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Busqueda", string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : $"%{busqueda.Trim()}%");
            cmd.Parameters.AddWithValue("@CategoriaId", (object?)categoriaId ?? DBNull.Value);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearHerramienta(r));
            return lista;
        }

        public async Task<Herramienta?> ObtenerPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = SelectHerramienta + @"
                        WHERE h.Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? MapearHerramienta(r) : null;
        }

        public async Task<string> ProximoCodigoAsync()
        {
            using var conn = await _conexion.AbrirConexionAsync();
            return await Codigos.LeerSiguienteAsync(conn, null, "dbo.Herramientas", "Codigo", Codigos.PrefijoHerramienta, 3);
        }

        public async Task<int> CrearAsync(Herramienta h)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            h.Codigo = await Codigos.LeerSiguienteAsync(conn, tx, "dbo.Herramientas", "Codigo", Codigos.PrefijoHerramienta, 3);
            var sql = @"INSERT INTO dbo.Herramientas (Codigo, Nombre, Descripcion, CategoriaId, CantidadTotal, CantidadDisponible, Estado, Observaciones, FechaCreacion)
                        OUTPUT INSERTED.Id
                        VALUES (@Codigo, @Nombre, @Descripcion, @CategoriaId, @CantidadTotal, @CantidadDisponible, @Estado, @Observaciones, @Ahora)";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            cmd.Parameters.AddWithValue("@Codigo", h.Codigo);
            cmd.Parameters.AddWithValue("@Nombre", h.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)h.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CategoriaId", h.CategoriaId);
            cmd.Parameters.AddWithValue("@CantidadTotal", h.CantidadTotal);
            cmd.Parameters.AddWithValue("@CantidadDisponible", h.CantidadDisponible);
            cmd.Parameters.AddWithValue("@Estado", h.Estado);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)h.Observaciones ?? DBNull.Value);
            var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            tx.Commit();
            return id;
        }

        /// <summary>Si cambia el total, la diferencia se suma o se resta de las disponibles.</summary>
        public async Task ActualizarAsync(Herramienta h)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            var (total, disponible, prestadas) = await LeerCantidadesAsync(conn, tx, h.Id);
            var nuevaDisponible = disponible + (h.CantidadTotal - total);
            if (nuevaDisponible < 0)
                throw new InvalidOperationException($"No se puede bajar el total a {h.CantidadTotal}: hay {prestadas} prestada(s) y {Math.Max(0, total - disponible - prestadas)} dañada(s). El mínimo es {total - disponible}.");

            var sql = @"UPDATE dbo.Herramientas
                        SET Nombre = @Nombre, Descripcion = @Descripcion, CategoriaId = @CategoriaId,
                            CantidadTotal = @CantidadTotal, CantidadDisponible = @CantidadDisponible,
                            Estado = @Estado, Observaciones = @Observaciones
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@Id", h.Id);
            cmd.Parameters.AddWithValue("@Nombre", h.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)h.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CategoriaId", h.CategoriaId);
            cmd.Parameters.AddWithValue("@CantidadTotal", h.CantidadTotal);
            cmd.Parameters.AddWithValue("@CantidadDisponible", nuevaDisponible);
            cmd.Parameters.AddWithValue("@Estado", h.Estado);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)h.Observaciones ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
            tx.Commit();
        }

        /// <summary>Unidades dañadas que vuelven a estar disponibles o que se descartan (se restan del total).</summary>
        public async Task RegistrarReparacionAsync(int id, int cantidad, bool descartar)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            var (total, disponible, prestadas) = await LeerCantidadesAsync(conn, tx, id);
            var danadas = Math.Max(0, total - disponible - prestadas);
            if (cantidad > danadas)
                throw new InvalidOperationException($"Solo hay {danadas} unidad(es) dañada(s).");

            var sql = descartar
                ? "UPDATE dbo.Herramientas SET CantidadTotal = CantidadTotal - @Cantidad WHERE Id = @Id"
                : "UPDATE dbo.Herramientas SET CantidadDisponible = CantidadDisponible + @Cantidad WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@Cantidad", cantidad);
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
            tx.Commit();
        }

        /// <summary>Lee las cantidades dejando bloqueada la herramienta hasta que termine la operación.</summary>
        private static async Task<(int Total, int Disponible, int Prestadas)> LeerCantidadesAsync(SqlConnection conn, SqlTransaction tx, int id)
        {
            var sql = @"SELECT h.CantidadTotal, h.CantidadDisponible,
                               ISNULL((SELECT SUM(eh.Cantidad - eh.CantidadDevuelta) FROM dbo.EntregasHerramientas eh WHERE eh.HerramientaId = h.Id), 0)
                        FROM dbo.Herramientas h WITH (UPDLOCK)
                        WHERE h.Id = @Id";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) throw new InvalidOperationException("La herramienta no existe.");
            return (r.GetInt32(0), r.GetInt32(1), r.GetInt32(2));
        }

        public async Task<List<CategoriaHerramienta>> ObtenerCategoriasAsync(bool soloActivas = false)
        {
            var lista = new List<CategoriaHerramienta>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "SELECT Id, Nombre, Descripcion, Activa FROM dbo.CategoriasHerramientas WHERE (@SoloActivas = 0 OR Activa = 1) ORDER BY Nombre";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@SoloActivas", soloActivas ? 1 : 0);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new CategoriaHerramienta
                {
                    Id = r.GetInt32(0),
                    Nombre = r.GetString(1),
                    Descripcion = r.IsDBNull(2) ? null : r.GetString(2),
                    Activa = r.GetBoolean(3)
                });
            }
            return lista;
        }

        public async Task<int> CrearCategoriaAsync(CategoriaHerramienta c)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "INSERT INTO dbo.CategoriasHerramientas (Nombre, Descripcion, Activa) OUTPUT INSERTED.Id VALUES (@Nombre, @Descripcion, 1)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Nombre", c.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)c.Descripcion ?? DBNull.Value);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task CambiarEstadoCategoriaAsync(int id, bool activa)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.CategoriasHerramientas SET Activa = @Activa WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Activa", activa);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<EntregaHerramienta>> ObtenerEntregasAsync(string? estado = null, int? obraId = null)
        {
            var lista = new List<EntregaHerramienta>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT e.Id, e.HerramientaId, h.Codigo, h.Nombre, e.TrabajadorId, t.Apellido + ', ' + t.Nombre,
                               e.ObraId, o.Nombre, e.Cantidad, e.CantidadDevuelta, e.FechaHoraEntrega,
                               e.UsuarioResponsableId, u.NombreCompleto, e.EstadoInicial, e.EstadoEntrega, e.Observaciones
                        FROM dbo.EntregasHerramientas e
                        INNER JOIN dbo.Herramientas h ON e.HerramientaId = h.Id
                        INNER JOIN dbo.Trabajadores t ON e.TrabajadorId = t.Id
                        LEFT JOIN dbo.Obras o ON e.ObraId = o.Id
                        INNER JOIN dbo.Usuarios u ON e.UsuarioResponsableId = u.Id
                        WHERE (@Estado IS NULL OR e.EstadoEntrega = @Estado
                               OR (@Estado = 'ConPendiente' AND e.CantidadDevuelta < e.Cantidad))
                          AND (@ObraId IS NULL OR e.ObraId = @ObraId)
                        ORDER BY e.FechaHoraEntrega DESC";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Estado", string.IsNullOrWhiteSpace(estado) ? DBNull.Value : estado);
            cmd.Parameters.AddWithValue("@ObraId", (object?)obraId ?? DBNull.Value);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearEntrega(r));
            return lista;
        }

        public async Task<EntregaHerramienta?> ObtenerEntregaPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT e.Id, e.HerramientaId, h.Codigo, h.Nombre, e.TrabajadorId, t.Apellido + ', ' + t.Nombre,
                               e.ObraId, o.Nombre, e.Cantidad, e.CantidadDevuelta, e.FechaHoraEntrega,
                               e.UsuarioResponsableId, u.NombreCompleto, e.EstadoInicial, e.EstadoEntrega, e.Observaciones
                        FROM dbo.EntregasHerramientas e
                        INNER JOIN dbo.Herramientas h ON e.HerramientaId = h.Id
                        INNER JOIN dbo.Trabajadores t ON e.TrabajadorId = t.Id
                        LEFT JOIN dbo.Obras o ON e.ObraId = o.Id
                        INNER JOIN dbo.Usuarios u ON e.UsuarioResponsableId = u.Id
                        WHERE e.Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? MapearEntrega(r) : null;
        }

        public async Task<int> RegistrarEntregaTransaccionalAsync(EntregaHerramienta e)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            try
            {
                // 1. Verificar disponibilidad con bloqueo UPDLOCK
                var checkSql = "SELECT CantidadDisponible, Estado FROM dbo.Herramientas WITH (UPDLOCK) WHERE Id = @HerramientaId";
                using var checkCmd = new SqlCommand(checkSql, conn, tx);
                checkCmd.Parameters.AddWithValue("@HerramientaId", e.HerramientaId);
                int disponible;
                string estado;
                using (var r = await checkCmd.ExecuteReaderAsync())
                {
                    if (!await r.ReadAsync()) throw new InvalidOperationException("La herramienta no existe.");
                    disponible = r.GetInt32(0);
                    estado = r.GetString(1);
                }
                if (estado != "Operativa")
                    throw new InvalidOperationException(estado == "Baja" ? "La herramienta está dada de baja." : "La herramienta está en mantenimiento.");
                if (e.Cantidad > disponible)
                    throw new InvalidOperationException($"Stock insuficiente. Disponible: {disponible}.");

                // 2. Descontar disponibilidad
                var updSql = "UPDATE dbo.Herramientas SET CantidadDisponible = CantidadDisponible - @Cantidad WHERE Id = @HerramientaId";
                using var updCmd = new SqlCommand(updSql, conn, tx);
                updCmd.Parameters.AddWithValue("@Cantidad", e.Cantidad);
                updCmd.Parameters.AddWithValue("@HerramientaId", e.HerramientaId);
                await updCmd.ExecuteNonQueryAsync();

                // 3. Insertar entrega
                var insSql = @"INSERT INTO dbo.EntregasHerramientas (HerramientaId, TrabajadorId, ObraId, Cantidad, CantidadDevuelta, UsuarioResponsableId, EstadoInicial, EstadoEntrega, Observaciones, FechaHoraEntrega)
                               OUTPUT INSERTED.Id
                               VALUES (@HerramientaId, @TrabajadorId, @ObraId, @Cantidad, 0, @UsuarioResponsableId, @EstadoInicial, 'Pendiente', @Observaciones, @Ahora)";
                using var insCmd = new SqlCommand(insSql, conn, tx);
                insCmd.Parameters.AddWithValue("@HerramientaId", e.HerramientaId);
                insCmd.Parameters.AddWithValue("@TrabajadorId", e.TrabajadorId);
                insCmd.Parameters.AddWithValue("@ObraId", (object?)e.ObraId ?? DBNull.Value);
                insCmd.Parameters.AddWithValue("@Cantidad", e.Cantidad);
                insCmd.Parameters.AddWithValue("@UsuarioResponsableId", e.UsuarioResponsableId);
                insCmd.Parameters.AddWithValue("@EstadoInicial", e.EstadoInicial);
                insCmd.Parameters.AddWithValue("@Observaciones", (object?)e.Observaciones ?? DBNull.Value);
                // Desde la web, ahora; desde el celular, cuando se cargó (puede llegar más tarde sin señal)
                insCmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = e.FechaHoraEntrega == default ? Reloj.Ahora : e.FechaHoraEntrega;
                int entregaId = Convert.ToInt32(await insCmd.ExecuteScalarAsync());

                tx.Commit();
                return entregaId;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public async Task RegistrarDevolucionTransaccionalAsync(DevolucionHerramienta d)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            try
            {
                var getSql = "SELECT HerramientaId, Cantidad, CantidadDevuelta FROM dbo.EntregasHerramientas WITH (UPDLOCK) WHERE Id = @Id";
                using var getCmd = new SqlCommand(getSql, conn, tx);
                getCmd.Parameters.AddWithValue("@Id", d.EntregaHerramientaId);
                int herramientaId, cantidadTotal, cantidadDevuelta;
                using (var r = await getCmd.ExecuteReaderAsync())
                {
                    if (!await r.ReadAsync()) throw new InvalidOperationException("Entrega no encontrada.");
                    herramientaId = r.GetInt32(0);
                    cantidadTotal = r.GetInt32(1);
                    cantidadDevuelta = r.GetInt32(2);
                }

                int pendiente = cantidadTotal - cantidadDevuelta;
                if (d.CantidadDevuelta > pendiente)
                    throw new InvalidOperationException($"No puede devolver {d.CantidadDevuelta}. Cantidad pendiente: {pendiente}.");

                // Insertar devolución
                var insSql = @"INSERT INTO dbo.DevolucionesHerramientas (EntregaHerramientaId, CantidadDevuelta, EstadoDevolucion, UsuarioResponsableId, Observaciones, FechaHoraDevolucion)
                               VALUES (@EntregaId, @CantidadDevuelta, @EstadoDevolucion, @UsuarioId, @Observaciones, @Ahora)";
                using var insCmd = new SqlCommand(insSql, conn, tx);
                insCmd.Parameters.AddWithValue("@EntregaId", d.EntregaHerramientaId);
                insCmd.Parameters.AddWithValue("@CantidadDevuelta", d.CantidadDevuelta);
                insCmd.Parameters.AddWithValue("@EstadoDevolucion", d.EstadoDevolucion);
                insCmd.Parameters.AddWithValue("@UsuarioId", d.UsuarioResponsableId);
                insCmd.Parameters.AddWithValue("@Observaciones", (object?)d.Observaciones ?? DBNull.Value);
                insCmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = d.FechaHoraDevolucion == default ? Reloj.Ahora : d.FechaHoraDevolucion;
                await insCmd.ExecuteNonQueryAsync();

                int nuevaDevuelta = cantidadDevuelta + d.CantidadDevuelta;

                // Mientras queden unidades sin devolver la entrega es parcial; al completarse
                // se marca como Perdida o Dañada si alguna devolución tuvo ese resultado
                string nuevoEstado = "DevueltaParcial";
                if (nuevaDevuelta >= cantidadTotal)
                {
                    var peorSql = @"SELECT MAX(CASE EstadoDevolucion WHEN 'Perdida' THEN 2 WHEN 'Danada' THEN 1 ELSE 0 END)
                                    FROM dbo.DevolucionesHerramientas WHERE EntregaHerramientaId = @Id";
                    using var peorCmd = new SqlCommand(peorSql, conn, tx);
                    peorCmd.Parameters.AddWithValue("@Id", d.EntregaHerramientaId);
                    int peor = Convert.ToInt32(await peorCmd.ExecuteScalarAsync());
                    nuevoEstado = peor == 2 ? "Perdida" : peor == 1 ? "Danada" : "DevueltaTotal";
                }

                var updEntregaSql = @"UPDATE dbo.EntregasHerramientas
                                      SET CantidadDevuelta = @NuevaDevuelta, EstadoEntrega = @NuevoEstado
                                      WHERE Id = @Id";
                using var updEntregaCmd = new SqlCommand(updEntregaSql, conn, tx);
                updEntregaCmd.Parameters.AddWithValue("@NuevaDevuelta", nuevaDevuelta);
                updEntregaCmd.Parameters.AddWithValue("@NuevoEstado", nuevoEstado);
                updEntregaCmd.Parameters.AddWithValue("@Id", d.EntregaHerramientaId);
                await updEntregaCmd.ExecuteNonQueryAsync();

                // Si vuelve en buen estado, reponer al inventario disponible; si se perdió, descontar del total
                if (d.EstadoDevolucion == "BuenEstado")
                {
                    var updHerrSql = "UPDATE dbo.Herramientas SET CantidadDisponible = CantidadDisponible + @Cant WHERE Id = @HerramientaId";
                    using var updHerrCmd = new SqlCommand(updHerrSql, conn, tx);
                    updHerrCmd.Parameters.AddWithValue("@Cant", d.CantidadDevuelta);
                    updHerrCmd.Parameters.AddWithValue("@HerramientaId", herramientaId);
                    await updHerrCmd.ExecuteNonQueryAsync();
                }
                else if (d.EstadoDevolucion == "Perdida")
                {
                    var updHerrSql = "UPDATE dbo.Herramientas SET CantidadTotal = CantidadTotal - @Cant WHERE Id = @HerramientaId AND CantidadTotal >= @Cant";
                    using var updHerrCmd = new SqlCommand(updHerrSql, conn, tx);
                    updHerrCmd.Parameters.AddWithValue("@Cant", d.CantidadDevuelta);
                    updHerrCmd.Parameters.AddWithValue("@HerramientaId", herramientaId);
                    await updHerrCmd.ExecuteNonQueryAsync();
                }

                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        private static Herramienta MapearHerramienta(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            Codigo = r.GetString(1),
            Nombre = r.GetString(2),
            Descripcion = r.IsDBNull(3) ? null : r.GetString(3),
            CategoriaId = r.GetInt32(4),
            CategoriaNombre = r.GetString(5),
            CantidadTotal = r.GetInt32(6),
            CantidadDisponible = r.GetInt32(7),
            Estado = r.GetString(8),
            Observaciones = r.IsDBNull(9) ? null : r.GetString(9),
            FechaCreacion = r.GetDateTime(10),
            CantidadPrestada = r.GetInt32(11)
        };

        private static EntregaHerramienta MapearEntrega(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            HerramientaId = r.GetInt32(1),
            HerramientaCodigo = r.GetString(2),
            HerramientaNombre = r.GetString(3),
            TrabajadorId = r.GetInt32(4),
            TrabajadorNombre = r.GetString(5),
            ObraId = r.IsDBNull(6) ? null : r.GetInt32(6),
            ObraNombre = r.IsDBNull(7) ? "Depósito General" : r.GetString(7),
            Cantidad = r.GetInt32(8),
            CantidadDevuelta = r.GetInt32(9),
            FechaHoraEntrega = r.GetDateTime(10),
            UsuarioResponsableId = r.GetInt32(11),
            UsuarioResponsableNombre = r.GetString(12),
            EstadoInicial = r.GetString(13),
            EstadoEntrega = r.GetString(14),
            Observaciones = r.IsDBNull(15) ? null : r.GetString(15)
        };
    }
}
