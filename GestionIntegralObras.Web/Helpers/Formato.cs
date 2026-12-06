using System.Globalization;

namespace GestionIntegralObras.Web.Helpers
{
    public static class Formato
    {
        /// <summary>Muestra hasta tres decimales, que es lo que guarda la base: 4,5 · 0,125 · 1.200.</summary>
        public static string Cantidad(this decimal valor) => valor.ToString("#,##0.###");

        /// <summary>Para los campos de edición: 50,000 se carga como 50.</summary>
        public static decimal SinCerosSobrantes(this decimal valor)
            => decimal.Parse(valor.ToString("0.###", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }
}
