using GestionIntegralObras.Web.Models.Personal;

namespace GestionIntegralObras.Web.ViewModels.Personal
{
    public class PersonalListadoViewModel
    {
        public string? Busqueda { get; set; }
        public string? Sector { get; set; }
        public string? Puesto { get; set; }
        public string? Estado { get; set; } = "Activo";
        public List<Trabajador> Trabajadores { get; set; } = new();
        public List<string> Sectores { get; set; } = new();
        public List<string> Puestos { get; set; } = new();
    }
}
