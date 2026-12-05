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
            // Solo el administrador ve el detalle de los problemas de base de datos; el resto queda en el registro del servidor
            if (User.IsInRole("Administrador") && HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error is SqlException ex)
                ViewBag.Detalle = MensajesError.Obtener(ex);
            return View();
        }
    }
}
