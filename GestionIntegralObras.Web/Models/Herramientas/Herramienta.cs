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
        /// <summary>Unidades devueltas rotas: siguen en el total pero no se pueden prestar.</summary>
        public int CantidadDanada { get; set; }
        public int CantidadPrestada => Math.Max(0, CantidadTotal - CantidadDisponible - CantidadDanada);
        public string Estado { get; set; } = "Operativa";
        public string? Observaciones { get; set; }
        public DateTime FechaCreacion { get; set; }
    }
}
