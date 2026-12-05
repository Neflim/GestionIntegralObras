using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Responsable de materiales")]
    public class CategoriasMaterialesController : BaseController
    {
        private readonly IMaterialesService _service;

        public CategoriasMaterialesController(IMaterialesService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index()
        {
            var categorias = await _service.ListarCategoriasAsync();
            return View(categorias);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(string nombre, string? descripcion)
        {
            try
            {
                await _service.CrearCategoriaAsync(new CategoriaMaterial { Nombre = nombre, Descripcion = descripcion });
                TempData["Exito"] = "Categoría creada correctamente.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id, bool activa)
        {
            try
            {
                await _service.CambiarEstadoCategoriaAsync(id, activa);
                TempData["Exito"] = activa ? "Categoría activada." : "Categoría desactivada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
