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
        public string? Disponibilidad { get; set; } // Todos, StockBajo, SinStock, ConStock, Inactivos
        public List<Material> Materiales { get; set; } = new();
        public List<CategoriaMaterial> Categorias { get; set; } = new();
    }

    public class MaterialFormViewModel
    {
        public int Id { get; set; }
        /// <summary>Lo asigna el sistema: en el formulario solo se muestra.</summary>
        public string? Codigo { get; set; }

        [Required(ErrorMessage = "Ingresá el nombre del material.")]
        [StringLength(140, ErrorMessage = "El nombre puede tener hasta 140 caracteres.")]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(400, ErrorMessage = "La descripción puede tener hasta 400 caracteres.")]
        public string? Descripcion { get; set; }

        [Required(ErrorMessage = "Elegí una categoría.")]
        public int? CategoriaId { get; set; }

        [Required(ErrorMessage = "Elegí una unidad de medida.")]
        public int? UnidadMedidaId { get; set; }

        [Range(0, 999999, ErrorMessage = "El stock inicial tiene que estar entre 0 y 999999.")]
        public decimal StockActual { get; set; }

        [Range(0, 999999, ErrorMessage = "El stock mínimo tiene que estar entre 0 y 999999.")]
        public decimal StockMinimo { get; set; }

        public string Estado { get; set; } = "Activo";

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }

        /// <summary>Con movimientos registrados ya no se puede cambiar la unidad.</summary>
        public bool UnidadBloqueada { get; set; }

        public List<CategoriaMaterial> Categorias { get; set; } = new();
        public List<UnidadMedida> Unidades { get; set; } = new();
    }

    public class MovimientoMaterialFormViewModel
    {
        [Required(ErrorMessage = "Elegí un material.")]
        public int? MaterialId { get; set; }

        [Required(ErrorMessage = "Elegí el tipo de movimiento.")]
        public string TipoMovimiento { get; set; } = "Ingreso";

        [Required(ErrorMessage = "Ingresá la cantidad.")]
        [Range(0.001, 999999, ErrorMessage = "La cantidad tiene que ser mayor que cero.")]
        public decimal? Cantidad { get; set; }

        public int? TrabajadorId { get; set; }
        public int? ObraId { get; set; }

        [StringLength(150, ErrorMessage = "El proveedor puede tener hasta 150 caracteres.")]
        public string? Proveedor { get; set; }

        [StringLength(60, ErrorMessage = "El número de remito puede tener hasta 60 caracteres.")]
        public string? NumeroRemito { get; set; }

        [StringLength(300, ErrorMessage = "El motivo puede tener hasta 300 caracteres.")]
        public string? MotivoAjuste { get; set; }

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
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
        /// <summary>No se eligieron fechas y se muestran solo los últimos días.</summary>
        public bool SoloRecientes { get; set; }
        public List<MovimientoMaterial> Movimientos { get; set; } = new();
        public List<Material> Materiales { get; set; } = new();
        public List<Obra> Obras { get; set; } = new();
    }
}
