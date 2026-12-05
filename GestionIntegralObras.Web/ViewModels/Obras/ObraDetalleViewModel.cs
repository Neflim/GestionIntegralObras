using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Models.Obras;

namespace GestionIntegralObras.Web.ViewModels.Obras
{
    public class ObraDetalleViewModel
    {
        public Obra Obra { get; set; } = new();
        public List<MovimientoMaterial> MovimientosMateriales { get; set; } = new();
        public List<EntregaHerramienta> HerramientasAsignadas { get; set; } = new();
        public List<ConsumoMaterialResumen> ResumenConsumo { get; set; } = new();
        public List<string> TrabajadoresRelacionados { get; set; } = new();
    }

    public class ConsumoMaterialResumen
    {
        public string MaterialCodigo { get; set; } = string.Empty;
        public string MaterialNombre { get; set; } = string.Empty;
        public string Unidad { get; set; } = string.Empty;
        public decimal Salida { get; set; }
        public decimal Devuelto { get; set; }
        public decimal TotalConsumido => Salida - Devuelto;
    }
}
