using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Repositories
{
    public class ObrasRepository : IObrasRepository
    {
        private readonly Conexion _conexion;

        public ObrasRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Obra>> ObtenerTodasAsync(string? estado = null)
        {
            var lista = new List<Obra>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT Id, CodigoObra, Nombre, Descripcion, Direccion, FechaInicio, FechaFinalizacion, Responsable, Estado, FechaCreacion
                        FROM dbo.Obras
                        WHERE (@Estado IS NULL OR Estado = @Estado)
                        ORDER BY FechaInicio DESC";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Estado", string.IsNullOrWhiteSpace(estado) ? DBNull.Value : estado);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(Mapear(r));
            return lista;
        }

        public async Task<Obra?> ObtenerPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT Id, CodigoObra, Nombre, Descripcion, Direccion, FechaInicio, FechaFinalizacion, Responsable, Estado, FechaCreacion
                        FROM dbo.Obras WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? Mapear(r) : null;
        }

        public async Task<string> ProximoCodigoAsync(DateTime fechaInicio)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            return await Codigos.LeerSiguienteAsync(conn, null, "dbo.Obras", "CodigoObra", Codigos.PrefijoObra(fechaInicio), 2);
        }

        public async Task<int> CrearAsync(Obra o)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            o.CodigoObra = await Codigos.LeerSiguienteAsync(conn, tx, "dbo.Obras", "CodigoObra", Codigos.PrefijoObra(o.FechaInicio), 2);
            var sql = @"INSERT INTO dbo.Obras (CodigoObra, Nombre, Descripcion, Direccion, FechaInicio, FechaFinalizacion, Responsable, Estado, FechaCreacion)
                        OUTPUT INSERTED.Id
                        VALUES (@CodigoObra, @Nombre, @Descripcion, @Direccion, @FechaInicio, @FechaFinalizacion, @Responsable, @Estado, @Ahora)";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            cmd.Parameters.AddWithValue("@CodigoObra", o.CodigoObra);
            cmd.Parameters.AddWithValue("@Nombre", o.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)o.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Direccion", o.Direccion);
            cmd.Parameters.AddWithValue("@FechaInicio", o.FechaInicio.Date);
            cmd.Parameters.AddWithValue("@FechaFinalizacion", (object?)o.FechaFinalizacion?.Date ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Responsable", o.Responsable);
            cmd.Parameters.AddWithValue("@Estado", o.Estado);
            var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            tx.Commit();
            return id;
        }

        public async Task ActualizarAsync(Obra o)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.Obras
                        SET Nombre = @Nombre, Descripcion = @Descripcion,
                            Direccion = @Direccion, FechaInicio = @FechaInicio, FechaFinalizacion = @FechaFinalizacion,
                            Responsable = @Responsable, Estado = @Estado
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", o.Id);
            cmd.Parameters.AddWithValue("@Nombre", o.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)o.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Direccion", o.Direccion);
            cmd.Parameters.AddWithValue("@FechaInicio", o.FechaInicio.Date);
            cmd.Parameters.AddWithValue("@FechaFinalizacion", (object?)o.FechaFinalizacion?.Date ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Responsable", o.Responsable);
            cmd.Parameters.AddWithValue("@Estado", o.Estado);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task FinalizarObraAsync(int id, DateTime fechaFinalizacion)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "UPDATE dbo.Obras SET Estado = 'Finalizada', FechaFinalizacion = @Fecha WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Fecha", fechaFinalizacion.Date);
            await cmd.ExecuteNonQueryAsync();
        }

        private static Obra Mapear(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            CodigoObra = r.GetString(1),
            Nombre = r.GetString(2),
            Descripcion = r.IsDBNull(3) ? null : r.GetString(3),
            Direccion = r.GetString(4),
            FechaInicio = r.GetDateTime(5),
            FechaFinalizacion = r.IsDBNull(6) ? null : r.GetDateTime(6),
            Responsable = r.GetString(7),
            Estado = r.GetString(8),
            FechaCreacion = r.GetDateTime(9)
        };
    }
}
