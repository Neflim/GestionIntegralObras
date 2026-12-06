using System.ComponentModel.DataAnnotations;
using GestionIntegralObras.Web.Models.Usuarios;

namespace GestionIntegralObras.Web.ViewModels.Usuarios
{
    public class UsuarioEditarViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Ingresá el nombre completo.")]
        [StringLength(120, ErrorMessage = "El nombre puede tener hasta 120 caracteres.")]
        public string NombreCompleto { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresá el email.")]
        [EmailAddress(ErrorMessage = "El email no es válido.")]
        [StringLength(120, ErrorMessage = "El email puede tener hasta 120 caracteres.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Elegí un rol.")]
        public int? RolId { get; set; }

        /// <summary>Datos que se muestran pero no se editan.</summary>
        public string? NombreUsuario { get; set; }
        public bool EsPropio { get; set; }
        public List<Rol> Roles { get; set; } = new();
    }
}
