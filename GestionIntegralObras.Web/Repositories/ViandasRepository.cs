using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Models.Viandas;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Repositories
{
    public class ViandasRepository : IViandasRepository
    {
        private readonly Conexion _conexion;

        public ViandasRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        private const string SelectJornada = @"SELECT Id, Fecha, Turno, ViandasRecibidas, ViandasEntregadas, ViandasSobrantes, ViandasFaltantes, Cerrada, FechaCierre, UsuarioCierreId, Observaciones
                                               FROM dbo.ViandasJornada ";

        private const string SelectEntrega = @"ev.Id, ev.JornadaId, ev.TrabajadorId, t.Apellido + ', ' + t.Nombre, t.Legajo, t.Sector,
                               ev.Fecha, ev.Turno, ev.Estado, ev.HoraEntrega, ev.UsuarioResponsableId, u.NombreCompleto, ev.Observaciones, ev.FechaModificacion
                        FROM dbo.EntregasViandas ev
                        INNER JOIN dbo.Trabajadores t ON ev.TrabajadorId = t.Id
                        INNER JOIN dbo.Usuarios u ON ev.UsuarioResponsableId = u.Id ";

        private const string SqlAgregarFaltantes = @"
            INSERT INTO dbo.EntregasViandas (JornadaId, TrabajadorId, Fecha, Turno, Estado, UsuarioResponsableId)
            SELECT j.Id, t.Id, j.Fecha, j.Turno, 'Pendiente', @UsuarioId
            FROM dbo.ViandasJornada j
            INNER JOIN dbo.Trabajadores t ON t.Estado = 'Activo' AND (t.FechaIngreso IS NULL OR t.FechaIngreso <= j.Fecha)
            WHERE j.Id = @JornadaId AND j.Cerrada = 0
              AND NOT EXISTS (SELECT 1 FROM dbo.EntregasViandas ev
                              WHERE ev.TrabajadorId = t.Id AND ev.Fecha = j.Fecha AND ev.Turno = j.Turno);";

        private const string SqlRecalcular = @"
            UPDATE j
            SET ViandasEntregadas = c.N,
                ViandasSobrantes = CASE WHEN j.ViandasRecibidas > c.N THEN j.ViandasRecibidas - c.N ELSE 0 END,
                ViandasFaltantes = CASE WHEN c.N > j.ViandasRecibidas THEN c.N - j.ViandasRecibidas ELSE 0 END
            FROM dbo.ViandasJornada j
            CROSS APPLY (SELECT COUNT(*) AS N FROM dbo.EntregasViandas e WHERE e.JornadaId = j.Id AND e.Estado = 'Entregada') c
            WHERE j.Id = @JornadaId;";

        private const string MensajeCerrado = "El día está cerrado o el registro ya no existe. No se hicieron cambios.";

        public async Task<ViandaJornada?> ObtenerJornadaAsync(DateTime fecha, string turno)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand(SelectJornada + "WHERE Fecha = @Fecha AND Turno = @Turno", conn);
            cmd.Parameters.AddWithValue("@Fecha", fecha.Date);
            cmd.Parameters.AddWithValue("@Turno", turno);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? MapearJornada(r) : null;
        }

        public async Task IniciarJornadaAsync(DateTime fecha, string turno, int usuarioId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            var sql = @"IF NOT EXISTS (SELECT 1 FROM dbo.ViandasJornada WITH (UPDLOCK, HOLDLOCK) WHERE Fecha = @Fecha AND Turno = @Turno)
                            INSERT INTO dbo.ViandasJornada (Fecha, Turno) VALUES (@Fecha, @Turno);
                        SELECT Id FROM dbo.ViandasJornada WHERE Fecha = @Fecha AND Turno = @Turno;";
            int jornadaId;
            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@Fecha", fecha.Date);
                cmd.Parameters.AddWithValue("@Turno", turno);
                jornadaId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }
            using (var cmd = new SqlCommand(SqlAgregarFaltantes, conn, tx))
            {
                cmd.Parameters.AddWithValue("@JornadaId", jornadaId);
                cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
                await cmd.ExecuteNonQueryAsync();
            }
            tx.Commit();
        }

        public async Task AgregarTrabajadoresFaltantesAsync(int jornadaId, int usuarioId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand(SqlAgregarFaltantes, conn);
            cmd.Parameters.AddWithValue("@JornadaId", jornadaId);
            cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<EntregaVianda>> ObtenerEntregasJornadaAsync(int jornadaId)
        {
            var lista = new List<EntregaVianda>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT " + SelectEntrega + "WHERE ev.JornadaId = @JornadaId ORDER BY t.Apellido, t.Nombre", conn);
            cmd.Parameters.AddWithValue("@JornadaId", jornadaId);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearEntrega(r));
            return lista;
        }

        public async Task ActualizarEntregaAsync(int entregaId, string estado, int usuarioId, string? observaciones, TimeSpan? hora = null)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            var sqlUpd = @"UPDATE ev
                           SET Estado = @Estado,
                               HoraEntrega = CASE WHEN @Estado <> 'Entregada' THEN NULL
                                                  WHEN ev.Estado = 'Entregada' THEN ev.HoraEntrega
                                                  ELSE @Hora END,
                               UsuarioResponsableId = @UsuarioId,
                               Observaciones = @Observaciones,
                               FechaModificacion = @Ahora
                           OUTPUT INSERTED.JornadaId
                           FROM dbo.EntregasViandas ev
                           INNER JOIN dbo.ViandasJornada j ON j.Id = ev.JornadaId
                           WHERE ev.Id = @Id AND j.Cerrada = 0";
            object? jornadaId;
            using (var cmd = new SqlCommand(sqlUpd, conn, tx))
            {
                cmd.Parameters.AddWithValue("@Id", entregaId);
                cmd.Parameters.AddWithValue("@Estado", estado);
                cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
                cmd.Parameters.AddWithValue("@Observaciones", string.IsNullOrWhiteSpace(observaciones) ? DBNull.Value : observaciones.Trim());
                cmd.Parameters.Add("@Hora", System.Data.SqlDbType.Time).Value = hora ?? Reloj.HoraActual;
                cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
                jornadaId = await cmd.ExecuteScalarAsync();
            }
            // Si no se hace Commit, la transacción se deshace sola al salir
            if (jornadaId == null) throw new InvalidOperationException(MensajeCerrado);

            await RecalcularAsync(conn, tx, Convert.ToInt32(jornadaId));
            tx.Commit();
        }

        public async Task<int> MarcarPendientesComoEntregadasAsync(int jornadaId, int usuarioId, TimeSpan? hora = null)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            var sql = @"UPDATE ev
                        SET Estado = 'Entregada', HoraEntrega = @Hora,
                            UsuarioResponsableId = @UsuarioId, FechaModificacion = @Ahora
                        FROM dbo.EntregasViandas ev
                        INNER JOIN dbo.ViandasJornada j ON j.Id = ev.JornadaId
                        WHERE ev.JornadaId = @JornadaId AND ev.Estado = 'Pendiente' AND j.Cerrada = 0";
            int cantidad;
            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@JornadaId", jornadaId);
                cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
                cmd.Parameters.Add("@Hora", System.Data.SqlDbType.Time).Value = hora ?? Reloj.HoraActual;
                cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
                cantidad = await cmd.ExecuteNonQueryAsync();
            }
            await RecalcularAsync(conn, tx, jornadaId);
            tx.Commit();
            return cantidad;
        }

        public async Task ActualizarRecibidasAsync(int jornadaId, int recibidas, string? observaciones)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            var sql = @"UPDATE dbo.ViandasJornada
                        SET ViandasRecibidas = @Recibidas, Observaciones = @Observaciones
                        WHERE Id = @Id AND Cerrada = 0";
            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@Id", jornadaId);
                cmd.Parameters.AddWithValue("@Recibidas", recibidas);
                cmd.Parameters.AddWithValue("@Observaciones", string.IsNullOrWhiteSpace(observaciones) ? DBNull.Value : observaciones.Trim());
                if (await cmd.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException(MensajeCerrado);
            }
            await RecalcularAsync(conn, tx, jornadaId);
            tx.Commit();
        }

        public async Task CerrarJornadaAsync(int jornadaId, int usuarioId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.ViandasJornada
                        SET Cerrada = 1, FechaCierre = @Ahora, UsuarioCierreId = @UsuarioId
                        WHERE Id = @Id AND Cerrada = 0";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", jornadaId);
            cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            if (await cmd.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException(MensajeCerrado);
        }

        public async Task ReabrirJornadaAsync(int jornadaId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.ViandasJornada SET Cerrada = 0, FechaCierre = NULL, UsuarioCierreId = NULL WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", jornadaId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<ViandaJornada>> ObtenerHistorialJornadasAsync(DateTime desde, DateTime hasta)
        {
            var lista = new List<ViandaJornada>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand(SelectJornada + "WHERE Fecha BETWEEN @Desde AND @Hasta ORDER BY Fecha DESC, Turno", conn);
            cmd.Parameters.AddWithValue("@Desde", desde.Date);
            cmd.Parameters.AddWithValue("@Hasta", hasta.Date);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearJornada(r));
            return lista;
        }

        public async Task<List<EntregaVianda>> ObtenerDetalleEntregasAsync(DateTime desde, DateTime hasta, string? turno = null)
        {
            var lista = new List<EntregaVianda>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "SELECT " + SelectEntrega + @"WHERE ev.Fecha BETWEEN @Desde AND @Hasta
                          AND (@Turno IS NULL OR ev.Turno = @Turno)
                        ORDER BY ev.Fecha DESC, ev.Turno, t.Apellido, t.Nombre";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Desde", desde.Date);
            cmd.Parameters.AddWithValue("@Hasta", hasta.Date);
            cmd.Parameters.AddWithValue("@Turno", string.IsNullOrWhiteSpace(turno) ? DBNull.Value : turno);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearEntrega(r));
            return lista;
        }

        public async Task<List<EntregaVianda>> ObtenerIncidenciasRecientesAsync()
        {
            var lista = new List<EntregaVianda>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT TOP 10 " + SelectEntrega + "WHERE ev.Estado = 'Incidencia' ORDER BY ev.Fecha DESC", conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearEntrega(r));
            return lista;
        }

        private static async Task RecalcularAsync(SqlConnection conn, SqlTransaction tx, int jornadaId)
        {
            using var cmd = new SqlCommand(SqlRecalcular, conn, tx);
            cmd.Parameters.AddWithValue("@JornadaId", jornadaId);
            await cmd.ExecuteNonQueryAsync();
        }

        private static ViandaJornada MapearJornada(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            Fecha = r.GetDateTime(1),
            Turno = r.GetString(2),
            ViandasRecibidas = r.GetInt32(3),
            ViandasEntregadas = r.GetInt32(4),
            ViandasSobrantes = r.GetInt32(5),
            ViandasFaltantes = r.GetInt32(6),
            Cerrada = r.GetBoolean(7),
            FechaCierre = r.IsDBNull(8) ? null : r.GetDateTime(8),
            UsuarioCierreId = r.IsDBNull(9) ? null : r.GetInt32(9),
            Observaciones = r.IsDBNull(10) ? null : r.GetString(10)
        };

        private static EntregaVianda MapearEntrega(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            JornadaId = r.GetInt32(1),
            TrabajadorId = r.GetInt32(2),
            TrabajadorNombre = r.GetString(3),
            TrabajadorLegajo = r.GetString(4),
            TrabajadorSector = r.GetString(5),
            Fecha = r.GetDateTime(6),
            Turno = r.GetString(7),
            Estado = r.GetString(8),
            HoraEntrega = r.IsDBNull(9) ? null : r.GetTimeSpan(9),
            UsuarioResponsableId = r.GetInt32(10),
            UsuarioResponsableNombre = r.GetString(11),
            Observaciones = r.IsDBNull(12) ? null : r.GetString(12),
            FechaModificacion = r.IsDBNull(13) ? null : r.GetDateTime(13)
        };
    }
}
