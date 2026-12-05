namespace GestionIntegralObras.Web.Models.Obras
{
    public class Obra
    {
        public int Id { get; set; }
        public string CodigoObra { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public string Direccion { get; set; } = string.Empty;
        public DateTime FechaInicio { get; set; }
        public DateTime? FechaFinalizacion { get; set; }
        public string Responsable { get; set; } = string.Empty;
        public string Estado { get; set; } = "Activa";
        public DateTime FechaCreacion { get; set; }
    }
}
