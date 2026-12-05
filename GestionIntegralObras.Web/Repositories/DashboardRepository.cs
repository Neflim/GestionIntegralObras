using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.ViewModels.Reportes;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Repositories
{
    public class DashboardRepository : IDashboardRepository
    {
        private readonly Conexion _conexion;

        public DashboardRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<DashboardViewModel> ObtenerTotalesAsync(DateTime hoy)
        {
            var sql = @"SELECT
                (SELECT COUNT(*) FROM dbo.Trabajadores WHERE Estado = 'Activo'),
                (SELECT COUNT(*) FROM dbo.Asistencias a INNER JOIN dbo.Trabajadores t ON t.Id = a.TrabajadorId
                  WHERE a.Fecha = @Hoy AND t.Estado = 'Activo' AND a.Estado IN ('Presente', 'Tardanza')),
                (SELECT COUNT(*) FROM dbo.Asistencias a INNER JOIN dbo.Trabajadores t ON t.Id = a.TrabajadorId
                  WHERE a.Fecha = @Hoy AND t.Estado = 'Activo' AND a.Estado IN ('Ausente', 'Justificado')),
                (SELECT ISNULL(SUM(CantidadDisponible), 0) FROM dbo.Herramientas),
                (SELECT ISNULL(SUM(CantidadTotal - CantidadDisponible), 0) FROM dbo.Herramientas),
                (SELECT ISNULL(SUM(CantidadDevuelta), 0) FROM dbo.DevolucionesHerramientas WHERE EstadoDevolucion = 'Danada'),
                (SELECT COUNT(*) FROM dbo.Materiales WHERE Estado = 'Activo'),
                (SELECT COUNT(*) FROM dbo.Materiales WHERE Estado = 'Activo' AND StockActual <= StockMinimo),
                (SELECT COUNT(*) FROM dbo.MovimientosMateriales WHERE FechaHora >= @Hoy AND FechaHora < DATEADD(DAY, 1, CAST(@Hoy AS DATETIME2))),
                (SELECT COUNT(*) FROM dbo.Obras WHERE Estado = 'Activa'),
                (SELECT COUNT(*) FROM dbo.EntregasViandas WHERE Fecha = @Hoy AND Estado = 'Entregada'),
                (SELECT COUNT(*) FROM dbo.EntregasViandas WHERE Fecha = @Hoy AND Estado = 'Pendiente')";

            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Hoy", System.Data.SqlDbType.Date).Value = hoy.Date;
            using var r = await cmd.ExecuteReaderAsync();
            await r.ReadAsync();

            int activos = r.GetInt32(0), presentes = r.GetInt32(1), ausentes = r.GetInt32(2);
            return new DashboardViewModel
            {
                TotalTrabajadoresActivos = activos,
                TrabajadoresPresentesHoy = presentes,
                TrabajadoresAusentesHoy = ausentes,
                TrabajadoresSinCargarHoy = Math.Max(0, activos - presentes - ausentes),
                HerramientasDisponibles = r.GetInt32(3),
                HerramientasPrestadas = Math.Max(0, r.GetInt32(4) - r.GetInt32(5)),
                MaterialesEnInventario = r.GetInt32(6),
                MaterialesStockBajo = r.GetInt32(7),
                MovimientosMaterialesHoy = r.GetInt32(8),
                ObrasActivas = r.GetInt32(9),
                ViandasEntregadasHoy = r.GetInt32(10),
                ViandasPendientesHoy = r.GetInt32(11)
            };
        }
    }
}
