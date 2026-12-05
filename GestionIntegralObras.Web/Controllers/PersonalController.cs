using System.Text.Json;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Services.Importacion;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Personal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado de personal,Supervisor")]
    public class PersonalController : BaseController
    {
        private const long TamanoMaximoArchivo = 5 * 1024 * 1024;

        private readonly IPersonalService _service;
        private readonly ImportadorTrabajadores _importador;
        private readonly ILogger<PersonalController> _logger;
        private readonly IPanolService _panolService;

        public PersonalController(IPersonalService service, ImportadorTrabajadores importador, ILogger<PersonalController> logger, IPanolService panolService)
        {
            _service = service;
            _panolService = panolService;
            _importador = importador;
            _logger = logger;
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
                Puestos = await _service.ObtenerPuestosAsync(),
                HerramientasSinDevolver = await HerramientasSinDevolverAsync()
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
                if (entidad.Estado == "Inactivo") await AvisarSiDebeHerramientasAsync(entidad.Id);
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                return View(vm);
            }
        }

        [HttpGet]
        [Authorize(Roles = "Administrador,Encargado de personal")]
        public IActionResult Importar() => View();

        [Authorize(Roles = "Administrador,Encargado de personal")]
        public IActionResult Plantilla()
            => File(ImportadorTrabajadores.CrearPlantilla(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Planilla_trabajadores.xlsx");

        /// <summary>Lee el archivo y muestra la vista previa. No guarda nada.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de personal")]
        [RequestSizeLimit(TamanoMaximoArchivo + 100 * 1024)]
        public async Task<IActionResult> Importar(IFormFile? archivo, string? ordenFecha, string? sector, string? puesto)
        {
            try
            {
                if (archivo == null || archivo.Length == 0) throw new InvalidOperationException("Elegí un archivo.");
                if (archivo.Length > TamanoMaximoArchivo) throw new InvalidOperationException("El archivo supera los 5 MB.");

                using var memoria = new MemoryStream();
                await archivo.CopyToAsync(memoria);
                memoria.Position = 0;

                var mesPrimero = ordenFecha == "mes";
                var lectura = Path.GetExtension(archivo.FileName).ToLowerInvariant() switch
                {
                    ".xlsx" => LectorTrabajadores.LeerExcel(memoria, mesPrimero),
                    ".pdf" => LectorTrabajadores.LeerPdf(memoria.ToArray(), mesPrimero),
                    _ => throw new InvalidOperationException("Solo se pueden importar archivos .xlsx o .pdf. Si es un .xls, abrilo en Excel y guardalo como .xlsx.")
                };
                if (lectura.Filas.Count == 0)
                    throw new InvalidOperationException("No se encontraron trabajadores. Cada uno necesita nombre y DNI o CUIL; si el PDF es una foto o un escaneo, usá la planilla de Excel.");

                foreach (var fila in lectura.Filas)
                {
                    fila.Sector ??= string.IsNullOrWhiteSpace(sector) ? "Obra" : sector.Trim();
                    fila.Puesto ??= string.IsNullOrWhiteSpace(puesto) ? "Obrero" : puesto.Trim();
                }
                await _importador.RevisarAsync(lectura.Filas);

                return View("RevisarImportacion", new ImportacionViewModel
                {
                    NombreArchivo = Path.GetFileName(archivo.FileName),
                    Filas = lectura.Filas,
                    LineasIgnoradas = lectura.LineasIgnoradas,
                    Datos = JsonSerializer.Serialize(lectura.Filas)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al leer el archivo de trabajadores");
                TempData["Error"] = "No se pudo leer el archivo. " + MensajesError.Obtener(ex);
                return RedirectToAction(nameof(Importar));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Encargado de personal")]
        public async Task<IActionResult> ConfirmarImportacion(string datos, List<int> seleccionados)
        {
            try
            {
                var filas = JsonSerializer.Deserialize<List<FilaImportada>>(datos ?? "[]") ?? new();
                var cantidad = await _importador.ImportarAsync(filas, seleccionados, ObtenerUsuarioActualId());
                TempData["Exito"] = $"Se importaron {cantidad} trabajador(es).";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al importar trabajadores");
                TempData["Error"] = "No se importó ningún trabajador. " + MensajesError.Obtener(ex);
                return RedirectToAction(nameof(Importar));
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
                await AvisarSiDebeHerramientasAsync(id);
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Qué tiene cada trabajador sin devolver, por ejemplo "2 × Amoladora, 1 × Taladro".</summary>
        private async Task<Dictionary<int, string>> HerramientasSinDevolverAsync()
        {
            var pendientes = await _panolService.ListarEntregasAsync("ConPendiente");
            return pendientes
                .GroupBy(e => e.TrabajadorId)
                .ToDictionary(
                    g => g.Key,
                    g => string.Join(", ", g.GroupBy(e => e.HerramientaNombre).Select(h => $"{h.Sum(e => e.CantidadPendiente)} × {h.Key}")));
        }

        private async Task AvisarSiDebeHerramientasAsync(int trabajadorId)
        {
            if ((await HerramientasSinDevolverAsync()).TryGetValue(trabajadorId, out var lista))
                TempData["Aviso"] = $"Atención: todavía no devolvió {lista}. Avisá en el pañol para que se registre la devolución.";
        }
    }
}
