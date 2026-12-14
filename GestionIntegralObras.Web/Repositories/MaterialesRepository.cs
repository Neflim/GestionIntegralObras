using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.UnidadesMedida;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Repositories
{
    public class MaterialesRepository : IMaterialesRepository
    {
        private readonly Conexion _conexion;

        public MaterialesRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Material>> ObtenerTodosAsync(string? busqueda = null, int? categoriaId = null, string? disponibilidad = null)
        {
            var lista = new List<Material>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT m.Id, m.Codigo, m.Nombre, m.Descripcion, m.CategoriaId, c.Nombre,
                               m.UnidadMedidaId, u.Nombre, u.Abreviatura, u.PermiteDecimales,
                               m.StockActual, m.StockMinimo, m.Estado, m.Observaciones, m.FechaCreacion
                        FROM dbo.Materiales m
                        INNER JOIN dbo.CategoriasMateriales c ON m.CategoriaId = c.Id
                        INNER JOIN dbo.UnidadesMedida u ON m.UnidadMedidaId = u.Id
                        WHERE m.Estado = CASE WHEN @Disponibilidad = 'Inactivos' THEN 'Inactivo' ELSE 'Activo' END
                          AND (@Busqueda IS NULL OR m.Nombre LIKE @Busqueda OR m.Codigo LIKE @Busqueda)
                          AND (@CategoriaId IS NULL OR m.CategoriaId = @CategoriaId)
                          AND (
                               @Disponibilidad IS NULL
                               OR @Disponibilidad = 'Inactivos'
                               OR (@Disponibilidad = 'StockBajo' AND m.StockActual <= m.StockMinimo)
                               OR (@Disponibilidad = 'SinStock' AND m.StockActual = 0)
                               OR (@Disponibilidad = 'ConStock' AND m.StockActual > 0)
                          )
                        ORDER BY m.Nombre";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Busqueda", string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : $"%{busqueda.Trim()}%");
            cmd.Parameters.AddWithValue("@CategoriaId", (object?)categoriaId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Disponibilidad", string.IsNullOrWhiteSpace(disponibilidad) || disponibilidad == "Todos" ? DBNull.Value : disponibilidad);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lista.Add(Mapear(r));
            return lista;
        }

        public async Task<Material?> ObtenerPorIdAsync(int id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT m.Id, m.Codigo, m.Nombre, m.Descripcion, m.CategoriaId, c.Nombre,
                               m.UnidadMedidaId, u.Nombre, u.Abreviatura, u.PermiteDecimales,
                               m.StockActual, m.StockMinimo, m.Estado, m.Observaciones, m.FechaCreacion
                        FROM dbo.Materiales m
                        INNER JOIN dbo.CategoriasMateriales c ON m.CategoriaId = c.Id
                        INNER JOIN dbo.UnidadesMedida u ON m.UnidadMedidaId = u.Id
                        WHERE m.Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? Mapear(r) : null;
        }

        public async Task<string> ProximoCodigoAsync()
        {
            using var conn = await _conexion.AbrirConexionAsync();
            return await Codigos.LeerSiguienteAsync(conn, null, "dbo.Materiales", "Codigo", Codigos.PrefijoMaterial, 3);
        }

        public async Task<int> CrearAsync(Material m)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            m.Codigo = await Codigos.LeerSiguienteAsync(conn, tx, "dbo.Materiales", "Codigo", Codigos.PrefijoMaterial, 3);
            var sql = @"INSERT INTO dbo.Materiales (Codigo, Nombre, Descripcion, CategoriaId, UnidadMedidaId, StockActual, StockMinimo, Estado, Observaciones, FechaCreacion)
                        OUTPUT INSERTED.Id
                        VALUES (@Codigo, @Nombre, @Descripcion, @CategoriaId, @UnidadMedidaId, @StockActual, @StockMinimo, 'Activo', @Observaciones, @Ahora)";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
            cmd.Parameters.AddWithValue("@Codigo", m.Codigo);
            cmd.Parameters.AddWithValue("@Nombre", m.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)m.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CategoriaId", m.CategoriaId);
            cmd.Parameters.AddWithValue("@UnidadMedidaId", m.UnidadMedidaId);
            cmd.Parameters.AddWithValue("@StockActual", m.StockActual);
            cmd.Parameters.AddWithValue("@StockMinimo", m.StockMinimo);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)m.Observaciones ?? DBNull.Value);
            var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            tx.Commit();
            return id;
        }

        public async Task ActualizarAsync(Material m)
        {
            // No se permite cambiar el StockActual directamente desde la edición de ficha
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"UPDATE dbo.Materiales
                        SET Nombre = @Nombre, Descripcion = @Descripcion,
                            CategoriaId = @CategoriaId, UnidadMedidaId = @UnidadMedidaId,
                            StockMinimo = @StockMinimo, Estado = @Estado, Observaciones = @Observaciones
                        WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", m.Id);
            cmd.Parameters.AddWithValue("@Estado", m.Estado);
            cmd.Parameters.AddWithValue("@Nombre", m.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)m.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CategoriaId", m.CategoriaId);
            cmd.Parameters.AddWithValue("@UnidadMedidaId", m.UnidadMedidaId);
            cmd.Parameters.AddWithValue("@StockMinimo", m.StockMinimo);
            cmd.Parameters.AddWithValue("@Observaciones", (object?)m.Observaciones ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<bool> TieneMovimientosAsync(int materialId)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.MovimientosMateriales WHERE MaterialId = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", materialId);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        public async Task<List<CategoriaMaterial>> ObtenerCategoriasAsync(bool soloActivas = false)
        {
            var lista = new List<CategoriaMaterial>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "SELECT Id, Nombre, Descripcion, Activa FROM dbo.CategoriasMateriales WHERE (@SoloActivas = 0 OR Activa = 1) ORDER BY Nombre";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@SoloActivas", soloActivas ? 1 : 0);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new CategoriaMaterial
                {
                    Id = r.GetInt32(0),
                    Nombre = r.GetString(1),
                    Descripcion = r.IsDBNull(2) ? null : r.GetString(2),
                    Activa = r.GetBoolean(3)
                });
            }
            return lista;
        }

        public async Task<int> CrearCategoriaAsync(CategoriaMaterial c)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "INSERT INTO dbo.CategoriasMateriales (Nombre, Descripcion, Activa) OUTPUT INSERTED.Id VALUES (@Nombre, @Descripcion, 1)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Nombre", c.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)c.Descripcion ?? DBNull.Value);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task ActualizarCategoriaAsync(CategoriaMaterial c)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = "UPDATE dbo.CategoriasMateriales SET Nombre = @Nombre, Descripcion = @Descripcion WHERE Id = @Id";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", c.Id);
            cmd.Parameters.AddWithValue("@Nombre", c.Nombre);
            cmd.Parameters.AddWithValue("@Descripcion", (object?)c.Descripcion ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task CambiarEstadoCategoriaAsync(int id, bool activa)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("UPDATE dbo.CategoriasMateriales SET Activa = @Activa WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Activa", activa);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<UnidadMedida>> ObtenerUnidadesMedidaAsync()
        {
            var lista = new List<UnidadMedida>();
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("SELECT Id, Nombre, Abreviatura, PermiteDecimales, Activa FROM dbo.UnidadesMedida WHERE Activa = 1 ORDER BY Nombre", conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new UnidadMedida
                {
                    Id = r.GetInt32(0),
                    Nombre = r.GetString(1),
                    Abreviatura = r.GetString(2),
                    PermiteDecimales = r.GetBoolean(3),
                    Activa = r.GetBoolean(4)
                });
            }
            return lista;
        }

        private static Material Mapear(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            Codigo = r.GetString(1),
            Nombre = r.GetString(2),
            Descripcion = r.IsDBNull(3) ? null : r.GetString(3),
            CategoriaId = r.GetInt32(4),
            CategoriaNombre = r.GetString(5),
            UnidadMedidaId = r.GetInt32(6),
            UnidadMedidaNombre = r.GetString(7),
            UnidadMedidaAbreviatura = r.GetString(8),
            PermiteDecimales = r.GetBoolean(9),
            StockActual = r.GetDecimal(10),
            StockMinimo = r.GetDecimal(11),
            Estado = r.GetString(12),
            Observaciones = r.IsDBNull(13) ? null : r.GetString(13),
            FechaCreacion = r.GetDateTime(14)
        };
    }
}
