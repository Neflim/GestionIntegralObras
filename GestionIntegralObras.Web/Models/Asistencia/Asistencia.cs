namespace GestionIntegralObras.Web.Models.Asistencia
{
    public class Asistencia
    {
        public int Id { get; set; }
        public int TrabajadorId { get; set; }
        public string TrabajadorNombre { get; set; } = string.Empty;
        public string TrabajadorLegajo { get; set; } = string.Empty;
        public string TrabajadorSector { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public TimeSpan? HoraEntrada { get; set; }
        public TimeSpan? HoraSalida { get; set; }
        public string Estado { get; set; } = "Presente";
        public int UsuarioResponsableId { get; set; }
        public string UsuarioResponsableNombre { get; set; } = string.Empty;
        public string? Observaciones { get; set; }
        public DateTime FechaRegistro { get; set; }
        public DateTime? FechaModificacion { get; set; }
        public int? UsuarioModificacionId { get; set; }
    }
}
