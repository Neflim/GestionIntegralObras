using System.ComponentModel.DataAnnotations;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Models.Personal;

namespace GestionIntegralObras.Web.ViewModels.Herramientas
{
    public class HerramientaFormViewModel
    {
        public int Id { get; set; }
        /// <summary>Lo asigna el sistema: en el formulario solo se muestra.</summary>
        public string? Codigo { get; set; }

        [Required(ErrorMessage = "Ingresá el nombre de la herramienta.")]
        [StringLength(120, ErrorMessage = "El nombre puede tener hasta 120 caracteres.")]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(400, ErrorMessage = "La descripción puede tener hasta 400 caracteres.")]
        public string? Descripcion { get; set; }

        [Required(ErrorMessage = "Elegí una categoría.")]
        public int? CategoriaId { get; set; }

        [Range(0, 10000, ErrorMessage = "La cantidad total tiene que estar entre 0 y 10000.")]
        public int CantidadTotal { get; set; } = 1;

        public string Estado { get; set; } = "Operativa";

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }

        /// <summary>Situación actual, solo para mostrar al editar.</summary>
        public Herramienta? Actual { get; set; }
        public List<CategoriaHerramienta> Categorias { get; set; } = new();
    }

    public class EntregaHerramientaFormViewModel
    {
        [Required(ErrorMessage = "Elegí una herramienta.")]
        public int? HerramientaId { get; set; }

        [Required(ErrorMessage = "Elegí quién la recibe.")]
        public int? TrabajadorId { get; set; }

        public int? ObraId { get; set; }

        [Range(1, 1000, ErrorMessage = "La cantidad tiene que ser 1 o más.")]
        public int Cantidad { get; set; } = 1;

        [Required(ErrorMessage = "Indicá en qué estado se entrega.")]
        [StringLength(40, ErrorMessage = "El estado inicial puede tener hasta 40 caracteres.")]
        public string EstadoInicial { get; set; } = "Buen estado";

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }

        public List<Herramienta> HerramientasDisponibles { get; set; } = new();
        public List<Trabajador> Trabajadores { get; set; } = new();
        public List<Obra> ObrasActivas { get; set; } = new();
    }

    public class DevolucionHerramientaFormViewModel
    {
        [Required] public int EntregaHerramientaId { get; set; }
        [Range(1, 1000)] public int CantidadDevuelta { get; set; } = 1;
        [Required] public string EstadoDevolucion { get; set; } = "BuenEstado";
        public string? Observaciones { get; set; }
        public EntregaHerramienta? Entrega { get; set; }
    }
}
