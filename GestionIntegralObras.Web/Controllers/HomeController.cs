using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize]
    public class HomeController : BaseController
    {
        private readonly IReportesService _reportesService;

        public HomeController(IReportesService reportesService)
        {
            _reportesService = reportesService;
        }

        public async Task<IActionResult> Index()
        {
            var dashboard = await _reportesService.ObtenerDashboardAsync();
            return View(dashboard);
        }

        [AllowAnonymous]
        public IActionResult Error()
        {
            // Solo se detallan los problemas de base de datos; el resto queda en el registro del servidor
            if (HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error is SqlException ex)
                ViewBag.Detalle = MensajesError.Obtener(ex);
            return View();
        }
    }
}
