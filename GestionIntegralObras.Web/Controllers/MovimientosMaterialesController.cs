using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Materiales;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Responsable de materiales,Supervisor")]
    public class MovimientosMaterialesController : BaseController
    {
        private const int DiasRecientes = 30;

        private readonly IMaterialesService _matService;
        private readonly IPersonalService _personalService;
        private readonly IObrasService _obrasService;

        public MovimientosMaterialesController(IMaterialesService matService, IPersonalService personalService, IObrasService obrasService)
        {
            _matService = matService;
            _personalService = personalService;
            _obrasService = obrasService;
        }

        public async Task<IActionResult> Index(DateTime? fechaDesde, DateTime? fechaHasta, int? materialId, int? obraId, string? tipoMovimiento)
        {
            // Al entrar se muestran solo los últimos días; con las fechas en blanco, todo el historial
            var soloRecientes = !Request.Query.ContainsKey("fechaDesde") && !Request.Query.ContainsKey("fechaHasta");
            if (soloRecientes) fechaDesde = DateTime.Today.AddDays(-DiasRecientes);

            var vm = new MovimientosListadoViewModel
            {
                SoloRecientes = soloRecientes,
                FechaDesde = fechaDesde,
                FechaHasta = fechaHasta,
                MaterialId = materialId,
                ObraId = obraId,
                TipoMovimiento = tipoMovimiento,
                Movimientos = await _matService.ListarMovimientosAsync(fechaDesde, fechaHasta, materialId, obraId, tipoMovimiento),
                Materiales = await _matService.ListarMaterialesAsync(),
                Obras = await _obrasService.ListarAsync()
            };
            return View(vm);
        }

        [Authorize(Roles = "Administrador,Responsable de materiales")]
        public async Task<IActionResult> Registrar(string tipo = "Ingreso")
        {
            var vm = new MovimientoMaterialFormViewModel
            {
                TipoMovimiento = tipo,
                Materiales = await _matService.ListarMaterialesAsync(),
                Trabajadores = await _personalService.ListarAsync(estado: "Activo"),
                Obras = await _obrasService.ListarAsync(estado: "Activa")
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Responsable de materiales")]
        public async Task<IActionResult> Registrar(MovimientoMaterialFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Materiales = await _matService.ListarMaterialesAsync();
                vm.Trabajadores = await _personalService.ListarAsync(estado: "Activo");
                vm.Obras = await _obrasService.ListarAsync(estado: "Activa");
                return View(vm);
            }
            try
            {
                await _matService.RegistrarMovimientoAsync(new MovimientoMaterial
                {
                    MaterialId = vm.MaterialId!.Value,
                    TipoMovimiento = vm.TipoMovimiento,
                    Cantidad = vm.Cantidad!.Value,
                    TrabajadorId = vm.TrabajadorId,
                    ObraId = vm.ObraId,
                    Proveedor = vm.Proveedor,
                    NumeroRemito = vm.NumeroRemito,
                    MotivoAjuste = vm.MotivoAjuste,
                    Observaciones = vm.Observaciones,
                    UsuarioResponsableId = ObtenerUsuarioActualId()
                });
                TempData["Exito"] = $"Movimiento ({vm.TipoMovimiento}) registrado con éxito.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                vm.Materiales = await _matService.ListarMaterialesAsync();
                vm.Trabajadores = await _personalService.ListarAsync(estado: "Activo");
                vm.Obras = await _obrasService.ListarAsync(estado: "Activa");
                return View(vm);
            }
        }
    }
}
