using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.Viandas;

namespace GestionIntegralObras.Web.ViewModels.Reportes
{
    public class DashboardViewModel
    {
        public int TotalTrabajadoresActivos { get; set; }
        public int TrabajadoresPresentesHoy { get; set; }
        public int TrabajadoresAusentesHoy { get; set; }
        public int TrabajadoresSinCargarHoy { get; set; }
        public int HerramientasDisponibles { get; set; }
        public int HerramientasPrestadas { get; set; }
        public int MaterialesEnInventario { get; set; }
        public int MaterialesStockBajo { get; set; }
        public int MovimientosMaterialesHoy { get; set; }
        public int ObrasActivas { get; set; }
        public int ViandasEntregadasHoy { get; set; }
        public int ViandasPendientesHoy { get; set; }

        public List<Material> AlertasStockBajo { get; set; } = new();
        public List<EntregaHerramienta> AlertasDevolucionesPendientes { get; set; } = new();
        public List<EntregaVianda> AlertasIncidenciasViandas { get; set; } = new();
    }

    public class ReporteFiltroViewModel
    {
        public static readonly Dictionary<string, string> Tipos = new()
        {
            ["Asistencias"] = "Asistencias",
            ["Viandas"] = "Viandas: totales por día",
            ["ViandasDetalle"] = "Viandas: detalle por trabajador",
            ["Personal"] = "Listado de personal",
            ["HerramientasPrestadas"] = "Entregas de herramientas",
            ["StockBajo"] = "Materiales con bajo stock",
            ["MovimientosMateriales"] = "Movimientos de materiales"
        };

        public string TipoReporte { get; set; } = "Asistencias";
        public DateTime FechaDesde { get; set; } = DateTime.Today.AddDays(-30);
        public DateTime FechaHasta { get; set; } = DateTime.Today;
        public int? TrabajadorId { get; set; }
        public int? MaterialId { get; set; }
        public int? HerramientaId { get; set; }
        public int? ObraId { get; set; }
        public string? Turno { get; set; }
        public string? EstadoTrabajador { get; set; }
        public List<string> Columnas { get; set; } = new();
        public List<List<string>> Filas { get; set; } = new();
        public string? Error { get; set; }

        public string Titulo => Tipos.TryGetValue(TipoReporte ?? "", out var titulo) ? titulo : "Reporte";
        public bool UsaFechas => TipoReporte != "StockBajo" && TipoReporte != "Personal";
    }
}
