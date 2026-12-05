using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Repositories.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Helpers
{
    /// <summary>Reglas de la contraseña inicial y datos que viajan en la sesión.</summary>
    public static class SeguridadIngreso
    {
        /// <summary>Contraseña con la que los scripts SQL crean los usuarios. Es pública: hay que cambiarla.</summary>
        public const string ClaveInicial = "Admin123!";
        public const string HashProvisorio = "$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6";

        public const string ClaimUsuario = "Usuario";
        public const string ClaimSello = "Sello";
        public const string ClaimCambiarClave = "CambiarClave";

        public static ClaimsPrincipal CrearPrincipal(Usuario usuario, bool debeCambiarClave)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new(ClaimTypes.Name, usuario.NombreCompleto),
                new(ClaimTypes.Role, usuario.RolNombre),
                new(ClaimUsuario, usuario.NombreUsuario),
                new(ClaimSello, Sello(usuario))
            };
            if (debeCambiarClave) claims.Add(new Claim(ClaimCambiarClave, "1"));

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return new ClaimsPrincipal(identity);
        }

        /// <summary>Cambia cuando cambia la contraseña o el rol: así las sesiones viejas dejan de valer.</summary>
        public static string Sello(Usuario usuario)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(usuario.PasswordHash + "|" + usuario.RolNombre));
            return Convert.ToHexString(bytes, 0, 12);
        }

        public static bool UsaClaveInicial(Usuario usuario)
        {
            if (usuario.PasswordHash == HashProvisorio) return true;
            try
            {
                return BCrypt.Net.BCrypt.Verify(ClaveInicial, usuario.PasswordHash);
            }
            catch
            {
                return false;
            }
        }
    }

    public static class ValidadorSesion
    {
        /// <summary>En cada pedido comprueba que el usuario siga activo y que no le hayan cambiado la contraseña.</summary>
        public static async Task ValidarAsync(CookieValidatePrincipalContext context)
        {
            var nombre = context.Principal?.FindFirst(SeguridadIngreso.ClaimUsuario)?.Value;
            var sello = context.Principal?.FindFirst(SeguridadIngreso.ClaimSello)?.Value;
            if (nombre != null && sello != null)
            {
                try
                {
                    var repo = context.HttpContext.RequestServices.GetRequiredService<IUsuariosRepository>();
                    var usuario = await repo.ObtenerPorNombreUsuarioAsync(nombre);
                    if (usuario != null && usuario.Activo && sello == SeguridadIngreso.Sello(usuario)) return;
                }
                catch (SqlException)
                {
                    // Sin base de datos no se puede comprobar; la propia página mostrará el error
                    return;
                }
            }

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
