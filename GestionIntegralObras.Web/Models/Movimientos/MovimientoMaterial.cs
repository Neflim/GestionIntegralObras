namespace GestionIntegralObras.Web.Models.Movimientos
{
    public class MovimientoMaterial
    {
        public int Id { get; set; }
        public int MaterialId { get; set; }
        public string MaterialCodigo { get; set; } = string.Empty;
        public string MaterialNombre { get; set; } = string.Empty;
        public string TipoMovimiento { get; set; } = string.Empty;
        public decimal Cantidad { get; set; }
        public int UnidadMedidaId { get; set; }
        public string UnidadAbreviatura { get; set; } = string.Empty;
        public decimal StockAnterior { get; set; }
        public decimal StockResultante { get; set; }
        public DateTime FechaHora { get; set; }
        public int UsuarioResponsableId { get; set; }
        public string UsuarioResponsableNombre { get; set; } = string.Empty;
        public int? TrabajadorId { get; set; }
        public string? TrabajadorNombre { get; set; }
        public int? ObraId { get; set; }
        public string? ObraNombre { get; set; }
        public string? Proveedor { get; set; }
        public string? NumeroRemito { get; set; }
        public string? MotivoAjuste { get; set; }
        public string? Observaciones { get; set; }
    }
}
