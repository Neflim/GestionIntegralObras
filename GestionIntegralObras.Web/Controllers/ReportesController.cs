using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Reportes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize]
    public class ReportesController : BaseController
    {
        private const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        private readonly IReportesService _service;
        private readonly ILogger<ReportesController> _logger;

        public ReportesController(IReportesService service, ILogger<ReportesController> logger)
        {
            _service = service;
            _logger = logger;
        }

        public async Task<IActionResult> Index(ReporteFiltroViewModel filtro)
        {
            ElegirTipo(filtro);
            if (!PuedeVer(filtro)) return Forbid();
            try
            {
                filtro = await _service.GenerarReporteAsync(filtro);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar el reporte {Tipo}", filtro.TipoReporte);
                filtro.Error = "No se pudo generar el reporte. " + MensajesError.Obtener(ex);
            }
            return Mostrar(filtro);
        }

        public Task<IActionResult> ExportarExcel(ReporteFiltroViewModel filtro)
            => ExportarAsync(filtro, "Excel", r => File(_service.ExportarAExcel(r), TipoExcel, NombreArchivo(r, "xlsx")));

        public Task<IActionResult> ExportarPdf(ReporteFiltroViewModel filtro)
            => ExportarAsync(filtro, "PDF", r => File(_service.ExportarAPdf(r), "application/pdf", NombreArchivo(r, "pdf")));

        /// <summary>Muestra el PDF dentro del navegador en lugar de descargarlo.</summary>
        public Task<IActionResult> VerPdf(ReporteFiltroViewModel filtro)
            => ExportarAsync(filtro, "PDF", r =>
            {
                var bytes = _service.ExportarAPdf(r);
                Response.Headers.ContentDisposition = $"inline; filename=\"{NombreArchivo(r, "pdf")}\"";
                return File(bytes, "application/pdf");
            });

        private async Task<IActionResult> ExportarAsync(ReporteFiltroViewModel filtro, string formato, Func<ReporteFiltroViewModel, IActionResult> generar)
        {
            ElegirTipo(filtro);
            if (!PuedeVer(filtro)) return Forbid();
            try
            {
                var reporte = await _service.GenerarReporteAsync(filtro);
                return generar(reporte);
            }
            catch (Exception ex)
            {
                // Se muestra el motivo en pantalla para que el botón nunca "no haga nada"
                _logger.LogError(ex, "Error al exportar a {Formato} el reporte {Tipo}", formato, filtro.TipoReporte);
                var detalle = ex.InnerException != null ? $"{ex.Message} ({ex.InnerException.Message})" : ex.Message;
                filtro.Columnas = new();
                filtro.Filas = new();
                filtro.Error = $"No se pudo crear el archivo {formato}: {detalle}";
                return Mostrar(filtro);
            }
        }

        private IActionResult Mostrar(ReporteFiltroViewModel filtro)
        {
            ModelState.Clear();
            return View("Index", filtro);
        }

        /// <summary>Si no se pidió un reporte (al entrar desde el menú) se muestra el primero que el usuario puede ver.</summary>
        private void ElegirTipo(ReporteFiltroViewModel filtro)
        {
            if (Request.Query.ContainsKey("TipoReporte") && ReporteFiltroViewModel.Tipos.ContainsKey(filtro.TipoReporte ?? "")) return;
            filtro.TipoReporte = PermisosReportes.Permitidos(User).Select(t => t.Key).FirstOrDefault() ?? string.Empty;
        }

        private bool PuedeVer(ReporteFiltroViewModel filtro) => PermisosReportes.Permitido(User, filtro.TipoReporte);

        private static string NombreArchivo(ReporteFiltroViewModel r, string extension)
            => $"Reporte_{r.TipoReporte}_{DateTime.Now:yyyyMMdd_HHmm}.{extension}";
    }
}
