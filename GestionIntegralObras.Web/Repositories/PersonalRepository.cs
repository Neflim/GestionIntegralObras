using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Repositories
{
    public class PersonalRepository : IPersonalRepository
    {
        private readonly Conexion _conexion;

        public PersonalRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Trabajador>> ObtenerTodosAsync(string? busqueda = null, string? sector = null, string? puesto = null, string? estado = null)
        {
            var lista = new List<Trabajador>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT Id, Nombre, Apellido, DNI, Legajo, Sector, Puesto, FechaIngreso, FechaBaja, MotivoBaja, Estado, Observaciones, FechaCreacion, CUIL, FechaNacimiento
                        FROM dbo.Trabajadores
                        WHERE (@Busqueda IS NULL OR Apellido + ' ' + Nombre LIKE @Busqueda OR Nombre + ' ' + Apellido LIKE @Busqueda
                               OR DNI LIKE @Busqueda OR CUIL LIKE @Busqueda OR Legajo LIKE @Busqueda)
                          AND (@Sector IS NULL OR Sector = @Sector)
                          AND (@Puesto IS NULL OR Puesto = @Puesto)
                          AND (@Estado IS NULL OR Estado = @Estado)
                        ORDER BY Apellido, Nombre";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Busqueda", string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : $"%{busqueda.Trim()}%");
            cmd.Parameters.AddWithValue("@Sector", string.IsNullOrWhiteSpace(sector) ? DBNull.Value : sector);
            cmd.Parameters.AddWithValue("@Puesto", string.IsNullOrWhiteSpace(puesto) ? DBNull.Value : puesto);
            cmd.Parameters.AddWithValue("@Estado", string.IsNullOrWhiteSpace(estado) ? DBNull.Value : estado);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(MapearTrabajador(reader));
            }
            return lista;
        }

        public async Task<Trabajador?> ObtenerPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT Id, Nombre, Apellido, DNI, Legajo, Sector, Puesto, FechaIngreso, FechaBaja, MotivoBaja, Estado, Observaciones, FechaCreacion, CUIL, FechaNacimiento
                        FROM dbo.Trabajadores WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? MapearTrabajador(reader) : null;
        }

        public async Task<int> CrearAsync(Trabajador t)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = ComandoAlta(conn, null, t);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        /// <summary>Alta de varios trabajadores a la vez: si uno falla no se guarda ninguno.</summary>
        public async Task CrearVariosAsync(List<Trabajador> trabajadores)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            foreach (var t in trabajadores)
            {
                using var cmd = ComandoAlta(conn, tx, t);
                await cmd.ExecuteScalarAsync();
            }
            tx.Commit();
        }

        private static SqlCommand ComandoAlta(SqlConnection conn, SqlTransaction? tx, Trabajador t)
        {
            var sql = @"INSERT INTO dbo.Trabajadores (Nombre, Apellido, DNI, Legajo, Sector, Puesto, FechaIngreso, Estado, Observaciones, CUIL, FechaNacimiento, FechaCreacion)
                        OUTPUT INSERTED.Id
                        VALUES (@Nombre, @Apellido, @DNI, @Legajo, @Sector, @Puesto, @FechaIngreso, @Estado, @Observaciones, @CUIL, @FechaNacimiento, @Ahora)";
            var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@Nombre", t.Nombre);
            cmd.Parameters.AddWithValue("@Apellido", t.Apellido);
            cmd.Parameters.AddWithValue("@DNI", t.DNI);
            cmd.Parameters.AddWithValue("@Legajo", t.Legajo);
            cmd.Parameters.AddWithValue("@Sector", t.Sector);
            cmd.Parameters.AddWithValue("@Puesto", t.Puesto);
            cmd.Parameters.AddWithValue("@FechaIngreso", (object?)t.FechaIngreso?.Date ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CUIL", (object?)t.CUIL ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@FechaNacimiento", (object?)t.FechaNacimiento?.Date ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Estado", t.Estado);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)t.Observaciones ?? DBNull.Value);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            return cmd;
        }

        public async Task ActualizarAsync(Trabajador t)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.Trabajadores
                        SET Nombre = @Nombre, Apellido = @Apellido, DNI = @DNI, Legajo = @Legajo,
                            Sector = @Sector, Puesto = @Puesto, FechaIngreso = @FechaIngreso,
                            Estado = @Estado, Observaciones = @Observaciones,
                            CUIL = @CUIL, FechaNacimiento = @FechaNacimiento,
                            FechaBaja = CASE WHEN @Estado = 'Inactivo' THEN COALESCE(FechaBaja, @Hoy) ELSE NULL END,
                            MotivoBaja = CASE WHEN @Estado = 'Inactivo' THEN MotivoBaja ELSE NULL END
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", t.Id);
            cmd.Parameters.AddWithValue("@Nombre", t.Nombre);
            cmd.Parameters.AddWithValue("@Apellido", t.Apellido);
            cmd.Parameters.AddWithValue("@DNI", t.DNI);
            cmd.Parameters.AddWithValue("@Legajo", t.Legajo);
            cmd.Parameters.AddWithValue("@Sector", t.Sector);
            cmd.Parameters.AddWithValue("@Puesto", t.Puesto);
            cmd.Parameters.AddWithValue("@FechaIngreso", (object?)t.FechaIngreso?.Date ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CUIL", (object?)t.CUIL ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@FechaNacimiento", (object?)t.FechaNacimiento?.Date ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Estado", t.Estado);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)t.Observaciones ?? DBNull.Value);
            cmd.Parameters.Add("@Hoy", System.Data.SqlDbType.Date).Value = Reloj.Hoy;
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DarDeBajaAsync(int id, string motivoBaja)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.Trabajadores
                        SET Estado = 'Inactivo', FechaBaja = @Hoy, MotivoBaja = @MotivoBaja
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@MotivoBaja", motivoBaja);
            cmd.Parameters.Add("@Hoy", System.Data.SqlDbType.Date).Value = Reloj.Hoy;
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<string>> ObtenerSectoresAsync()
        {
            var lista = new List<string>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT DISTINCT Sector FROM dbo.Trabajadores ORDER BY Sector", conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) lista.Add(reader.GetString(0));
            return lista;
        }

        public async Task<List<string>> ObtenerPuestosAsync()
        {
            var lista = new List<string>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT DISTINCT Puesto FROM dbo.Trabajadores ORDER BY Puesto", conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) lista.Add(reader.GetString(0));
            return lista;
        }

        private static Trabajador MapearTrabajador(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            Nombre = r.GetString(1),
            Apellido = r.GetString(2),
            DNI = r.GetString(3),
            Legajo = r.GetString(4),
            Sector = r.GetString(5),
            Puesto = r.GetString(6),
            FechaIngreso = r.IsDBNull(7) ? null : r.GetDateTime(7),
            FechaBaja = r.IsDBNull(8) ? null : r.GetDateTime(8),
            MotivoBaja = r.IsDBNull(9) ? null : r.GetString(9),
            Estado = r.GetString(10),
            Observaciones = r.IsDBNull(11) ? null : r.GetString(11),
            FechaCreacion = r.GetDateTime(12),
            CUIL = r.IsDBNull(13) ? null : r.GetString(13),
            FechaNacimiento = r.IsDBNull(14) ? null : r.GetDateTime(14)
        };
    }
}
