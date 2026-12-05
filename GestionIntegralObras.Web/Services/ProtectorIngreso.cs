namespace GestionIntegralObras.Web.Services
{
    /// <summary>
    /// Frena los intentos repetidos de adivinar contraseñas.
    /// Los contadores viven en memoria: se reinician si se reinicia la aplicación.
    /// </summary>
    public class ProtectorIngreso
    {
        private const int MaximoPorUsuario = 5;
        private const int MaximoPorEquipo = 30;
        private static readonly TimeSpan Ventana = TimeSpan.FromMinutes(15);

        private sealed class Contador
        {
            public int Intentos;
            public DateTime Desde;
            public DateTime BloqueadoHasta;
        }

        private readonly Dictionary<string, Contador> _contadores = new();
        private readonly object _candado = new();

        /// <summary>Cuenta un intento de ingreso. Devuelve false si hay que esperar.</summary>
        public bool RegistrarIntento(string usuario, string equipo, out TimeSpan espera)
        {
            lock (_candado)
            {
                var ahora = DateTime.UtcNow;
                Limpiar(ahora);

                var porEquipo = Obtener(ClaveEquipo(equipo), ahora);
                if (porEquipo.BloqueadoHasta > ahora)
                {
                    espera = porEquipo.BloqueadoHasta - ahora;
                    return false;
                }

                var porUsuario = Obtener(ClaveUsuario(usuario, equipo), ahora);
                if (porUsuario.BloqueadoHasta > ahora)
                {
                    espera = porUsuario.BloqueadoHasta - ahora;
                    return false;
                }

                porEquipo.Intentos++;
                porUsuario.Intentos++;
                if (porEquipo.Intentos > MaximoPorEquipo || porUsuario.Intentos > MaximoPorUsuario)
                {
                    if (porEquipo.Intentos > MaximoPorEquipo) porEquipo.BloqueadoHasta = ahora + Ventana;
                    if (porUsuario.Intentos > MaximoPorUsuario) porUsuario.BloqueadoHasta = ahora + Ventana;
                    espera = Ventana;
                    return false;
                }

                espera = TimeSpan.Zero;
                return true;
            }
        }

        /// <summary>El ingreso salió bien: se borran los fallos anteriores de ese usuario.</summary>
        public void IngresoCorrecto(string usuario, string equipo)
        {
            lock (_candado)
            {
                _contadores.Remove(ClaveUsuario(usuario, equipo));
                Descontar(ClaveEquipo(equipo));
            }
        }

        /// <summary>No se llegó a comprobar la contraseña (por ejemplo, sin base de datos).</summary>
        public void Descartar(string usuario, string equipo)
        {
            lock (_candado)
            {
                Descontar(ClaveUsuario(usuario, equipo));
                Descontar(ClaveEquipo(equipo));
            }
        }

        private void Descontar(string clave)
        {
            if (_contadores.TryGetValue(clave, out var contador) && contador.Intentos > 0) contador.Intentos--;
        }

        private Contador Obtener(string clave, DateTime ahora)
        {
            if (!_contadores.TryGetValue(clave, out var contador))
            {
                contador = new Contador { Desde = ahora };
                _contadores[clave] = contador;
            }
            else if (contador.BloqueadoHasta <= ahora && ahora - contador.Desde > Ventana)
            {
                contador.Intentos = 0;
                contador.Desde = ahora;
            }
            return contador;
        }

        private void Limpiar(DateTime ahora)
        {
            if (_contadores.Count < 1000) return;
            var vencidos = _contadores
                .Where(p => p.Value.BloqueadoHasta <= ahora && ahora - p.Value.Desde > Ventana)
                .Select(p => p.Key)
                .ToList();
            foreach (var clave in vencidos) _contadores.Remove(clave);
        }

        private static string ClaveUsuario(string usuario, string equipo) => $"u|{usuario.ToUpperInvariant()}|{equipo}";
        private static string ClaveEquipo(string equipo) => $"e|{equipo}";
    }
}
