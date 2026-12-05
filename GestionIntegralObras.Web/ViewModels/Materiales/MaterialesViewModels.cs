using System.ComponentModel.DataAnnotations;
using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Models.UnidadesMedida;

namespace GestionIntegralObras.Web.ViewModels.Materiales
{
    public class MaterialListadoViewModel
    {
        public string? Busqueda { get; set; }
        public int? CategoriaId { get; set; }
        public string? Disponibilidad { get; set; } // Todos, StockBajo, SinStock, ConStock
        public List<Material> Materiales { get; set; } = new();
        public List<CategoriaMaterial> Categorias { get; set; } = new();
    }

    public class MaterialFormViewModel
    {
        public int Id { get; set; }
        [Required] public string Codigo { get; set; } = string.Empty;
        [Required] public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        [Required] public int CategoriaId { get; set; }
        [Required] public int UnidadMedidaId { get; set; }
        [Range(0, 999999, ErrorMessage = "El stock inicial no puede ser negativo.")] public decimal StockActual { get; set; }
        [Range(0, 999999)] public decimal StockMinimo { get; set; }
        public string Estado { get; set; } = "Activo";
        public string? Observaciones { get; set; }

        public List<CategoriaMaterial> Categorias { get; set; } = new();
        public List<UnidadMedida> Unidades { get; set; } = new();
    }

    public class MovimientoMaterialFormViewModel
    {
        [Required] public int MaterialId { get; set; }
        [Required] public string TipoMovimiento { get; set; } = "Ingreso";
        [Range(0.001, 999999)] public decimal Cantidad { get; set; }
        public int? TrabajadorId { get; set; }
        public int? ObraId { get; set; }
        public string? Proveedor { get; set; }
        public string? NumeroRemito { get; set; }
        public string? MotivoAjuste { get; set; }
        public string? Observaciones { get; set; }

        public List<Material> Materiales { get; set; } = new();
        public List<Trabajador> Trabajadores { get; set; } = new();
        public List<Obra> Obras { get; set; } = new();
    }

    public class MovimientosListadoViewModel
    {
        public DateTime? FechaDesde { get; set; }
        public DateTime? FechaHasta { get; set; }
        public int? MaterialId { get; set; }
        public int? ObraId { get; set; }
        public string? TipoMovimiento { get; set; }
        public List<MovimientoMaterial> Movimientos { get; set; } = new();
        public List<Material> Materiales { get; set; } = new();
        public List<Obra> Obras { get; set; } = new();
    }
}
