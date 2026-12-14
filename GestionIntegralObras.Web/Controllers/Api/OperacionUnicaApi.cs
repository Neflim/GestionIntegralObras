using System.Security.Claims;
using System.Text.Json;
using GestionIntegralObras.Web.Repositories;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// Cada cosa que el celular carga (POST) viene con un código único en el encabezado X-Operacion-Id.
    /// Si se cortó la señal justo cuando la web contestaba, la app lo reenvía con el mismo código:
    /// la web lo reconoce y devuelve la misma respuesta sin cargarlo de nuevo (por ejemplo, una entrega de pañol).
    /// Sin el encabezado, funciona como siempre.
    /// </summary>
    public class OperacionUnicaApi : IAsyncActionFilter
    {
        public const string Encabezado = "X-Operacion-Id";
        public const string EncabezadoRepetida = "X-Operacion-Repetida";

        private readonly IOperacionesAppRepository _repo;
        private readonly JsonSerializerOptions _json;
        private readonly ILogger<OperacionUnicaApi> _logger;

        public OperacionUnicaApi(IOperacionesAppRepository repo, IOptions<JsonOptions> json, ILogger<OperacionUnicaApi> logger)
        {
            _repo = repo;
            _json = json.Value.JsonSerializerOptions;
            _logger = logger;
        }

        private static ObjectResult Respuesta(int codigo, string mensaje, string clave) =>
            new(new ErrorDto(mensaje, clave)) { StatusCode = codigo };

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            if (!HttpMethods.IsPost(http.Request.Method)
                || !http.Request.Headers.TryGetValue(Encabezado, out var valor)
                || context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            {
                await next();
                return;
            }

            if (!Guid.TryParse(valor.ToString(), out var id) || id == Guid.Empty)
            {
                context.Result = Respuesta(400, "El código del envío no es válido.", "operacion_invalida");
                return;
            }
            if (!int.TryParse(http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var usuarioId))
            {
                context.Result = Respuesta(401, "La sesión venció. Volvé a ingresar.", "sesion_vencida");
                return;
            }
            var ruta = http.Request.Path.ToString();

            OperacionApp? previa;
            try
            {
                previa = await _repo.ReservarAsync(id, usuarioId, ruta);
            }
            catch (SqlException ex) when (ex.Number == 208)
            {
                _logger.LogError("Falta la tabla OperacionesApp: hay que correr Database/ActualizarBase-AppSinSenal.sql");
                context.Result = Respuesta(503,
                    "Falta actualizar la base de datos de la web (script ActualizarBase-AppSinSenal.sql). Avisale a quien administra la web.",
                    "falta_actualizar_base");
                return;
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "No se pudo registrar el envío {Id} del celular", id);
                context.Result = Respuesta(503, "No se pudo acceder a la base de datos. Probá de nuevo en un rato.", "sin_base");
                return;
            }

            if (previa != null)
            {
                if (previa.UsuarioId != usuarioId || !string.Equals(previa.Ruta, ruta, StringComparison.OrdinalIgnoreCase))
                {
                    context.Result = Respuesta(409, "Ese código de envío ya se usó para otra cosa.", "operacion_repetida_distinta");
                    return;
                }
                if (previa.CodigoHttp == null)
                {
                    context.Result = Respuesta(409, "Ese envío todavía se está procesando. Se vuelve a probar en un rato.", "en_proceso");
                    return;
                }
                // Ya se había hecho: misma respuesta, sin cargar nada de nuevo
                http.Response.Headers[EncabezadoRepetida] = "1";
                context.Result = new ContentResult
                {
                    Content = previa.Respuesta ?? "{}",
                    ContentType = "application/json; charset=utf-8",
                    StatusCode = previa.CodigoHttp,
                };
                return;
            }

            var hecho = await next();

            if (hecho.Exception != null && !hecho.ExceptionHandled)
            {
                await LiberarSinFallarAsync(id);
                return;
            }

            var codigo = (hecho.Result as IStatusCodeActionResult)?.StatusCode ?? StatusCodes.Status200OK;
            if (codigo >= 500)
            {
                // Problema de la web o de la base: que el celular pueda volver a mandarlo
                await LiberarSinFallarAsync(id);
                return;
            }

            var valorRespuesta = (hecho.Result as ObjectResult)?.Value;
            var cuerpo = valorRespuesta == null ? "{}" : JsonSerializer.Serialize(valorRespuesta, valorRespuesta.GetType(), _json);
            try
            {
                await _repo.GuardarRespuestaAsync(id, codigo, cuerpo);
            }
            catch (SqlException ex)
            {
                // Lo pedido ya se hizo; si no se pudo anotar, un reenvío quedaría «en proceso» y se avisa en la app
                _logger.LogError(ex, "No se pudo guardar la respuesta del envío {Id} del celular", id);
            }
        }

        private async Task LiberarSinFallarAsync(Guid id)
        {
            try
            {
                await _repo.LiberarAsync(id);
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "No se pudo liberar el envío {Id} del celular", id);
            }
        }
    }
}
