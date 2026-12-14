using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Repositories
{
    public class MovimientosMaterialesRepository : IMovimientosMaterialesRepository
    {
        private readonly Conexion _conexion;

        public MovimientosMaterialesRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<MovimientoMaterial>> ObtenerHistorialAsync(DateTime? desde = null, DateTime? hasta = null, int? materialId = null, int? obraId = null, string? tipo = null)
        {
            var lista = new List<MovimientoMaterial>();
            using var conn = await _conexion.AbrirConexionAsync();
            var sql = @"SELECT mv.Id, mv.MaterialId, m.Codigo, m.Nombre, mv.TipoMovimiento, mv.Cantidad,
                               mv.UnidadMedidaId, um.Abreviatura, mv.StockAnterior, mv.StockResultante,
                               mv.FechaHora, mv.UsuarioResponsableId, u.NombreCompleto,
                               mv.TrabajadorId, t.Apellido + ', ' + t.Nombre,
                               mv.ObraId, o.Nombre, mv.Proveedor, mv.NumeroRemito, mv.MotivoAjuste, mv.Observaciones
                        FROM dbo.MovimientosMateriales mv
                        INNER JOIN dbo.Materiales m ON mv.MaterialId = m.Id
                        INNER JOIN dbo.UnidadesMedida um ON mv.UnidadMedidaId = um.Id
                        INNER JOIN dbo.Usuarios u ON mv.UsuarioResponsableId = u.Id
                        LEFT JOIN dbo.Trabajadores t ON mv.TrabajadorId = t.Id
                        LEFT JOIN dbo.Obras o ON mv.ObraId = o.Id
                        WHERE (@Desde IS NULL OR mv.FechaHora >= @Desde)
                          AND (@HastaExclusivo IS NULL OR mv.FechaHora < @HastaExclusivo)
                          AND (@MaterialId IS NULL OR mv.MaterialId = @MaterialId)
                          AND (@ObraId IS NULL OR mv.ObraId = @ObraId)
                          AND (@Tipo IS NULL OR mv.TipoMovimiento = @Tipo)
                        ORDER BY mv.FechaHora DESC";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Desde", System.Data.SqlDbType.DateTime2).Value = (object?)desde?.Date ?? DBNull.Value;
            cmd.Parameters.Add("@HastaExclusivo", System.Data.SqlDbType.DateTime2).Value = (object?)hasta?.Date.AddDays(1) ?? DBNull.Value;
            cmd.Parameters.AddWithValue("@MaterialId", (object?)materialId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ObraId", (object?)obraId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Tipo", string.IsNullOrWhiteSpace(tipo) ? DBNull.Value : tipo);

            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new MovimientoMaterial
                {
                    Id = r.GetInt32(0),
                    MaterialId = r.GetInt32(1),
                    MaterialCodigo = r.GetString(2),
                    MaterialNombre = r.GetString(3),
                    TipoMovimiento = r.GetString(4),
                    Cantidad = r.GetDecimal(5),
                    UnidadMedidaId = r.GetInt32(6),
                    UnidadAbreviatura = r.GetString(7),
                    StockAnterior = r.GetDecimal(8),
                    StockResultante = r.GetDecimal(9),
                    FechaHora = r.GetDateTime(10),
                    UsuarioResponsableId = r.GetInt32(11),
                    UsuarioResponsableNombre = r.GetString(12),
                    TrabajadorId = r.IsDBNull(13) ? null : r.GetInt32(13),
                    TrabajadorNombre = r.IsDBNull(14) ? "-" : r.GetString(14),
                    ObraId = r.IsDBNull(15) ? null : r.GetInt32(15),
                    ObraNombre = r.IsDBNull(16) ? "Depósito General" : r.GetString(16),
                    Proveedor = r.IsDBNull(17) ? null : r.GetString(17),
                    NumeroRemito = r.IsDBNull(18) ? null : r.GetString(18),
                    MotivoAjuste = r.IsDBNull(19) ? null : r.GetString(19),
                    Observaciones = r.IsDBNull(20) ? null : r.GetString(20)
                });
            }
            return lista;
        }

        public async Task<int> RegistrarMovimientoTransaccionalAsync(MovimientoMaterial mv)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var tx = conn.BeginTransaction();
            try
            {
                // 1. Bloquear fila del material y leer stock actual y unidad
                var sqlSel = @"SELECT m.StockActual, m.UnidadMedidaId, u.PermiteDecimales
                               FROM dbo.Materiales m WITH (UPDLOCK)
                               INNER JOIN dbo.UnidadesMedida u ON m.UnidadMedidaId = u.Id
                               WHERE m.Id = @MaterialId";
                using var cmdSel = new SqlCommand(sqlSel, conn, tx);
                cmdSel.Parameters.AddWithValue("@MaterialId", mv.MaterialId);

                decimal stockAnterior;
                int unidadMaterialId;
                bool permiteDecimales;
                using (var r = await cmdSel.ExecuteReaderAsync())
                {
                    if (!await r.ReadAsync()) throw new InvalidOperationException("Material no encontrado.");
                    stockAnterior = r.GetDecimal(0);
                    unidadMaterialId = r.GetInt32(1);
                    permiteDecimales = r.GetBoolean(2);
                }

                if (!permiteDecimales && mv.Cantidad % 1 != 0)
                    throw new InvalidOperationException("La unidad de medida de este material no permite cantidades decimales.");

                bool sumaStock = mv.TipoMovimiento is "Ingreso" or "Devolucion" or "AjustePositivo";
                decimal stockResultante = sumaStock ? stockAnterior + mv.Cantidad : stockAnterior - mv.Cantidad;

                if (stockResultante < 0)
                    throw new InvalidOperationException($"Stock insuficiente. Stock actual: {stockAnterior.Cantidad()}, solicitado: {mv.Cantidad.Cantidad()}.");

                // 2. Actualizar stock del material
                var sqlUpd = "UPDATE dbo.Materiales SET StockActual = @StockResultante WHERE Id = @MaterialId";
                using var cmdUpd = new SqlCommand(sqlUpd, conn, tx);
                cmdUpd.Parameters.AddWithValue("@StockResultante", stockResultante);
                cmdUpd.Parameters.AddWithValue("@MaterialId", mv.MaterialId);
                await cmdUpd.ExecuteNonQueryAsync();

                // 3. Registrar movimiento histórico
                var sqlIns = @"INSERT INTO dbo.MovimientosMateriales
                               (MaterialId, TipoMovimiento, Cantidad, UnidadMedidaId, StockAnterior, StockResultante,
                                UsuarioResponsableId, TrabajadorId, ObraId, Proveedor, NumeroRemito, MotivoAjuste, Observaciones, FechaHora)
                               OUTPUT INSERTED.Id
                               VALUES
                               (@MaterialId, @TipoMovimiento, @Cantidad, @UnidadMedidaId, @StockAnterior, @StockResultante,
                                @UsuarioResponsableId, @TrabajadorId, @ObraId, @Proveedor, @NumeroRemito, @MotivoAjuste, @Observaciones, @Ahora)";
                using var cmdIns = new SqlCommand(sqlIns, conn, tx);
                cmdIns.Parameters.Add("@Ahora", System.Data.SqlDbType.DateTime2).Value = Reloj.Ahora;
                cmdIns.Parameters.AddWithValue("@MaterialId", mv.MaterialId);
                cmdIns.Parameters.AddWithValue("@TipoMovimiento", mv.TipoMovimiento);
                cmdIns.Parameters.AddWithValue("@Cantidad", mv.Cantidad);
                cmdIns.Parameters.AddWithValue("@UnidadMedidaId", unidadMaterialId);
                cmdIns.Parameters.AddWithValue("@StockAnterior", stockAnterior);
                cmdIns.Parameters.AddWithValue("@StockResultante", stockResultante);
                cmdIns.Parameters.AddWithValue("@UsuarioResponsableId", mv.UsuarioResponsableId);
                cmdIns.Parameters.AddWithValue("@TrabajadorId", (object?)mv.TrabajadorId ?? DBNull.Value);
                cmdIns.Parameters.AddWithValue("@ObraId", (object?)mv.ObraId ?? DBNull.Value);
                cmdIns.Parameters.AddWithValue("@Proveedor", (object?)mv.Proveedor ?? DBNull.Value);
                cmdIns.Parameters.AddWithValue("@NumeroRemito", (object?)mv.NumeroRemito ?? DBNull.Value);
                cmdIns.Parameters.AddWithValue("@MotivoAjuste", (object?)mv.MotivoAjuste ?? DBNull.Value);
                cmdIns.Parameters.AddWithValue("@Observaciones", (object?)mv.Observaciones ?? DBNull.Value);
                int id = Convert.ToInt32(await cmdIns.ExecuteScalarAsync());

                tx.Commit();
                return id;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
    }
}
