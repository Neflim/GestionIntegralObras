using System.Globalization;
using System.Security.Claims;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// Base de la API que usa la app del celular. Entra con token (no con la cookie de la web),
    /// responde siempre JSON y comprueba en cada pedido que el usuario siga activo y con la misma contraseña y rol.
    /// </summary>
    [ApiController]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme)]
    [ServiceFilter(typeof(ValidadorTokenApi))]
    [ServiceFilter(typeof(OperacionUnicaApi), Order = 1)]
    public abstract class ApiBaseController : ControllerBase
    {
        protected const string Admin = "Administrador";

        /// <summary>Id del usuario del token. Sin usuario no se sigue (nunca se asume el administrador).</summary>
        protected int UsuarioId
        {
            get
            {
                var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                return int.TryParse(claim, out var id) && id > 0
                    ? id
                    : throw new UnauthorizedAccessException("La sesión no tiene usuario.");
            }
        }

        protected bool TieneRol(params string[] roles) => roles.Any(User.IsInRole);

        /// <summary>Ejecuta una acción y convierte los errores en respuestas JSON con mensajes en español.</summary>
        protected async Task<IActionResult> EjecutarAsync(Func<Task<IActionResult>> accion)
        {
            try
            {
                return await accion();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new ErrorDto(ex.Message));
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized(new ErrorDto("La sesión venció. Volvé a ingresar.", "sesion_vencida"));
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627 or 547)
            {
                return BadRequest(new ErrorDto(MensajesError.Obtener(ex)));
            }
            catch (SqlException ex)
            {
                HttpContext.RequestServices.GetRequiredService<ILogger<ApiBaseController>>()
                    .LogError(ex, "Error de base de datos en la API");
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ErrorDto("No se pudo acceder a la base de datos. Probá de nuevo en un rato.", "sin_base"));
            }
        }

        // ---------- Fechas y horas en texto ----------

        protected static DateTime LeerFecha(string? texto)
        {
            if (DateTime.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
                return fecha.Date;
            throw new InvalidOperationException("La fecha no es válida (tiene que ser año-mes-día, por ejemplo 2026-12-13).");
        }

        protected static TimeSpan? LeerHora(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            if (TimeSpan.TryParseExact(texto.Trim(), new[] { @"hh\:mm", @"h\:mm", @"hh\:mm\:ss" }, CultureInfo.InvariantCulture, out var hora)
                && hora >= TimeSpan.Zero && hora < TimeSpan.FromDays(1))
                return hora;
            throw new InvalidOperationException("La hora no es válida (tiene que ser horas:minutos, por ejemplo 08:30).");
        }

        /// <summary>
        /// Fecha y hora cargadas en el celular. Sin dato, ahora. Una hora adelantada (reloj del
        /// celular mal puesto) se toma como ahora: nada puede quedar registrado en el futuro.
        /// </summary>
        protected static DateTime LeerMomento(string? texto)
        {
            var ahora = Reloj.Ahora;
            if (string.IsNullOrWhiteSpace(texto)) return ahora;
            if (!DateTime.TryParseExact(texto.Trim(), new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss" },
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var momento))
                throw new InvalidOperationException("La fecha y hora no son válidas (tiene que ser año-mes-día horas:minutos, por ejemplo 2026-12-13 08:30).");
            return momento > ahora ? ahora : momento;
        }

        protected static string Fecha(DateTime fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        protected static string? Hora(TimeSpan? hora) => hora?.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

        protected static TrabajadorDto Trabajador(Trabajador t) => new(t.Id, t.NombreCompleto, t.Legajo, t.Sector);
    }
}
