using System.Security.Claims;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// Ingreso desde el celular: usuario y contraseña a cambio de un token.
    /// Usa las mismas reglas que el ingreso de la web (bloqueo por intentos, contraseña inicial obligada a cambiar).
    /// </summary>
    [Route("api/sesion")]
    public class SesionApiController : ApiBaseController
    {
        private readonly IUsuariosRepository _repo;
        private readonly IAsistenciaRepository _auditoria;
        private readonly ClavesService _claves;
        private readonly ProtectorIngreso _protector;
        private readonly BearerTokenOptions _opciones;
        private readonly ILogger<SesionApiController> _logger;

        public SesionApiController(IUsuariosRepository repo, IAsistenciaRepository auditoria, ClavesService claves,
            ProtectorIngreso protector, IOptionsMonitor<BearerTokenOptions> opciones, ILogger<SesionApiController> logger)
        {
            _repo = repo;
            _auditoria = auditoria;
            _claves = claves;
            _protector = protector;
            _opciones = opciones.Get(BearerTokenDefaults.AuthenticationScheme);
            _logger = logger;
        }

        /// <summary>POST api/sesion/ingresar — usuario y contraseña. Devuelve el token y los permisos.</summary>
        [HttpPost("ingresar")]
        [AllowAnonymous]
        public async Task<IActionResult> Ingresar(IngresarPedido pedido)
        {
            var nombre = pedido.Usuario.Trim();
            var equipo = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocido";
            if (!_protector.RegistrarIntento(nombre, equipo, out var espera))
            {
                var minutos = Math.Max(1, (int)Math.Ceiling(espera.TotalMinutes));
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new ErrorDto($"Demasiados intentos fallidos. Esperá {minutos} minuto(s) y volvé a probar.", "bloqueado"));
            }

            Usuario? usuario;
            bool claveCorrecta;
            try
            {
                usuario = await _repo.ObtenerPorNombreUsuarioAsync(nombre);
                claveCorrecta = usuario != null && usuario.Activo && await _claves.VerificarAsync(usuario, pedido.Clave);
            }
            catch (SqlException ex)
            {
                _protector.Descartar(nombre, equipo);
                _logger.LogError(ex, "No se pudo conectar con la base de datos al ingresar desde el celular");
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ErrorDto("No se pudo acceder a la base de datos. Probá de nuevo en un rato.", "sin_base"));
            }

            if (usuario == null || !claveCorrecta)
            {
                _logger.LogWarning("Ingreso fallido desde el celular del usuario {Usuario} desde {Equipo}", nombre, equipo);
                return Unauthorized(new ErrorDto("Usuario o contraseña incorrectos.", "clave_incorrecta"));
            }

            _protector.IngresoCorrecto(nombre, equipo);
            await _repo.ActualizarUltimoAccesoAsync(usuario.Id);

            var debeCambiarClave = pedido.Clave == SeguridadIngreso.ClaveInicial;
            return Ok(CrearSesion(usuario, debeCambiarClave));
        }

        /// <summary>POST api/sesion/renovar — da un token nuevo sin volver a pedir la contraseña.</summary>
        [HttpPost("renovar")]
        [AllowAnonymous]
        public Task<IActionResult> Renovar(RenovarPedido pedido) => EjecutarAsync(async () =>
        {
            var ticket = _opciones.RefreshTokenProtector.Unprotect(pedido.TokenRenovar);
            var ahora = (_opciones.TimeProvider ?? TimeProvider.System).GetUtcNow();
            if (ticket?.Properties.ExpiresUtc is not { } vence || vence < ahora)
                return Unauthorized(new ErrorDto("La sesión venció. Volvé a ingresar.", "sesion_vencida"));

            var nombre = ticket.Principal.FindFirst(SeguridadIngreso.ClaimUsuario)?.Value;
            var sello = ticket.Principal.FindFirst(SeguridadIngreso.ClaimSello)?.Value;
            var usuario = nombre == null ? null : await _repo.ObtenerPorNombreUsuarioAsync(nombre);
            if (usuario == null || !usuario.Activo || sello != SeguridadIngreso.Sello(usuario))
                return Unauthorized(new ErrorDto("La sesión ya no es válida (se cambió la contraseña o el usuario). Volvé a ingresar.", "sesion_vencida"));

            var debeCambiarClave = ticket.Principal.HasClaim(c => c.Type == SeguridadIngreso.ClaimCambiarClave);
            return Ok(CrearSesion(usuario, debeCambiarClave));
        });

        /// <summary>GET api/sesion/yo — quién está usando la app y qué puede hacer.</summary>
        [HttpGet("yo")]
        [PermitirSinCambiarClave]
        public IActionResult Yo()
        {
            var rol = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
            return Ok(new UsuarioDto(
                UsuarioId,
                User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty,
                User.FindFirst(SeguridadIngreso.ClaimUsuario)?.Value ?? string.Empty,
                rol,
                User.HasClaim(c => c.Type == SeguridadIngreso.ClaimCambiarClave),
                RolesApi.Permisos(rol)));
        }

        /// <summary>POST api/sesion/cambiar-clave — cambia la contraseña propia. Los demás tokens dejan de valer.</summary>
        [HttpPost("cambiar-clave")]
        [PermitirSinCambiarClave]
        public Task<IActionResult> CambiarClave(CambiarClavePedido pedido) => EjecutarAsync(async () =>
        {
            var usuario = await _repo.ObtenerPorNombreUsuarioAsync(User.FindFirst(SeguridadIngreso.ClaimUsuario)?.Value ?? string.Empty);
            if (usuario == null || !await _claves.VerificarAsync(usuario, pedido.ClaveActual))
                return BadRequest(new ErrorDto("La contraseña actual no es correcta.", "clave_incorrecta"));

            ClavesService.ValidarNueva(pedido.ClaveNueva);
            if (pedido.ClaveNueva == pedido.ClaveActual)
                throw new InvalidOperationException("La contraseña nueva tiene que ser distinta de la actual.");

            usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(pedido.ClaveNueva);
            await _repo.ActualizarPasswordHashAsync(usuario.Id, usuario.PasswordHash);
            await _auditoria.RegistrarAuditoriaAsync(usuario.Id, "Usuarios", "Contraseña", "Usuario", usuario.Id, "Cambio de contraseña propia (desde el celular)");

            // Token nuevo para este celular; los anteriores (y las sesiones de la web) dejan de valer por el sello
            return Ok(CrearSesion(usuario, false));
        });

        private SesionDto CrearSesion(Usuario usuario, bool debeCambiarClave)
        {
            var principal = SeguridadIngreso.CrearPrincipal(usuario, debeCambiarClave);
            var ahora = (_opciones.TimeProvider ?? TimeProvider.System).GetUtcNow();
            var esquema = BearerTokenDefaults.AuthenticationScheme;

            // Mismo formato que arma el propio manejador de tokens de ASP.NET Core
            var token = _opciones.BearerTokenProtector.Protect(new AuthenticationTicket(principal,
                new AuthenticationProperties { ExpiresUtc = ahora + _opciones.BearerTokenExpiration }, esquema));
            var renovar = _opciones.RefreshTokenProtector.Protect(new AuthenticationTicket(principal,
                new AuthenticationProperties { ExpiresUtc = ahora + _opciones.RefreshTokenExpiration }, esquema + ":Renovar"));

            return new SesionDto("Bearer", token, (long)_opciones.BearerTokenExpiration.TotalSeconds, renovar,
                new UsuarioDto(usuario.Id, usuario.NombreCompleto, usuario.NombreUsuario, usuario.RolNombre,
                    debeCambiarClave, RolesApi.Permisos(usuario.RolNombre)));
        }
    }
}
