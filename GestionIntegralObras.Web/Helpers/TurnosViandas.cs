namespace GestionIntegralObras.Web.Helpers
{
    /// <summary>
    /// Turnos de viandas que se usan en esta obra. Se eligen en appsettings.json ("Viandas:Turnos").
    /// Por defecto solo Almuerzo: con un único turno, la web y la app no muestran el selector.
    /// Los días ya cargados con otro turno no se borran: siguen contando en los reportes.
    /// </summary>
    public static class TurnosViandas
    {
        /// <summary>Todos los turnos posibles, en el orden en que se muestran.</summary>
        public static readonly string[] Todos = { "Desayuno", "Almuerzo", "Merienda", "Cena" };

        /// <summary>Los turnos activos (al menos uno).</summary>
        public static string[] Activos { get; private set; } = { "Almuerzo" };

        public static void Configurar(IConfiguration configuracion)
        {
            var elegidos = configuracion.GetSection("Viandas:Turnos").Get<string[]>() ?? Array.Empty<string>();
            // Solo nombres conocidos, en el orden de siempre; si no queda ninguno, Almuerzo
            var validos = Todos.Where(t => elegidos.Contains(t, StringComparer.OrdinalIgnoreCase)).ToArray();
            Activos = validos.Length > 0 ? validos : new[] { "Almuerzo" };
        }
    }
}
