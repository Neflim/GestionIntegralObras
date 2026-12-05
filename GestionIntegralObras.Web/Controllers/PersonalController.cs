using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Personal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado de personal,Supervisor")]
    public class PersonalController : BaseController
    {
        private readonly IPersonalService _service;

        public PersonalController(IPersonalService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index(string? busqueda, string? sector, string? puesto, string? estado = "Activo")
        {
            var vm = new PersonalListadoViewModel
            {
                Busqueda = busqueda,
                Sector = sector,
                Puesto = puesto,
                Estado = estado,
                Trabajadores = await _service.ListarAsync(busqueda, sector, puesto, estado == "Todos" ? null : estado),
                Sectores = await _service.ObtenerSectoresAsync(),
                Puestos = await _service.ObtenerPuestosAsync()
            };
            return View(vm);
        }

        [Authorize(Roles = "Administrador,Encargado de personal")]
        public async Task<IActionResult> Crear()
        {
            // Sugiere el siguiente legajo libre
            var todos = await _service.ListarAsync();
            var ultimo = todos
                .Select(t => t.Legajo.StartsWith("LEG-") && int.TryParse(t.Legajo.Substring(4), out var n) ? n : 0)
                .DefaultIfEmpty(0)
                .Max();
            return View(new TrabajadorFormViewModel { Legajo = $"LEG-{ultimo + 1:000}", FechaIngreso = DateTime.Today });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de personal")]
        public async Task<IActionResult> Crear(TrabajadorFormViewModel vm)
        {
            if (!ModelState.IsValid) return View(vm);
            try
            {
                var entidad = new Trabajador
                {
                    Nombre = vm.Nombre,
                    Apellido = vm.Apellido,
                    DNI = vm.DNI,
                    CUIL = vm.CUIL,
                    FechaNacimiento = vm.FechaNacimiento,
                    Legajo = vm.Legajo,
                    Sector = vm.Sector,
                    Puesto = vm.Puesto,
                    FechaIngreso = vm.FechaIngreso,
                    Estado = vm.Estado,
                    Observaciones = vm.Observaciones
                };
                await _service.CrearAsync(entidad, ObtenerUsuarioActualId());
                TempData["Exito"] = "Trabajador registrado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                return View(vm);
            }
        }

        [Authorize(Roles = "Administrador,Encargado de personal")]
        public async Task<IActionResult> Editar(int id)
        {
            var t = await _service.ObtenerPorIdAsync(id);
            if (t == null) return NotFound();
            var vm = new TrabajadorFormViewModel
            {
                Id = t.Id, Nombre = t.Nombre, Apellido = t.Apellido, DNI = t.DNI,
                CUIL = t.CUIL, FechaNacimiento = t.FechaNacimiento,
                Legajo = t.Legajo, Sector = t.Sector, Puesto = t.Puesto,
                FechaIngreso = t.FechaIngreso, Estado = t.Estado, Observaciones = t.Observaciones
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de personal")]
        public async Task<IActionResult> Editar(TrabajadorFormViewModel vm)
        {
            if (!ModelState.IsValid) return View(vm);
            try
            {
                var entidad = new Trabajador
                {
                    Id = vm.Id, Nombre = vm.Nombre, Apellido = vm.Apellido, DNI = vm.DNI,
                    CUIL = vm.CUIL, FechaNacimiento = vm.FechaNacimiento,
                    Legajo = vm.Legajo, Sector = vm.Sector, Puesto = vm.Puesto,
                    FechaIngreso = vm.FechaIngreso, Estado = vm.Estado, Observaciones = vm.Observaciones
                };
                await _service.ActualizarAsync(entidad, ObtenerUsuarioActualId());
                TempData["Exito"] = "Datos del trabajador actualizados.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                return View(vm);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de personal")]
        public async Task<IActionResult> DarDeBaja(int id, string motivoBaja)
        {
            try
            {
                await _service.DarDeBajaAsync(id, motivoBaja, ObtenerUsuarioActualId());
                TempData["Exito"] = "Baja administrativa registrada en el historial.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
