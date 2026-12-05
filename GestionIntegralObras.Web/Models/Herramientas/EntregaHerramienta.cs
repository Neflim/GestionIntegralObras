namespace GestionIntegralObras.Web.Models.Herramientas
{
    public class EntregaHerramienta
    {
        public int Id { get; set; }
        public int HerramientaId { get; set; }
        public string HerramientaCodigo { get; set; } = string.Empty;
        public string HerramientaNombre { get; set; } = string.Empty;
        public int TrabajadorId { get; set; }
        public string TrabajadorNombre { get; set; } = string.Empty;
        public int? ObraId { get; set; }
        public string? ObraNombre { get; set; }
        public int Cantidad { get; set; }
        public int CantidadDevuelta { get; set; }
        public int CantidadPendiente => Cantidad - CantidadDevuelta;
        public DateTime FechaHoraEntrega { get; set; }
        public int UsuarioResponsableId { get; set; }
        public string UsuarioResponsableNombre { get; set; } = string.Empty;
        public string EstadoInicial { get; set; } = "Buen estado";
        public string EstadoEntrega { get; set; } = "Pendiente";
        public string? Observaciones { get; set; }
    }
}
