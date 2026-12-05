namespace GestionIntegralObras.Web.Data
{
    public class ConfiguracionBaseDatos
    {
        public string CadenaConexion { get; }

        public ConfiguracionBaseDatos(IConfiguration configuration)
        {
            CadenaConexion = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'DefaultConnection' en appsettings.json.");
        }
    }
}
