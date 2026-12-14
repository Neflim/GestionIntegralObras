using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// Asistencia del día desde el celular: entradas, presentes de todos y salidas.
    /// Corregir o borrar registros (con motivo) queda en la web.
    /// </summary>
    [Route("api/asistencia")]
    [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.VerAsistencia)]
    public class AsistenciaApiController : ApiBaseController
    {
        private static readonly string[] Estados = { "Presente", "Tardanza", "Ausente", "Justificado" };

        private readonly IAsistenciaService _asistencia;
        private readonly IPersonalService _personal;

        public AsistenciaApiController(IAsistenciaService asistencia, IPersonalService personal)
        {
            _asistencia = asistencia;
            _personal = personal;
        }

        /// <summary>GET api/asistencia?fecha=2026-12-13 — lo cargado ese día y quiénes faltan cargar (por defecto hoy).</summary>
        [HttpGet]
        public Task<IActionResult> Dia(string? fecha) => EjecutarAsync(async () =>
        {
            var dia = string.IsNullOrWhiteSpace(fecha) ? Reloj.Hoy : LeerFecha(fecha);
            var registros = await _asistencia.ConsultarAsync(dia, dia);
            var cargados = registros.Select(a => a.TrabajadorId).ToHashSet();

            // Igual que la web: activos sin registro, sin contar a quienes ingresaron después de ese día
            var sinCargar = (await _personal.ListarAsync(estado: "Activo"))
                .Where(t => !cargados.Contains(t.Id) && (t.FechaIngreso == null || t.FechaIngreso.Value.Date <= dia))
                .Select(Trabajador)
                .ToList();

            return Ok(new AsistenciaDiaDto(
                Fecha(dia),
                RolesApi.Tiene(User, RolesApi.EditarAsistencia),
                Estados,
                registros.Select(a => new AsistenciaDto(
                    a.Id, new TrabajadorDto(a.TrabajadorId, a.TrabajadorNombre, a.TrabajadorLegajo, a.TrabajadorSector),
                    a.Estado, Hora(a.HoraEntrada), Hora(a.HoraSalida), a.Observaciones)).ToList(),
                sinCargar));
        });

        /// <summary>POST api/asistencia/entradas — registra a un trabajador (presente, tardanza, ausente o justificado).</summary>
        [HttpPost("entradas")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarAsistencia)]
        public Task<IActionResult> RegistrarEntrada(EntradaPedido pedido) => EjecutarAsync(async () =>
        {
            await _asistencia.RegistrarEntradaAsync(pedido.TrabajadorId, LeerFecha(pedido.Fecha), LeerHora(pedido.Hora),
                pedido.Estado, UsuarioId, pedido.Observaciones);
            return Ok(new MensajeDto("Asistencia registrada."));
        });

        /// <summary>POST api/asistencia/presentes — marca presentes a todos los que faltaba cargar ese día.</summary>
        [HttpPost("presentes")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarAsistencia)]
        public Task<IActionResult> RegistrarPresentes(PresentesPedido pedido) => EjecutarAsync(async () =>
        {
            var hora = LeerHora(pedido.Hora) ?? Reloj.HoraActual;
            var cantidad = await _asistencia.RegistrarPresentesFaltantesAsync(LeerFecha(pedido.Fecha), hora, UsuarioId);
            return Ok(new MensajeDto($"{cantidad} trabajador(es) marcados como presentes.", cantidad));
        });

        /// <summary>POST api/asistencia/{id}/salida — registra la hora de salida.</summary>
        [HttpPost("{id:int}/salida")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarAsistencia)]
        public Task<IActionResult> RegistrarSalida(int id, SalidaPedido pedido) => EjecutarAsync(async () =>
        {
            var hora = LeerHora(pedido.Hora) ?? Reloj.HoraActual;
            var nota = string.IsNullOrWhiteSpace(pedido.Observaciones) ? null : pedido.Observaciones.Trim();
            await _asistencia.RegistrarSalidaAsync(id, hora, UsuarioId, nota);
            return Ok(new MensajeDto("Salida registrada."));
        });
    }
}
