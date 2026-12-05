using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.UnidadesMedida;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Materiales;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Responsable de materiales,Supervisor")]
    public class MaterialesController : BaseController
    {
        private const string RolesEdicion = "Administrador,Responsable de materiales";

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

        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Crear()
        {
            var vm = new MaterialFormViewModel();
            await CompletarAsync(vm, null);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Crear(MaterialFormViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var material = ArmarMaterial(vm);
                    material.StockActual = vm.StockActual;
                    await _service.CrearMaterialAsync(material, ObtenerUsuarioActualId());
                    TempData["Exito"] = $"Material {material.Codigo} registrado correctamente.";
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
            var m = await _service.ObtenerMaterialAsync(id);
            if (m == null) return NotFound();
            var vm = new MaterialFormViewModel
            {
                Id = m.Id, Nombre = m.Nombre, Descripcion = m.Descripcion,
                CategoriaId = m.CategoriaId, UnidadMedidaId = m.UnidadMedidaId,
                StockMinimo = m.StockMinimo.SinCerosSobrantes(), Estado = m.Estado, Observaciones = m.Observaciones
            };
            await CompletarAsync(vm, m);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> Editar(MaterialFormViewModel vm)
        {
            var actual = await _service.ObtenerMaterialAsync(vm.Id);
            if (actual == null) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    var material = ArmarMaterial(vm);
                    material.Id = vm.Id;
                    material.Estado = vm.Estado;
                    await _service.ActualizarMaterialAsync(material, ObtenerUsuarioActualId());
                    TempData["Exito"] = $"Material {actual.Codigo} actualizado.";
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

        private static Material ArmarMaterial(MaterialFormViewModel vm) => new()
        {
            Nombre = vm.Nombre.Trim(),
            Descripcion = vm.Descripcion,
            CategoriaId = vm.CategoriaId!.Value,
            UnidadMedidaId = vm.UnidadMedidaId!.Value,
            StockMinimo = vm.StockMinimo,
            Observaciones = vm.Observaciones
        };

        /// <summary>Carga las listas y los datos que se muestran pero no se editan.</summary>
        private async Task CompletarAsync(MaterialFormViewModel vm, Material? actual)
        {
            vm.Categorias = await _service.ListarCategoriasAsync(soloActivas: true);
            vm.Unidades = await _service.ListarUnidadesAsync();
            if (actual == null)
            {
                vm.Codigo = await _service.ProximoCodigoAsync();
                return;
            }

            vm.Codigo = actual.Codigo;
            vm.StockActual = actual.StockActual;
            vm.UnidadBloqueada = await _service.TieneMovimientosAsync(actual.Id);
            if (vm.UnidadBloqueada) vm.UnidadMedidaId = actual.UnidadMedidaId;

            // La categoría o la unidad que ya tiene deben figurar aunque después se hayan desactivado
            if (vm.Categorias.All(c => c.Id != actual.CategoriaId))
                vm.Categorias.Add(new CategoriaMaterial { Id = actual.CategoriaId, Nombre = actual.CategoriaNombre });
            if (vm.Unidades.All(u => u.Id != actual.UnidadMedidaId))
                vm.Unidades.Add(new UnidadMedida { Id = actual.UnidadMedidaId, Nombre = actual.UnidadMedidaNombre, Abreviatura = actual.UnidadMedidaAbreviatura });
        }
    }
}
