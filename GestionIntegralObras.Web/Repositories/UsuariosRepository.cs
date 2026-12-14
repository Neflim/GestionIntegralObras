using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Repositories
{
    public class UsuariosRepository : IUsuariosRepository
    {
        private readonly Conexion _conexion;

        public UsuariosRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<Usuario?> ObtenerPorNombreUsuarioAsync(string nombreUsuario)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT u.Id, u.NombreCompleto, u.NombreUsuario, u.Email, u.PasswordHash, u.RolId, r.Nombre, u.Activo, u.FechaCreacion, u.UltimoAcceso
                        FROM dbo.Usuarios u
                        INNER JOIN dbo.Roles r ON u.RolId = r.Id
                        WHERE u.NombreUsuario = @NombreUsuario";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@NombreUsuario", nombreUsuario);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? MapearUsuario(r) : null;
        }

        public async Task<Usuario?> ObtenerPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT u.Id, u.NombreCompleto, u.NombreUsuario, u.Email, u.PasswordHash, u.RolId, r.Nombre, u.Activo, u.FechaCreacion, u.UltimoAcceso
                        FROM dbo.Usuarios u
                        INNER JOIN dbo.Roles r ON u.RolId = r.Id
                        WHERE u.Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? MapearUsuario(r) : null;
        }

        public async Task<List<Usuario>> ObtenerTodosAsync()
        {
            var lista = new List<Usuario>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT u.Id, u.NombreCompleto, u.NombreUsuario, u.Email, u.PasswordHash, u.RolId, r.Nombre, u.Activo, u.FechaCreacion, u.UltimoAcceso
                        FROM dbo.Usuarios u
                        INNER JOIN dbo.Roles r ON u.RolId = r.Id
                        ORDER BY u.NombreCompleto";
            using var cmd = new SqlCommand(sql, conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(MapearUsuario(r));
            return lista;
        }

        public async Task<List<Rol>> ObtenerRolesAsync()
        {
            var lista = new List<Rol>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT Id, Nombre, Descripcion FROM dbo.Roles ORDER BY Id", conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new Rol
                {
                    Id = r.GetInt32(0),
                    Nombre = r.GetString(1),
                    Descripcion = r.IsDBNull(2) ? null : r.GetString(2)
                });
            }
            return lista;
        }

        public async Task<int> CrearAsync(Usuario u)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"INSERT INTO dbo.Usuarios (NombreCompleto, NombreUsuario, Email, PasswordHash, RolId, Activo, FechaCreacion)
                        OUTPUT INSERTED.Id
                        VALUES (@NombreCompleto, @NombreUsuario, @Email, @PasswordHash, @RolId, 1, @Ahora)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            cmd.Parameters.AddWithValue("@NombreCompleto", u.NombreCompleto);
            cmd.Parameters.AddWithValue("@NombreUsuario", u.NombreUsuario);
            cmd.Parameters.AddWithValue("@Email", u.Email);
            cmd.Parameters.AddWithValue("@PasswordHash", u.PasswordHash);
            cmd.Parameters.AddWithValue("@RolId", u.RolId);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task ActualizarAsync(Usuario u)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.Usuarios SET NombreCompleto = @NombreCompleto, Email = @Email, RolId = @RolId WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", u.Id);
            cmd.Parameters.AddWithValue("@NombreCompleto", u.NombreCompleto);
            cmd.Parameters.AddWithValue("@Email", u.Email);
            cmd.Parameters.AddWithValue("@RolId", u.RolId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ActualizarEstadoAsync(int id, bool activo)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.Usuarios SET Activo = @Activo WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Activo", activo);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ActualizarUltimoAccesoAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.Usuarios SET UltimoAcceso = @Ahora WHERE Id = @Id", conn);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ActualizarPasswordHashAsync(int id, string hash)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.Usuarios SET PasswordHash = @Hash WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Hash", hash);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<AuditoriaRegistro>> ObtenerAuditoriaAsync(int top = 100)
        {
            var lista = new List<AuditoriaRegistro>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT TOP (@Top) a.Id, a.FechaHora, a.UsuarioId, u.NombreCompleto, a.Modulo, a.Accion, a.Entidad, a.EntidadId, a.Detalle
                        FROM dbo.Auditoria a
                        INNER JOIN dbo.Usuarios u ON a.UsuarioId = u.Id
                        ORDER BY a.FechaHora DESC";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Top", top);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new AuditoriaRegistro
                {
                    Id = r.GetInt32(0),
                    FechaHora = r.GetDateTime(1),
                    UsuarioId = r.GetInt32(2),
                    UsuarioNombre = r.GetString(3),
                    Modulo = r.GetString(4),
                    Accion = r.GetString(5),
                    Entidad = r.GetString(6),
                    EntidadId = r.IsDBNull(7) ? null : r.GetInt32(7),
                    Detalle = r.GetString(8)
                });
            }
            return lista;
        }

        private static Usuario MapearUsuario(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            NombreCompleto = r.GetString(1),
            NombreUsuario = r.GetString(2),
            Email = r.GetString(3),
            PasswordHash = r.GetString(4),
            RolId = r.GetInt32(5),
            RolNombre = r.GetString(6),
            Activo = r.GetBoolean(7),
            FechaCreacion = r.GetDateTime(8),
            UltimoAcceso = r.IsDBNull(9) ? null : r.GetDateTime(9)
        };
    }
}
