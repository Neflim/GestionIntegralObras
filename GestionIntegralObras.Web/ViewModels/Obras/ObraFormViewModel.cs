using System.ComponentModel.DataAnnotations;

namespace GestionIntegralObras.Web.ViewModels.Obras
{
    public class ObraFormViewModel
    {
        public int Id { get; set; }
        /// <summary>Lo asigna el sistema: en el formulario solo se muestra.</summary>
        public string? CodigoObra { get; set; }

        [Required(ErrorMessage = "Ingresá el nombre de la obra.")]
        [StringLength(150, ErrorMessage = "El nombre puede tener hasta 150 caracteres.")]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "La descripción puede tener hasta 500 caracteres.")]
        public string? Descripcion { get; set; }

        [Required(ErrorMessage = "Ingresá la dirección.")]
        [StringLength(250, ErrorMessage = "La dirección puede tener hasta 250 caracteres.")]
        public string Direccion { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresá el responsable.")]
        [StringLength(120, ErrorMessage = "El responsable puede tener hasta 120 caracteres.")]
        public string Responsable { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresá la fecha de inicio.")]
        [DataType(DataType.Date)]
        public DateTime? FechaInicio { get; set; }

        public string Estado { get; set; } = "Activa";

        [DataType(DataType.Date)]
        public DateTime? FechaFinalizacion { get; set; }
    }
}
