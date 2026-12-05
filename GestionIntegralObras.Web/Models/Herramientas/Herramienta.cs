namespace GestionIntegralObras.Web.Models.Herramientas
{
    public class Herramienta
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public int CategoriaId { get; set; }
        public string CategoriaNombre { get; set; } = string.Empty;
        public int CantidadTotal { get; set; }
        public int CantidadDisponible { get; set; }
        /// <summary>Unidades entregadas que todavía no volvieron.</summary>
        public int CantidadPrestada { get; set; }
        /// <summary>Lo que no está disponible ni prestado: unidades rotas, que se pueden reparar o descartar.</summary>
        public int CantidadDanada => Math.Max(0, CantidadTotal - CantidadDisponible - CantidadPrestada);
        public string Estado { get; set; } = "Operativa";
        public string? Observaciones { get; set; }
        public DateTime FechaCreacion { get; set; }
    }
}
