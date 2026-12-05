using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Asistencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado de personal,Supervisor")]
    public class AsistenciaController : BaseController
    {
        private const string RolesEdicion = "Administrador,Encargado de personal";

        private readonly IAsistenciaService _asistenciaService;
        private readonly IPersonalService _personalService;

        public AsistenciaController(IAsistenciaService asistenciaService, IPersonalService personalService)
        {
            _asistenciaService = asistenciaService;
            _personalService = personalService;
        }

        public async Task<IActionResult> Index(DateTime? fechaDesde, DateTime? fechaHasta, int? trabajadorId, string? sector)
        {
            var desde = fechaDesde ?? DateTime.Today;
            var hasta = fechaHasta ?? desde;
            if (desde > hasta) (desde, hasta) = (hasta, desde);

            var vm = new AsistenciaListadoViewModel
            {
                FechaDesde = desde,
                FechaHasta = hasta,
                TrabajadorId = trabajadorId,
                Sector = sector,
                Registros = await _asistenciaService.ConsultarAsync(desde, hasta, trabajadorId, sector),
                TrabajadoresActivos = await _personalService.ListarAsync(estado: "Activo"),
                Sectores = await _personalService.ObtenerSectoresAsync()
            };

            if (vm.UnSoloDia)
            {
                // Se consulta sin filtros para saber quién falta cargar realmente
                var delDia = await _asistenciaService.ConsultarAsync(desde, desde);
                var cargados = delDia.Select(a => a.TrabajadorId).ToHashSet();
                vm.SinCargar = vm.TrabajadoresActivos
                    .Where(t => !cargados.Contains(t.Id) && (t.FechaIngreso == null || t.FechaIngreso.Value.Date <= desde.Date))
                    .ToList();
            }
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> RegistrarEntrada(int trabajadorId, DateTime fecha, TimeSpan? horaEntrada, string estado, string? observaciones)
        {
            try
            {
                await _asistenciaService.RegistrarEntradaAsync(trabajadorId, fecha, horaEntrada, estado, ObtenerUsuarioActualId(), observaciones);
                TempData["Exito"] = "Asistencia registrada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return VolverA(fecha, fecha);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> RegistrarPresentes(DateTime fecha, TimeSpan? horaEntrada)
        {
            try
            {
                var cantidad = await _asistenciaService.RegistrarPresentesFaltantesAsync(fecha, horaEntrada ?? DateTime.Now.TimeOfDay, ObtenerUsuarioActualId());
                TempData["Exito"] = $"{cantidad} trabajador(es) marcados como presentes.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return VolverA(fecha, fecha);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesEdicion)]
        public async Task<IActionResult> RegistrarSalida(int asistenciaId, TimeSpan? horaSalida, DateTime fechaDesde, DateTime fechaHasta)
        {
            try
            {
                await _asistenciaService.RegistrarSalidaAsync(asistenciaId, horaSalida ?? DateTime.Now.TimeOfDay, ObtenerUsuarioActualId(), null);
                TempData["Exito"] = "Salida registrada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return VolverA(fechaDesde, fechaHasta);
        }

        private IActionResult VolverA(DateTime desde, DateTime hasta)
            => RedirectToAction(nameof(Index), new { fechaDesde = desde.ToString("yyyy-MM-dd"), fechaHasta = hasta.ToString("yyyy-MM-dd") });
    }
}
