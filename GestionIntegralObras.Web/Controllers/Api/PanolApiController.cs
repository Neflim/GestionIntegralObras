using System.Globalization;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// Entregas y devoluciones de herramientas desde el celular.
    /// Altas de herramientas, categorías y reparaciones quedan en la web.
    /// </summary>
    [Route("api/panol")]
    [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.VerPanol)]
    public class PanolApiController : ApiBaseController
    {
        private readonly IPanolService _panol;
        private readonly IPersonalService _personal;
        private readonly IObrasService _obras;

        public PanolApiController(IPanolService panol, IPersonalService personal, IObrasService obras)
        {
            _panol = panol;
            _personal = personal;
            _obras = obras;
        }

        /// <summary>
        /// GET api/panol/entregas?estado=ConPendiente — entregas de herramientas.
        /// Por defecto las que todavía tienen algo sin devolver; estado=Todas trae todas.
        /// </summary>
        [HttpGet("entregas")]
        public Task<IActionResult> Entregas(string? estado) => EjecutarAsync(async () =>
        {
            var filtro = string.IsNullOrWhiteSpace(estado) ? "ConPendiente" : estado == "Todas" ? null : estado;
            var entregas = await _panol.ListarEntregasAsync(filtro);
            return Ok(new PanolDto(RolesApi.Tiene(User, RolesApi.EditarPanol), entregas.Select(Convertir).ToList()));
        });

        /// <summary>GET api/panol/entregas/{id} — una entrega, para registrar su devolución.</summary>
        [HttpGet("entregas/{id:int}")]
        public Task<IActionResult> Entrega(int id) => EjecutarAsync(async () =>
        {
            var entrega = await _panol.ObtenerEntregaAsync(id);
            return entrega == null
                ? NotFound(new ErrorDto("Entrega no encontrada."))
                : Ok(Convertir(entrega));
        });

        /// <summary>GET api/panol/opciones — herramientas disponibles, trabajadores activos y obras activas, para una entrega nueva.</summary>
        [HttpGet("opciones")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarPanol)]
        public Task<IActionResult> Opciones() => EjecutarAsync(async () =>
        {
            // Mismo criterio que la web: solo herramientas operativas con unidades en el pañol
            var herramientas = (await _panol.ListarHerramientasAsync())
                .Where(h => h.Estado == "Operativa" && h.CantidadDisponible > 0)
                .Select(h => new HerramientaDto(h.Id, h.Codigo, h.Nombre, h.CategoriaNombre, h.CantidadDisponible))
                .ToList();
            var trabajadores = (await _personal.ListarAsync(estado: "Activo")).Select(Trabajador).ToList();
            var obras = (await _obras.ListarAsync(estado: "Activa"))
                .Select(o => new ObraDto(o.Id, o.CodigoObra, o.Nombre))
                .ToList();
            return Ok(new OpcionesPanolDto(herramientas, trabajadores, obras));
        });

        /// <summary>POST api/panol/entregas — entrega una herramienta a un trabajador y descuenta el stock.</summary>
        [HttpPost("entregas")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarPanol)]
        public Task<IActionResult> NuevaEntrega(NuevaEntregaPedido pedido) => EjecutarAsync(async () =>
        {
            var id = await _panol.RegistrarEntregaAsync(new EntregaHerramienta
            {
                HerramientaId = pedido.HerramientaId,
                TrabajadorId = pedido.TrabajadorId,
                ObraId = pedido.ObraId,
                Cantidad = pedido.Cantidad,
                EstadoInicial = pedido.EstadoInicial.Trim(),
                Observaciones = string.IsNullOrWhiteSpace(pedido.Observaciones) ? null : pedido.Observaciones.Trim(),
                FechaHoraEntrega = LeerMomento(pedido.FechaHora),
                UsuarioResponsableId = UsuarioId
            });
            return Ok(new MensajeDto("Entrega registrada y stock actualizado.", Id: id));
        });

        /// <summary>POST api/panol/entregas/{id}/devolucion — devuelve todo o parte de una entrega.</summary>
        [HttpPost("entregas/{id:int}/devolucion")]
        [Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme, Roles = RolesApi.EditarPanol)]
        public Task<IActionResult> Devolver(int id, DevolucionPedido pedido) => EjecutarAsync(async () =>
        {
            await _panol.RegistrarDevolucionAsync(new DevolucionHerramienta
            {
                EntregaHerramientaId = id,
                CantidadDevuelta = pedido.Cantidad,
                EstadoDevolucion = pedido.Estado,
                Observaciones = string.IsNullOrWhiteSpace(pedido.Observaciones) ? null : pedido.Observaciones.Trim(),
                FechaHoraDevolucion = LeerMomento(pedido.FechaHora),
                UsuarioResponsableId = UsuarioId
            });
            return Ok(new MensajeDto("Devolución registrada e inventario actualizado."));
        });

        private static EntregaHerramientaDto Convertir(EntregaHerramienta e) => new(
            e.Id, e.HerramientaCodigo, e.HerramientaNombre,
            new TrabajadorDto(e.TrabajadorId, e.TrabajadorNombre, string.Empty, string.Empty),
            e.ObraNombre, e.Cantidad, e.CantidadDevuelta, e.CantidadPendiente,
            e.FechaHoraEntrega.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            e.EstadoInicial, e.EstadoEntrega, e.Observaciones);
    }
}
