using System.ComponentModel.DataAnnotations;

namespace GestionIntegralObras.Web.ViewModels.Usuarios
{
    public class CambiarPasswordViewModel
    {
        [Required(ErrorMessage = "Ingrese su contraseña actual.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña actual")]
        public string PasswordActual { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingrese la contraseña nueva.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña nueva debe tener al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña nueva")]
        public string PasswordNueva { get; set; } = string.Empty;

        [Required(ErrorMessage = "Repita la contraseña nueva.")]
        [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden.")]
        [DataType(DataType.Password)]
        [Display(Name = "Repetir contraseña nueva")]
        public string Confirmacion { get; set; } = string.Empty;
    }
}
