using System.ComponentModel.DataAnnotations;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.ViewModels.Asistencia
{
    public class AsistenciaListadoViewModel
    {
        public DateTime FechaDesde { get; set; } = Reloj.Hoy;
        public DateTime FechaHasta { get; set; } = Reloj.Hoy;
        public int? TrabajadorId { get; set; }
        public string? Sector { get; set; }
        public List<Models.Asistencia.Asistencia> Registros { get; set; } = new();
        public List<Trabajador> TrabajadoresActivos { get; set; } = new();
        public List<string> Sectores { get; set; } = new();

        public bool UnSoloDia => FechaDesde.Date == FechaHasta.Date;
        /// <summary>Trabajadores activos sin registro (solo se calcula al ver un único día).</summary>
        public List<Trabajador> SinCargar { get; set; } = new();
    }

    public class AsistenciaEditarViewModel
    {
        public int Id { get; set; }
        public string? TrabajadorNombre { get; set; }
        public DateTime Fecha { get; set; }

        [Required(ErrorMessage = "Elegí el estado.")]
        public string Estado { get; set; } = "Presente";

        public TimeSpan? HoraEntrada { get; set; }
        public TimeSpan? HoraSalida { get; set; }

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }

        [Required(ErrorMessage = "Escribí el motivo de la corrección.")]
        [StringLength(300, ErrorMessage = "El motivo puede tener hasta 300 caracteres.")]
        public string? Motivo { get; set; }

        /// <summary>Rango que se estaba mirando, para volver al mismo lugar.</summary>
        public DateTime FechaDesde { get; set; }
        public DateTime FechaHasta { get; set; }
    }

    public class RegistrarAsistenciaViewModel
    {
        public int TrabajadorId { get; set; }
        public DateTime Fecha { get; set; } = Reloj.Hoy;
        public TimeSpan? Hora { get; set; }
        public string? Observaciones { get; set; }
    }
}
