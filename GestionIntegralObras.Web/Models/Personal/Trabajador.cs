using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Models.Personal
{
    public class Trabajador
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Apellido { get; set; } = string.Empty;
        public string DNI { get; set; } = string.Empty;
        public string? CUIL { get; set; }
        public DateTime? FechaNacimiento { get; set; }
        public string Legajo { get; set; } = string.Empty;
        public string Sector { get; set; } = string.Empty;
        public string Puesto { get; set; } = string.Empty;
        public DateTime? FechaIngreso { get; set; }
        public DateTime? FechaBaja { get; set; }
        public string? MotivoBaja { get; set; }
        public string Estado { get; set; } = "Activo";
        public string? Observaciones { get; set; }
        public DateTime FechaCreacion { get; set; }

        public string NombreCompleto => $"{Apellido}, {Nombre}";

        public int? Edad
        {
            get
            {
                if (!FechaNacimiento.HasValue) return null;
                var hoy = Reloj.Hoy;
                var edad = hoy.Year - FechaNacimiento.Value.Year;
                if (FechaNacimiento.Value.Date > hoy.AddYears(-edad)) edad--;
                return edad;
            }
        }

        public bool RequiereRevision =>
            (Observaciones?.StartsWith("REVISAR", StringComparison.OrdinalIgnoreCase) ?? false)
            || (!string.IsNullOrWhiteSpace(CUIL) && !CuilValido(CUIL));

        /// <summary>Valida formato y dígito verificador de un CUIL (XX-XXXXXXXX-X).</summary>
        public static bool CuilValido(string cuil)
        {
            var d = cuil.Where(char.IsDigit).Select(c => c - '0').ToArray();
            if (d.Length != 11) return false;
            int[] pesos = { 5, 4, 3, 2, 7, 6, 5, 4, 3, 2 };
            int suma = 0;
            for (int i = 0; i < 10; i++) suma += d[i] * pesos[i];
            int verificador = 11 - (suma % 11);
            if (verificador == 11) verificador = 0;
            return verificador == d[10];
        }
    }
}
