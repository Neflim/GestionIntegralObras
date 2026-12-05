using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Herramientas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado de pañol,Supervisor")]
    public class HerramientasController : BaseController
    {
        private const string RolesEdicion = "Administrador,Encargado de pañol";

        private readonly IPanolService _service;

        public HerramientasController(IPanolService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index(string? busqueda, int? categoriaId)
        {
            ViewBag.Busqueda = busqueda;
            ViewBag.CategoriaId = categoriaId;
            ViewBag.Categorias = await _service.ListarCategoriasAsync();
            var lista = await _service.ListarHerramientasAsync(busqueda, categoriaId);
            return View(lista);
        }

        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Crear()
        {
            var vm = new HerramientaFormViewModel();
            await CompletarAsync(vm, null);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Crear(HerramientaFormViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var herramienta = ArmarHerramienta(vm);
                    await _service.CrearHerramientaAsync(herramienta, ObtenerUsuarioActualId());
                    TempData["Exito"] = $"Herramienta {herramienta.Codigo} registrada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                }
            }
            await CompletarAsync(vm, null);
            return View(vm);
        }

        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Editar(int id)
        {
            var h = await _service.ObtenerHerramientaAsync(id);
            if (h == null) return NotFound();
            var vm = new HerramientaFormViewModel
            {
                Id = h.Id, Nombre = h.Nombre, Descripcion = h.Descripcion, CategoriaId = h.CategoriaId,
                CantidadTotal = h.CantidadTotal, Estado = h.Estado, Observaciones = h.Observaciones
            };
            await CompletarAsync(vm, h);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Editar(HerramientaFormViewModel vm)
        {
            var actual = await _service.ObtenerHerramientaAsync(vm.Id);
            if (actual == null) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    var herramienta = ArmarHerramienta(vm);
                    herramienta.Id = vm.Id;
                    await _service.ActualizarHerramientaAsync(herramienta, ObtenerUsuarioActualId());
                    TempData["Exito"] = $"Herramienta {actual.Codigo} actualizada.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                }
            }
            await CompletarAsync(vm, actual);
            return View(vm);
        }

        /// <summary>Unidades dañadas: vuelven a estar disponibles o se descartan.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Reparar(int id, int cantidad, bool descartar)
        {
            try
            {
                await _service.RegistrarReparacionAsync(id, cantidad, descartar, ObtenerUsuarioActualId());
                TempData["Exito"] = descartar
                    ? $"Se descartaron {cantidad} unidad(es) dañada(s)."
                    : $"{cantidad} unidad(es) volvieron a estar disponibles.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Editar), new { id });
        }

        private static Herramienta ArmarHerramienta(HerramientaFormViewModel vm) => new()
        {
            Nombre = vm.Nombre.Trim(),
            Descripcion = vm.Descripcion,
            CategoriaId = vm.CategoriaId!.Value,
            CantidadTotal = vm.CantidadTotal,
            Estado = vm.Estado,
            Observaciones = vm.Observaciones
        };

        /// <summary>Carga la lista de categorías y los datos que se muestran pero no se editan.</summary>
        private async Task CompletarAsync(HerramientaFormViewModel vm, Herramienta? actual)
        {
            vm.Categorias = await _service.ListarCategoriasAsync(soloActivas: true);
            vm.Actual = actual;
            if (actual == null)
            {
                vm.Codigo = await _service.ProximoCodigoAsync();
                return;
            }

            vm.Codigo = actual.Codigo;
            // La categoría que ya tiene debe figurar aunque después se haya desactivado
            if (vm.Categorias.All(c => c.Id != actual.CategoriaId))
                vm.Categorias.Add(new CategoriaHerramienta { Id = actual.CategoriaId, Nombre = actual.CategoriaNombre });
        }
    }
}
