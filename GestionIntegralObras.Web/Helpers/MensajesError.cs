using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Helpers
{
    /// <summary>Convierte excepciones técnicas en mensajes entendibles para el usuario.</summary>
    public static class MensajesError
    {
        public static string Obtener(Exception ex)
        {
            if (ex is SqlException sql)
            {
                return sql.Number switch
                {
                    2601 or 2627 => "Ya existe un registro con ese mismo dato (código, legajo, DNI, nombre de usuario o email).",
                    207 or 208 => "La base de datos no coincide con la aplicación. Revise que se haya ejecutado Database/BaseDeDatosDemo.sql.",
                    547 => "Algún valor no es válido o el registro está relacionado con otros datos.",
                    _ => "Error de base de datos: " + sql.Message
                };
            }
            return ex.Message;
        }
    }
}
