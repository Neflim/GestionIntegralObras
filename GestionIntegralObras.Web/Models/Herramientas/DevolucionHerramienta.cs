namespace GestionIntegralObras.Web.Models.Herramientas
{
    public class DevolucionHerramienta
    {
        public int Id { get; set; }
        public int EntregaHerramientaId { get; set; }
        public DateTime FechaHoraDevolucion { get; set; }
        public int CantidadDevuelta { get; set; }
        public string EstadoDevolucion { get; set; } = "BuenEstado";
        public int UsuarioResponsableId { get; set; }
        public string UsuarioResponsableNombre { get; set; } = string.Empty;
        public string? Observaciones { get; set; }
    }
}
