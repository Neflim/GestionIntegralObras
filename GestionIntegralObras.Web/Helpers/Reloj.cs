namespace GestionIntegralObras.Web.Helpers
{
    /// <summary>
    /// Fecha y hora de la obra, sin depender de la zona horaria del servidor.
    /// En la PC de desarrollo da lo mismo que DateTime.Now, pero un hosting en otro país
    /// (o Azure SQL, que siempre está en UTC) anotaría asistencias, viandas y entregas
    /// con varias horas de diferencia. Por eso toda la web toma la hora de acá, y las
    /// consultas SQL la reciben como parámetro en lugar de usar GETDATE() o SYSDATETIME().
    /// La zona se elige en appsettings.json ("Reloj:ZonaHoraria"); por defecto, Argentina.
    /// </summary>
    public static class Reloj
    {
        public const string ZonaPorDefecto = "America/Argentina/Buenos_Aires";

        // Argentina no tiene horario de verano: si el sistema no conoce la zona, UTC-3 fijo
        private static TimeZoneInfo _zona = Buscar(ZonaPorDefecto);

        /// <summary>Zona en uso (para mostrarla en el arranque y en las pruebas).</summary>
        public static TimeZoneInfo Zona => _zona;

        /// <summary>Fecha y hora actuales de la obra.</summary>
        public static DateTime Ahora => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _zona);

        /// <summary>Fecha de hoy en la obra (sin hora).</summary>
        public static DateTime Hoy => Ahora.Date;

        /// <summary>Hora actual de la obra, sin fracciones de segundo.</summary>
        public static TimeSpan HoraActual
        {
            get
            {
                var hora = Ahora.TimeOfDay;
                return new TimeSpan(hora.Hours, hora.Minutes, hora.Seconds);
            }
        }

        public static void Configurar(IConfiguration configuracion)
        {
            var id = configuracion["Reloj:ZonaHoraria"];
            _zona = Buscar(string.IsNullOrWhiteSpace(id) ? ZonaPorDefecto : id.Trim());
        }

        private static TimeZoneInfo Buscar(string id)
        {
            // .NET acepta el nombre IANA (Linux y Windows actuales) o el de Windows
            foreach (var candidato in new[] { id, id == ZonaPorDefecto ? "Argentina Standard Time" : null })
            {
                if (candidato == null) continue;
                try { return TimeZoneInfo.FindSystemTimeZoneById(candidato); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            if (id != ZonaPorDefecto)
                throw new InvalidOperationException($"La zona horaria \"{id}\" de Reloj:ZonaHoraria no existe en este servidor.");
            return TimeZoneInfo.CreateCustomTimeZone("Argentina", TimeSpan.FromHours(-3), "Argentina (UTC-3)", "Argentina (UTC-3)");
        }
    }
}
