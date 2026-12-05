namespace GestionIntegralObras.Web.Models.Viandas
{
    public class EntregaVianda
    {
        public int Id { get; set; }
        public int JornadaId { get; set; }
        public int TrabajadorId { get; set; }
        public string TrabajadorNombre { get; set; } = string.Empty;
        public string TrabajadorLegajo { get; set; } = string.Empty;
        public string TrabajadorSector { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string Turno { get; set; } = "Almuerzo";
        public string Estado { get; set; } = "Pendiente";
        public TimeSpan? HoraEntrega { get; set; }
        public int UsuarioResponsableId { get; set; }
        public string UsuarioResponsableNombre { get; set; } = string.Empty;
        public string? Observaciones { get; set; }
        public DateTime? FechaModificacion { get; set; }
    }
}
