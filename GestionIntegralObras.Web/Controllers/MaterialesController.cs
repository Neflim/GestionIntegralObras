using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Materiales;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Responsable de materiales,Supervisor")]
    public class MaterialesController : BaseController
    {
        private readonly IMaterialesService _service;

        public MaterialesController(IMaterialesService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index(string? busqueda, int? categoriaId, string? disponibilidad = "Todos")
        {
            var vm = new MaterialListadoViewModel
            {
                Busqueda = busqueda,
                CategoriaId = categoriaId,
                Disponibilidad = disponibilidad,
                Materiales = await _service.ListarMaterialesAsync(busqueda, categoriaId, disponibilidad),
                Categorias = await _service.ListarCategoriasAsync(soloActivas: true)
            };
            return View(vm);
        }

        [Authorize(Roles = "Administrador,Responsable de materiales")]
        public async Task<IActionResult> Crear()
        {
            return View(new MaterialFormViewModel
            {
                Categorias = await _service.ListarCategoriasAsync(soloActivas: true),
                Unidades = await _service.ListarUnidadesAsync()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Responsable de materiales")]
        public async Task<IActionResult> Crear(MaterialFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Categorias = await _service.ListarCategoriasAsync(soloActivas: true);
                vm.Unidades = await _service.ListarUnidadesAsync();
                return View(vm);
            }
            try
            {
                await _service.CrearMaterialAsync(new Material
                {
                    Codigo = vm.Codigo, Nombre = vm.Nombre, Descripcion = vm.Descripcion,
                    CategoriaId = vm.CategoriaId, UnidadMedidaId = vm.UnidadMedidaId,
                    StockActual = vm.StockActual, StockMinimo = vm.StockMinimo, Observaciones = vm.Observaciones
                }, ObtenerUsuarioActualId());
                TempData["Exito"] = "Material registrado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                vm.Categorias = await _service.ListarCategoriasAsync(soloActivas: true);
                vm.Unidades = await _service.ListarUnidadesAsync();
                return View(vm);
            }
        }
    }
}
