using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado de pañol")]
    public class CategoriasHerramientasController : BaseController
    {
        private readonly IPanolService _service;

        public CategoriasHerramientasController(IPanolService service)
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
        public async Task<IActionResult> Crear(string? nombre, string? descripcion)
        {
            try
            {
                nombre = nombre?.Trim();
                descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
                if (string.IsNullOrEmpty(nombre))
                    throw new InvalidOperationException("Ingresá el nombre de la categoría.");
                if (nombre.Length > 80 || descripcion?.Length > 250)
                    throw new InvalidOperationException("El nombre puede tener hasta 80 caracteres y la descripción hasta 250.");

                await _service.CrearCategoriaAsync(new CategoriaHerramienta { Nombre = nombre, Descripcion = descripcion });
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
