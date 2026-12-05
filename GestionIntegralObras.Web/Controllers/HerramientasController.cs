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

        [Authorize(Roles = "Administrador,Encargado de pañol")]
        public async Task<IActionResult> Crear()
        {
            return View(new HerramientaFormViewModel { Categorias = await _service.ListarCategoriasAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de pañol")]
        public async Task<IActionResult> Crear(HerramientaFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Categorias = await _service.ListarCategoriasAsync();
                return View(vm);
            }
            try
            {
                await _service.CrearHerramientaAsync(new Herramienta
                {
                    Codigo = vm.Codigo, Nombre = vm.Nombre, Descripcion = vm.Descripcion,
                    CategoriaId = vm.CategoriaId, CantidadTotal = vm.CantidadTotal,
                    CantidadDisponible = vm.CantidadDisponible, Estado = vm.Estado, Observaciones = vm.Observaciones
                }, ObtenerUsuarioActualId());
                TempData["Exito"] = "Herramienta creada correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                vm.Categorias = await _service.ListarCategoriasAsync();
                return View(vm);
            }
        }
    }
}
