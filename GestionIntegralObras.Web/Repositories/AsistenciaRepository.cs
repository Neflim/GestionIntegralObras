using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Models.Asistencia;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Repositories
{
    public class AsistenciaRepository : IAsistenciaRepository
    {
        private readonly Conexion _conexion;

        public AsistenciaRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Asistencia>> ObtenerPorFiltroAsync(DateTime fechaDesde, DateTime fechaHasta, int? trabajadorId = null, string? sector = null)
        {
            var lista = new List<Asistencia>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT a.Id, a.TrabajadorId, t.Apellido + ', ' + t.Nombre, t.Legajo, t.Sector,
                               a.Fecha, a.HoraEntrada, a.HoraSalida, a.Estado, a.UsuarioResponsableId,
                               u.NombreCompleto, a.Observaciones, a.FechaRegistro, a.FechaModificacion, a.UsuarioModificacionId
                        FROM dbo.Asistencias a
                        INNER JOIN dbo.Trabajadores t ON a.TrabajadorId = t.Id
                        INNER JOIN dbo.Usuarios u ON a.UsuarioResponsableId = u.Id
                        WHERE a.Fecha BETWEEN @FechaDesde AND @FechaHasta
                          AND (@TrabajadorId IS NULL OR a.TrabajadorId = @TrabajadorId)
                          AND (@Sector IS NULL OR t.Sector = @Sector)
                        ORDER BY a.Fecha DESC, t.Apellido, t.Nombre";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@FechaDesde", fechaDesde.Date);
            cmd.Parameters.AddWithValue("@FechaHasta", fechaHasta.Date);
            cmd.Parameters.AddWithValue("@TrabajadorId", (object?)trabajadorId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Sector", string.IsNullOrWhiteSpace(sector) ? DBNull.Value : sector);

            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(Mapear(r));
            }
            return lista;
        }

        public async Task<Asistencia?> ObtenerPorTrabajadorYFechaAsync(int trabajadorId, DateTime fecha)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT a.Id, a.TrabajadorId, t.Apellido + ', ' + t.Nombre, t.Legajo, t.Sector,
                               a.Fecha, a.HoraEntrada, a.HoraSalida, a.Estado, a.UsuarioResponsableId,
                               u.NombreCompleto, a.Observaciones, a.FechaRegistro, a.FechaModificacion, a.UsuarioModificacionId
                        FROM dbo.Asistencias a
                        INNER JOIN dbo.Trabajadores t ON a.TrabajadorId = t.Id
                        INNER JOIN dbo.Usuarios u ON a.UsuarioResponsableId = u.Id
                        WHERE a.TrabajadorId = @TrabajadorId AND a.Fecha = @Fecha";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@TrabajadorId", trabajadorId);
            cmd.Parameters.AddWithValue("@Fecha", fecha.Date);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? Mapear(r) : null;
        }

        public async Task<Asistencia?> ObtenerPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT a.Id, a.TrabajadorId, t.Apellido + ', ' + t.Nombre, t.Legajo, t.Sector,
                               a.Fecha, a.HoraEntrada, a.HoraSalida, a.Estado, a.UsuarioResponsableId,
                               u.NombreCompleto, a.Observaciones, a.FechaRegistro, a.FechaModificacion, a.UsuarioModificacionId
                        FROM dbo.Asistencias a
                        INNER JOIN dbo.Trabajadores t ON a.TrabajadorId = t.Id
                        INNER JOIN dbo.Usuarios u ON a.UsuarioResponsableId = u.Id
                        WHERE a.Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? Mapear(r) : null;
        }

        public async Task<int> RegistrarEntradaAsync(Asistencia a)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"INSERT INTO dbo.Asistencias (TrabajadorId, Fecha, HoraEntrada, Estado, UsuarioResponsableId, Observaciones, FechaRegistro)
                        OUTPUT INSERTED.Id
                        VALUES (@TrabajadorId, @Fecha, @HoraEntrada, @Estado, @UsuarioResponsableId, @Observaciones, @Ahora)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@TrabajadorId", a.TrabajadorId);
            cmd.Parameters.AddWithValue("@Fecha", a.Fecha.Date);
            cmd.Parameters.AddWithValue("@HoraEntrada", (object?)a.HoraEntrada ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Estado", a.Estado);
            cmd.Parameters.AddWithValue("@UsuarioResponsableId", a.UsuarioResponsableId);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)a.Observaciones ?? DBNull.Value);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<int> RegistrarPresentesFaltantesAsync(DateTime fecha, TimeSpan horaEntrada, int usuarioId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"INSERT INTO dbo.Asistencias (TrabajadorId, Fecha, HoraEntrada, Estado, UsuarioResponsableId, FechaRegistro)
                        SELECT t.Id, @Fecha, @HoraEntrada, 'Presente', @UsuarioId, @Ahora
                        FROM dbo.Trabajadores t
                        WHERE t.Estado = 'Activo'
                          AND (t.FechaIngreso IS NULL OR t.FechaIngreso <= @Fecha)
                          AND NOT EXISTS (SELECT 1 FROM dbo.Asistencias a WHERE a.TrabajadorId = t.Id AND a.Fecha = @Fecha)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Fecha", fecha.Date);
            cmd.Parameters.AddWithValue("@HoraEntrada", horaEntrada);
            cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            return await cmd.ExecuteNonQueryAsync();
        }

        public async Task RegistrarSalidaAsync(int asistenciaId, TimeSpan horaSalida, int usuarioId, string? observaciones)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.Asistencias
                        SET HoraSalida = @HoraSalida,
                            Observaciones = COALESCE(@Observaciones, Observaciones),
                            FechaModificacion = @Ahora,
                            UsuarioModificacionId = @UsuarioId
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", asistenciaId);
            cmd.Parameters.AddWithValue("@HoraSalida", horaSalida);
            cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
            cmd.Parameters.AddWithValue("@Observaciones", string.IsNullOrWhiteSpace(observaciones) ? DBNull.Value : observaciones);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ActualizarAsync(Asistencia a, int usuarioModificacionId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.Asistencias
                        SET HoraEntrada = @HoraEntrada, HoraSalida = @HoraSalida, Estado = @Estado,
                            Observaciones = @Observaciones, FechaModificacion = @Ahora,
                            UsuarioModificacionId = @UsuarioModificacionId
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", a.Id);
            cmd.Parameters.AddWithValue("@HoraEntrada", (object?)a.HoraEntrada ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@HoraSalida", (object?)a.HoraSalida ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Estado", a.Estado);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)a.Observaciones ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UsuarioModificacionId", usuarioModificacionId);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task EliminarAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("DELETE FROM dbo.Asistencias WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task RegistrarAuditoriaAsync(int usuarioId, string modulo, string accion, string entidad, int? entidadId, string detalle)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"INSERT INTO dbo.Auditoria (UsuarioId, Modulo, Accion, Entidad, EntidadId, Detalle, FechaHora)
                        VALUES (@UsuarioId, @Modulo, @Accion, @Entidad, @EntidadId, @Detalle, @Ahora)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
            cmd.Parameters.AddWithValue("@Modulo", modulo);
            cmd.Parameters.AddWithValue("@Accion", accion);
            cmd.Parameters.AddWithValue("@Entidad", entidad);
            cmd.Parameters.AddWithValue("@EntidadId", (object?)entidadId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Detalle", detalle);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            await cmd.ExecuteNonQueryAsync();
        }

        private static Asistencia Mapear(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            TrabajadorId = r.GetInt32(1),
            TrabajadorNombre = r.GetString(2),
            TrabajadorLegajo = r.GetString(3),
            TrabajadorSector = r.GetString(4),
            Fecha = r.GetDateTime(5),
            HoraEntrada = r.IsDBNull(6) ? null : r.GetTimeSpan(6),
            HoraSalida = r.IsDBNull(7) ? null : r.GetTimeSpan(7),
            Estado = r.GetString(8),
            UsuarioResponsableId = r.GetInt32(9),
            UsuarioResponsableNombre = r.GetString(10),
            Observaciones = r.IsDBNull(11) ? null : r.GetString(11),
            FechaRegistro = r.GetDateTime(12),
            FechaModificacion = r.IsDBNull(13) ? null : r.GetDateTime(13),
            UsuarioModificacionId = r.IsDBNull(14) ? null : r.GetInt32(14)
        };
    }
}
