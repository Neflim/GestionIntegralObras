using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class CopiasController : BaseController
    {
        private readonly CopiaSeguridadService _copias;
        private readonly IAsistenciaRepository _auditoria;
        private readonly ILogger<CopiasController> _logger;

        public CopiasController(CopiaSeguridadService copias, IAsistenciaRepository auditoria, ILogger<CopiasController> logger)
        {
            _copias = copias;
            _auditoria = auditoria;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.UltimaCopia = await _copias.UltimaDescargaAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Descargar()
        {
            try
            {
                var zip = await _copias.CrearAsync();
                await _auditoria.RegistrarAuditoriaAsync(ObtenerUsuarioActualId(), "Copias", "Descarga", "BaseDeDatos", null, "Descarga de copia de seguridad");
                return File(zip, "application/zip", $"Copia_GestionObras_{DateTime.Now:yyyyMMdd_HHmm}.zip");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear la copia de seguridad");
                TempData["Error"] = "No se pudo crear la copia de seguridad. " + MensajesError.Obtener(ex);
                return RedirectToAction(nameof(Index));
            }
        }
    }
}
