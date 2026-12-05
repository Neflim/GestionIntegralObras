using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize]
    public class ObrasController : BaseController
    {
        private readonly IObrasService _service;

        public ObrasController(IObrasService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index(string? estado)
        {
            ViewBag.EstadoFiltro = estado;
            var obras = await _service.ListarAsync(estado);
            return View(obras);
        }

        public async Task<IActionResult> Detalle(int id)
        {
            var vm = await _service.ObtenerDetalleCompletoAsync(id);
            if (vm == null) return NotFound();
            return View(vm);
        }

        [Authorize(Roles = "Administrador,Supervisor")]
        public IActionResult Crear() => View(new Obra { FechaInicio = DateTime.Today });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Crear(Obra obra)
        {
            if (!ModelState.IsValid) return View(obra);
            try
            {
                await _service.CrearAsync(obra, ObtenerUsuarioActualId());
                TempData["Exito"] = "Obra registrada correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                return View(obra);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Finalizar(int id)
        {
            try
            {
                await _service.FinalizarAsync(id, DateTime.Today, ObtenerUsuarioActualId());
                TempData["Exito"] = "Obra marcada como finalizada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
