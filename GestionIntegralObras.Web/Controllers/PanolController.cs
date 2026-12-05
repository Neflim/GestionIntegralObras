using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Herramientas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado de pañol,Supervisor")]
    public class PanolController : BaseController
    {
        private readonly IPanolService _panolService;
        private readonly IPersonalService _personalService;
        private readonly IObrasService _obrasService;

        public PanolController(IPanolService panolService, IPersonalService personalService, IObrasService obrasService)
        {
            _panolService = panolService;
            _personalService = personalService;
            _obrasService = obrasService;
        }

        public async Task<IActionResult> Index(string? estado)
        {
            ViewBag.EstadoFiltro = estado;
            var entregas = await _panolService.ListarEntregasAsync(estado);
            return View(entregas);
        }

        [Authorize(Roles = "Administrador,Encargado de pañol")]
        public async Task<IActionResult> NuevaEntrega()
        {
            var vm = new EntregaHerramientaFormViewModel
            {
                HerramientasDisponibles = (await _panolService.ListarHerramientasAsync()).Where(h => h.CantidadDisponible > 0).ToList(),
                Trabajadores = await _personalService.ListarAsync(estado: "Activo"),
                ObrasActivas = await _obrasService.ListarAsync(estado: "Activa")
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de pañol")]
        public async Task<IActionResult> NuevaEntrega(EntregaHerramientaFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.HerramientasDisponibles = (await _panolService.ListarHerramientasAsync()).Where(h => h.CantidadDisponible > 0).ToList();
                vm.Trabajadores = await _personalService.ListarAsync(estado: "Activo");
                vm.ObrasActivas = await _obrasService.ListarAsync(estado: "Activa");
                return View(vm);
            }
            try
            {
                await _panolService.RegistrarEntregaAsync(new EntregaHerramienta
                {
                    HerramientaId = vm.HerramientaId,
                    TrabajadorId = vm.TrabajadorId,
                    ObraId = vm.ObraId,
                    Cantidad = vm.Cantidad,
                    EstadoInicial = vm.EstadoInicial,
                    Observaciones = vm.Observaciones,
                    UsuarioResponsableId = ObtenerUsuarioActualId()
                });
                TempData["Exito"] = "Entrega de herramienta registrada y stock actualizado.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                vm.HerramientasDisponibles = (await _panolService.ListarHerramientasAsync()).Where(h => h.CantidadDisponible > 0).ToList();
                vm.Trabajadores = await _personalService.ListarAsync(estado: "Activo");
                vm.ObrasActivas = await _obrasService.ListarAsync(estado: "Activa");
                return View(vm);
            }
        }

        [Authorize(Roles = "Administrador,Encargado de pañol")]
        public async Task<IActionResult> Devolver(int id)
        {
            var entrega = await _panolService.ObtenerEntregaAsync(id);
            if (entrega == null) return NotFound();
            return View(new DevolucionHerramientaFormViewModel
            {
                EntregaHerramientaId = entrega.Id,
                CantidadDevuelta = entrega.CantidadPendiente,
                Entrega = entrega
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de pañol")]
        public async Task<IActionResult> Devolver(DevolucionHerramientaFormViewModel vm)
        {
            try
            {
                await _panolService.RegistrarDevolucionAsync(new DevolucionHerramienta
                {
                    EntregaHerramientaId = vm.EntregaHerramientaId,
                    CantidadDevuelta = vm.CantidadDevuelta,
                    EstadoDevolucion = vm.EstadoDevolucion,
                    Observaciones = vm.Observaciones,
                    UsuarioResponsableId = ObtenerUsuarioActualId()
                });
                TempData["Exito"] = "Devolución registrada e inventario actualizado.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
                return RedirectToAction(nameof(Devolver), new { id = vm.EntregaHerramientaId });
            }
        }
    }
}
