namespace GestionIntegralObras.Web.Models.UnidadesMedida
{
    public class UnidadMedida
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Abreviatura { get; set; } = string.Empty;
        public bool PermiteDecimales { get; set; } = true;
        public bool Activa { get; set; } = true;
    }
}
