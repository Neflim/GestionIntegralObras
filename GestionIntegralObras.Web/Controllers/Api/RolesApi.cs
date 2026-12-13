using System.Security.Claims;
using GestionIntegralObras.Web.ViewModels.Api;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// Quién puede ver y quién puede cargar cada parte desde el celular.
    /// Son los mismos roles que usan las pantallas de la web (ViandasController, AsistenciaController y PanolController).
    /// </summary>
    public static class RolesApi
    {
        public const string VerViandas = "Administrador,Responsable de viandas,Supervisor";
        public const string EditarViandas = "Administrador,Responsable de viandas";

        public const string VerAsistencia = "Administrador,Encargado de personal,Supervisor";
        public const string EditarAsistencia = "Administrador,Encargado de personal";

        public const string VerPanol = "Administrador,Encargado de pañol,Supervisor";
        public const string EditarPanol = "Administrador,Encargado de pañol";

        public static bool Tiene(ClaimsPrincipal usuario, string roles)
            => roles.Split(',').Any(usuario.IsInRole);

        public static bool Tiene(string rol, string roles)
            => roles.Split(',').Contains(rol);

        public static PermisosDto Permisos(string rol) => new(
            Tiene(rol, VerViandas), Tiene(rol, EditarViandas),
            Tiene(rol, VerAsistencia), Tiene(rol, EditarAsistencia),
            Tiene(rol, VerPanol), Tiene(rol, EditarPanol));
    }
}
