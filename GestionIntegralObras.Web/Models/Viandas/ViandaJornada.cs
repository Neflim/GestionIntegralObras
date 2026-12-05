namespace GestionIntegralObras.Web.Models.Viandas
{
    public class ViandaJornada
    {
        public int Id { get; set; }
        public DateTime Fecha { get; set; }
        public string Turno { get; set; } = "Almuerzo";
        public int ViandasRecibidas { get; set; }
        public int ViandasEntregadas { get; set; }
        public int ViandasSobrantes { get; set; }
        public int ViandasFaltantes { get; set; }
        public bool Cerrada { get; set; }
        public DateTime? FechaCierre { get; set; }
        public int? UsuarioCierreId { get; set; }
        public string? Observaciones { get; set; }
    }
}
