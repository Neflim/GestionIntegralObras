using System.Globalization;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Helpers
{
    /// <summary>Códigos que asigna el sistema: MAT-001, HER-001 y OBR-2026-01. No se escriben a mano.</summary>
    public static class Codigos
    {
        public const string PrefijoMaterial = "MAT-";
        public const string PrefijoHerramienta = "HER-";

        /// <summary>Las obras se numeran por año de inicio.</summary>
        public static string PrefijoObra(DateTime fechaInicio) => $"OBR-{fechaInicio.Year}-";

        /// <summary>El número más alto usado, más uno. Los códigos con otro formato no se tienen en cuenta.</summary>
        public static string Siguiente(string prefijo, IEnumerable<string> existentes, int digitos)
        {
            long ultimo = 0;
            foreach (var codigo in existentes)
            {
                var texto = codigo.Trim();
                if (texto.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)
                    && texto.Length - prefijo.Length <= 9
                    && long.TryParse(texto.AsSpan(prefijo.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var numero)
                    && numero > ultimo)
                {
                    ultimo = numero;
                }
            }
            return prefijo + (ultimo + 1).ToString(CultureInfo.InvariantCulture).PadLeft(digitos, '0');
        }

        /// <summary>
        /// Lee los códigos de una tabla y devuelve el que sigue. Al guardar se pasa la transacción para
        /// bloquearlos, así dos altas al mismo tiempo no reciben el mismo número.
        /// La tabla y la columna son textos fijos del programa, nunca algo escrito por el usuario.
        /// </summary>
        public static async Task<string> LeerSiguienteAsync(SqlConnection conn, SqlTransaction? tx, string tabla, string columna, string prefijo, int digitos)
        {
            var bloqueo = tx == null ? "" : " WITH (UPDLOCK, HOLDLOCK)";
            using var cmd = new SqlCommand($"SELECT {columna} FROM {tabla}{bloqueo} WHERE {columna} LIKE @Prefijo", conn, tx);
            cmd.Parameters.AddWithValue("@Prefijo", prefijo + "%");

            var existentes = new List<string>();
            using (var r = await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync()) existentes.Add(r.GetString(0));
            }
            return Siguiente(prefijo, existentes, digitos);
        }
    }
}
