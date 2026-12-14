using GestionIntegralObras.Web.Models.Viandas;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Api;
using GestionIntegralObras.Web.ViewModels.Viandas;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>Control de viandas desde el celular. Usa el mismo servicio que la pantalla de la web.</summary>
    [Route("api/viandas")]
    [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.VerViandas)]
    public class ViandasApiController : ApiBaseController
    {
        private readonly IViandasService _service;

        public ViandasApiController(IViandasService service)
        {
            _service = service;
        }

        /// <summary>GET api/viandas?fecha=2026-12-13&amp;turno=Almuerzo — el día y turno pedidos (por defecto hoy, almuerzo).</summary>
        [HttpGet]
        public Task<IActionResult> Dia(string? fecha, string? turno) => EjecutarAsync(async () =>
        {
            var dia = string.IsNullOrWhiteSpace(fecha) ? Reloj.Hoy : LeerFecha(fecha);
            var puedeEditar = RolesApi.Tiene(User, RolesApi.EditarViandas);
            var vm = await _service.ObtenerJornadaAsync(dia, turno ?? "Almuerzo", UsuarioId, puedeEditar);
            return Ok(Convertir(vm, puedeEditar));
        });

        /// <summary>POST api/viandas/iniciar — empieza el control del día y turno (si ya estaba empezado, no hace nada).</summary>
        [HttpPost("iniciar")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarViandas)]
        public Task<IActionResult> Iniciar(IniciarJornadaPedido pedido) => EjecutarAsync(async () =>
        {
            var dia = LeerFecha(pedido.Fecha);
            await _service.IniciarJornadaAsync(dia, pedido.Turno, UsuarioId);
            var vm = await _service.ObtenerJornadaAsync(dia, pedido.Turno, UsuarioId, true);
            return Ok(Convertir(vm, true));
        });

        /// <summary>POST api/viandas/entregas/{id} — cambia el estado de la vianda de un trabajador.</summary>
        [HttpPost("entregas/{id:int}")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarViandas)]
        public Task<IActionResult> MarcarEntrega(int id, EstadoViandaPedido pedido) => EjecutarAsync(async () =>
        {
            await _service.RegistrarEntregaIndividualAsync(id, pedido.Estado, UsuarioId, LimpiarNota(pedido.Observaciones), LeerHora(pedido.Hora));
            return Ok(new MensajeDto("Cambio guardado."));
        });

        /// <summary>POST api/viandas/jornadas/{id}/marcar-pendientes — todas las pendientes pasan a entregadas.</summary>
        [HttpPost("jornadas/{id:int}/marcar-pendientes")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarViandas)]
        public Task<IActionResult> MarcarPendientes(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] HoraPedido? pedido) => EjecutarAsync(async () =>
        {
            var cantidad = await _service.MarcarPendientesComoEntregadasAsync(id, UsuarioId, LeerHora(pedido?.Hora));
            return Ok(new MensajeDto($"{cantidad} vianda(s) marcadas como entregadas.", cantidad));
        });

        /// <summary>POST api/viandas/jornadas/{id}/recibidas — cuántas viandas llegaron.</summary>
        [HttpPost("jornadas/{id:int}/recibidas")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarViandas)]
        public Task<IActionResult> GuardarRecibidas(int id, RecibidasPedido pedido) => EjecutarAsync(async () =>
        {
            await _service.GuardarRecibidasAsync(id, pedido.Recibidas, UsuarioId, LimpiarNota(pedido.Observaciones));
            return Ok(new MensajeDto("Cantidad de viandas recibidas guardada."));
        });

        /// <summary>POST api/viandas/jornadas/{id}/cerrar — cierra el día. Reabrirlo se hace desde la web (solo administrador).</summary>
        [HttpPost("jornadas/{id:int}/cerrar")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarViandas)]
        public Task<IActionResult> Cerrar(int id) => EjecutarAsync(async () =>
        {
            await _service.CerrarJornadaAsync(id, UsuarioId);
            return Ok(new MensajeDto("Día cerrado."));
        });

        private static string? LimpiarNota(string? nota) => string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();

        private static ViandasDiaDto Convertir(ViandasJornadaViewModel vm, bool puedeEditar)
        {
            var j = vm.Jornada;
            return new ViandasDiaDto(
                Fecha(vm.Fecha), vm.Turno, ViandasJornadaViewModel.Turnos, puedeEditar,
                j == null ? null : new JornadaDto(j.Id, j.ViandasRecibidas, j.ViandasEntregadas, j.ViandasSobrantes, j.ViandasFaltantes, j.Cerrada, j.Observaciones),
                vm.Entregas.Select(Convertir).ToList(),
                new TotalesViandasDto(vm.TotalPendientes, vm.TotalEntregadas, vm.TotalNoCorresponde, vm.TotalIncidencias));
        }

        private static EntregaViandaDto Convertir(EntregaVianda e) => new(
            e.Id, new TrabajadorDto(e.TrabajadorId, e.TrabajadorNombre, e.TrabajadorLegajo, e.TrabajadorSector),
            e.Estado, Hora(e.HoraEntrega), e.Observaciones);
    }
}
