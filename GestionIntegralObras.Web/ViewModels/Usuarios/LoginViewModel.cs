using System.ComponentModel.DataAnnotations;

namespace GestionIntegralObras.Web.ViewModels.Usuarios
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Ingrese su nombre de usuario.")]
        [StringLength(60, ErrorMessage = "El usuario es demasiado largo.")]
        public string NombreUsuario { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingrese su contraseña.")]
        [StringLength(100, ErrorMessage = "La contraseña es demasiado larga.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool Recordarme { get; set; }
    }
}
