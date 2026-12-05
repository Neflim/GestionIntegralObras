using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Obras;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize]
    public class ObrasController : BaseController
    {
        private const string RolesEdicion = "Administrador,Supervisor";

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

        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Crear()
        {
            var vm = new ObraFormViewModel { FechaInicio = DateTime.Today };
            await SugerirCodigoAsync(vm);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Crear(ObraFormViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var obra = ArmarObra(vm);
                    obra.Estado = "Activa";
                    await _service.CrearAsync(obra, ObtenerUsuarioActualId());
                    TempData["Exito"] = $"Obra {obra.CodigoObra} registrada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                }
            }
            await SugerirCodigoAsync(vm);
            return View(vm);
        }

        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Editar(int id)
        {
            var o = await _service.ObtenerPorIdAsync(id);
            if (o == null) return NotFound();
            return View(new ObraFormViewModel
            {
                Id = o.Id, CodigoObra = o.CodigoObra, Nombre = o.Nombre, Descripcion = o.Descripcion,
                Direccion = o.Direccion, Responsable = o.Responsable, FechaInicio = o.FechaInicio,
                Estado = o.Estado, FechaFinalizacion = o.FechaFinalizacion
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Editar(ObraFormViewModel vm)
        {
            var actual = await _service.ObtenerPorIdAsync(vm.Id);
            if (actual == null) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    var obra = ArmarObra(vm);
                    await _service.ActualizarAsync(obra, ObtenerUsuarioActualId());
                    TempData["Exito"] = $"Obra {actual.CodigoObra} actualizada.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                }
            }
            vm.CodigoObra = actual.CodigoObra;
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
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

        private static Obra ArmarObra(ObraFormViewModel vm) => new()
        {
            Id = vm.Id,
            Nombre = vm.Nombre.Trim(),
            Descripcion = vm.Descripcion,
            Direccion = vm.Direccion.Trim(),
            Responsable = vm.Responsable.Trim(),
            FechaInicio = vm.FechaInicio!.Value,
            Estado = vm.Estado,
            FechaFinalizacion = vm.FechaFinalizacion
        };

        /// <summary>Código que le tocaría hoy. El definitivo se asigna al guardar, según el año de inicio.</summary>
        private async Task SugerirCodigoAsync(ObraFormViewModel vm)
            => vm.CodigoObra = await _service.ProximoCodigoAsync(vm.FechaInicio ?? DateTime.Today);
    }
}
