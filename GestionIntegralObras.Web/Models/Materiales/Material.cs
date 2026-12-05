namespace GestionIntegralObras.Web.Models.Materiales
{
    public class Material
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public int CategoriaId { get; set; }
        public string CategoriaNombre { get; set; } = string.Empty;
        public int UnidadMedidaId { get; set; }
        public string UnidadMedidaNombre { get; set; } = string.Empty;
        public string UnidadMedidaAbreviatura { get; set; } = string.Empty;
        public bool PermiteDecimales { get; set; }
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }
        public bool StockBajo => StockActual <= StockMinimo;
        public string Estado { get; set; } = "Activo";
        public string? Observaciones { get; set; }
        public DateTime FechaCreacion { get; set; }
    }
}
