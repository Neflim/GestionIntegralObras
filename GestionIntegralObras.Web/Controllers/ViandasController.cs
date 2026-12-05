using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Responsable de viandas,Supervisor")]
    public class ViandasController : BaseController
    {
        private const string RolesEdicion = "Administrador,Responsable de viandas";
        private readonly IViandasService _service;

        public ViandasController(IViandasService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index(DateTime? fecha, string turno = "Almuerzo")
        {
            var puedeEditar = User.IsInRole("Administrador") || User.IsInRole("Responsable de viandas");
            var vm = await _service.ObtenerJornadaAsync(fecha ?? DateTime.Today, turno, ObtenerUsuarioActualId(), puedeEditar);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public Task<IActionResult> Iniciar(DateTime fecha, string turno)
            => EjecutarAsync(fecha, turno, null, async () =>
            {
                await _service.IniciarJornadaAsync(fecha, turno, ObtenerUsuarioActualId());
                return "Control iniciado. Ahora cargue cuántas viandas llegaron.";
            });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public Task<IActionResult> MarcarEntrega(int entregaId, string estado, DateTime fecha, string turno, string? observaciones)
            => EjecutarAsync(fecha, turno, $"e{entregaId}", async () =>
            {
                await _service.RegistrarEntregaIndividualAsync(entregaId, estado, ObtenerUsuarioActualId(), observaciones);
                return "Cambio guardado.";
            });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public Task<IActionResult> MarcarPendientes(int jornadaId, DateTime fecha, string turno)
            => EjecutarAsync(fecha, turno, null, async () =>
            {
                var cantidad = await _service.MarcarPendientesComoEntregadasAsync(jornadaId, ObtenerUsuarioActualId());
                return $"{cantidad} vianda(s) marcadas como entregadas.";
            });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public Task<IActionResult> GuardarRecibidas(int jornadaId, int? viandasRecibidas, DateTime fecha, string turno, string? observaciones)
            => EjecutarAsync(fecha, turno, null, async () =>
            {
                if (viandasRecibidas == null) throw new InvalidOperationException("Escriba cuántas viandas llegaron.");
                await _service.GuardarRecibidasAsync(jornadaId, viandasRecibidas.Value, ObtenerUsuarioActualId(), observaciones);
                return "Cantidad de viandas recibidas guardada.";
            });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public Task<IActionResult> Cerrar(int jornadaId, DateTime fecha, string turno)
            => EjecutarAsync(fecha, turno, null, async () =>
            {
                await _service.CerrarJornadaAsync(jornadaId, ObtenerUsuarioActualId());
                return "Día cerrado.";
            });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public Task<IActionResult> Reabrir(int jornadaId, DateTime fecha, string turno)
            => EjecutarAsync(fecha, turno, null, async () =>
            {
                await _service.ReabrirJornadaAsync(jornadaId, ObtenerUsuarioActualId());
                return "Día reabierto: ya se pueden hacer cambios.";
            });

        private async Task<IActionResult> EjecutarAsync(DateTime fecha, string turno, string? ancla, Func<Task<string>> accion)
        {
            try
            {
                TempData["Exito"] = await accion();
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            var url = Url.Action(nameof(Index), new { fecha = fecha.ToString("yyyy-MM-dd"), turno }) ?? "/Viandas";
            return Redirect(ancla == null ? url : $"{url}#{ancla}");
        }
    }
}
