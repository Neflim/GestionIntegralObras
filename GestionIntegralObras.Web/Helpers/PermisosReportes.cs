using System.Security.Claims;
using GestionIntegralObras.Web.ViewModels.Reportes;

namespace GestionIntegralObras.Web.Helpers
{
    /// <summary>Cada rol ve los reportes de los módulos que puede abrir; Administrador y Supervisor ven todos.</summary>
    public static class PermisosReportes
    {
        private static readonly Dictionary<string, string> RolDeCadaReporte = new()
        {
            ["Asistencias"] = "Encargado de personal",
            ["Personal"] = "Encargado de personal",
            ["Viandas"] = "Responsable de viandas",
            ["ViandasDetalle"] = "Responsable de viandas",
            ["ViandasMensual"] = "Responsable de viandas",
            ["HerramientasPrestadas"] = "Encargado de pañol",
            ["StockBajo"] = "Responsable de materiales",
            ["MovimientosMateriales"] = "Responsable de materiales"
        };

        public static bool Permitido(ClaimsPrincipal usuario, string? tipo)
        {
            if (tipo == null || !RolDeCadaReporte.TryGetValue(tipo, out var rol)) return false;
            return usuario.IsInRole("Administrador") || usuario.IsInRole("Supervisor") || usuario.IsInRole(rol);
        }

        /// <summary>Reportes que se le ofrecen al usuario, en el orden de la lista general.</summary>
        public static List<KeyValuePair<string, string>> Permitidos(ClaimsPrincipal usuario)
            => ReporteFiltroViewModel.Tipos.Where(t => Permitido(usuario, t.Key)).ToList();
    }
}
