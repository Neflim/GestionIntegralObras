using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Data
{
    public class Conexion
    {
        private readonly ConfiguracionBaseDatos _config;

        public Conexion(ConfiguracionBaseDatos config)
        {
            _config = config;
        }

        public SqlConnection CrearConexion()
        {
            return new SqlConnection(_config.CadenaConexion);
        }

        public async Task<SqlConnection> AbrirConexionAsync()
        {
            var connection = new SqlConnection(_config.CadenaConexion);
            await connection.OpenAsync();
            return connection;
        }
    }
}
