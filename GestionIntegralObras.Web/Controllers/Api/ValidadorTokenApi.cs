using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>Marca las acciones que se pueden usar aunque falte cambiar la contraseña inicial.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class PermitirSinCambiarClaveAttribute : Attribute { }

    /// <summary>
    /// Lo mismo que hace la web con la cookie, pero para los tokens del celular:
    /// si al usuario lo desactivaron o le cambiaron la contraseña o el rol, el token deja de valer;
    /// y quien entró con la contraseña inicial solo puede cambiarla.
    /// </summary>
    public class ValidadorTokenApi : IAsyncActionFilter
    {
        private readonly IUsuariosRepository _repo;
        private readonly ILogger<ValidadorTokenApi> _logger;

        public ValidadorTokenApi(IUsuariosRepository repo, ILogger<ValidadorTokenApi> logger)
        {
            _repo = repo;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var metadatos = context.ActionDescriptor.EndpointMetadata;
            if (metadatos.OfType<IAllowAnonymous>().Any())
            {
                await next();
                return;
            }

            var principal = context.HttpContext.User;
            var nombre = principal.FindFirst(SeguridadIngreso.ClaimUsuario)?.Value;
            var sello = principal.FindFirst(SeguridadIngreso.ClaimSello)?.Value;
            try
            {
                var usuario = nombre == null ? null : await _repo.ObtenerPorNombreUsuarioAsync(nombre);
                if (usuario == null || !usuario.Activo || sello != SeguridadIngreso.Sello(usuario))
                {
                    context.Result = new UnauthorizedObjectResult(
                        new ErrorDto("La sesión ya no es válida (se cambió la contraseña o el usuario). Volvé a ingresar.", "sesion_vencida"));
                    return;
                }
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "No se pudo comprobar el token contra la base de datos");
                context.Result = new ObjectResult(new ErrorDto("No se pudo acceder a la base de datos. Probá de nuevo en un rato.", "sin_base"))
                {
                    StatusCode = StatusCodes.Status503ServiceUnavailable
                };
                return;
            }

            if (principal.HasClaim(c => c.Type == SeguridadIngreso.ClaimCambiarClave)
                && !metadatos.OfType<PermitirSinCambiarClaveAttribute>().Any())
            {
                context.Result = new ObjectResult(new ErrorDto("Antes de seguir tenés que cambiar la contraseña inicial.", "debe_cambiar_clave"))
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }

            await next();
        }
    }
}
