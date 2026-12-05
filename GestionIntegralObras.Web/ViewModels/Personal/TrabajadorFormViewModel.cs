using System.ComponentModel.DataAnnotations;

namespace GestionIntegralObras.Web.ViewModels.Personal
{
    public class TrabajadorFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(80)]
        public string Nombre { get; set; } = string.Empty;

        [Required(ErrorMessage = "El apellido es obligatorio.")]
        [StringLength(80)]
        public string Apellido { get; set; } = string.Empty;

        [Required(ErrorMessage = "El DNI es obligatorio.")]
        [StringLength(20)]
        public string DNI { get; set; } = string.Empty;

        [StringLength(13)]
        [RegularExpression(@"^\d{2}-\d{7,8}-\d$", ErrorMessage = "El CUIL debe tener el formato 20-12345678-9.")]
        public string? CUIL { get; set; }

        [DataType(DataType.Date)]
        public DateTime? FechaNacimiento { get; set; }

        [Required(ErrorMessage = "El legajo es obligatorio.")]
        [StringLength(30)]
        public string Legajo { get; set; } = string.Empty;

        [Required(ErrorMessage = "El sector es obligatorio.")]
        [StringLength(80)]
        public string Sector { get; set; } = "Obra";

        [Required(ErrorMessage = "El puesto es obligatorio.")]
        [StringLength(80)]
        public string Puesto { get; set; } = "Obrero";

        [DataType(DataType.Date)]
        public DateTime? FechaIngreso { get; set; }

        public string Estado { get; set; } = "Activo";

        [StringLength(500)]
        public string? Observaciones { get; set; }
    }
}
