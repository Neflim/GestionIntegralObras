using GestionIntegralObras.Web.Models.Personal;

namespace GestionIntegralObras.Web.ViewModels.Asistencia
{
    public class AsistenciaListadoViewModel
    {
        public DateTime FechaDesde { get; set; } = DateTime.Today;
        public DateTime FechaHasta { get; set; } = DateTime.Today;
        public int? TrabajadorId { get; set; }
        public string? Sector { get; set; }
        public List<Models.Asistencia.Asistencia> Registros { get; set; } = new();
        public List<Trabajador> TrabajadoresActivos { get; set; } = new();
        public List<string> Sectores { get; set; } = new();

        public bool UnSoloDia => FechaDesde.Date == FechaHasta.Date;
        /// <summary>Trabajadores activos sin registro (solo se calcula al ver un único día).</summary>
        public List<Trabajador> SinCargar { get; set; } = new();
    }

    public class RegistrarAsistenciaViewModel
    {
        public int TrabajadorId { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Today;
        public TimeSpan? Hora { get; set; }
        public string? Observaciones { get; set; }
    }
}
