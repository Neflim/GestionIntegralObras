using System.Security.Claims;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services;
using GestionIntegralObras.Web.ViewModels.Usuarios;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Controllers
{
    public class UsuariosController : BaseController
    {
        private readonly IUsuariosRepository _repo;
        private readonly IAsistenciaRepository _auditoria;
        private readonly ProtectorIngreso _protector;
        private readonly IWebHostEnvironment _entorno;
        private readonly ILogger<UsuariosController> _logger;

        public UsuariosController(IUsuariosRepository repo, IAsistenciaRepository auditoria,
            ProtectorIngreso protector, IWebHostEnvironment entorno, ILogger<UsuariosController> logger)
        {
            _repo = repo;
            _auditoria = auditoria;
            _protector = protector;
            _entorno = entorno;
            _logger = logger;
        }

        [AllowAnonymous]
        public IActionResult Login() => View(new LoginViewModel());

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel vm)
        {
            if (!ModelState.IsValid) return View(vm);

            var nombre = vm.NombreUsuario.Trim();
            var equipo = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocido";
            if (!_protector.RegistrarIntento(nombre, equipo, out var espera))
            {
                var minutos = Math.Max(1, (int)Math.Ceiling(espera.TotalMinutes));
                ModelState.AddModelError(string.Empty, $"Demasiados intentos fallidos. Esperá {minutos} minuto(s) y volvé a probar.");
                return View(vm);
            }

            Usuario? usuario;
            bool claveCorrecta;
            try
            {
                usuario = await _repo.ObtenerPorNombreUsuarioAsync(nombre);
                claveCorrecta = usuario != null && usuario.Activo && await VerificarPasswordAsync(usuario, vm.Password);
            }
            catch (SqlException ex)
            {
                _protector.Descartar(nombre, equipo);
                _logger.LogError(ex, "No se pudo conectar con la base de datos al ingresar");
                // El detalle técnico solo se muestra mientras se desarrolla, nunca en la página publicada
                var detalle = _entorno.IsDevelopment() ? " Detalle: " + ex.Message : "";
                ModelState.AddModelError(string.Empty, "No se pudo conectar con la base de datos. Verifique que SQL Server esté encendido y que exista la base indicada en appsettings.json." + detalle);
                return View(vm);
            }

            if (usuario == null || !claveCorrecta)
            {
                _logger.LogWarning("Ingreso fallido del usuario {Usuario} desde {Equipo}", nombre, equipo);
                ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
                return View(vm);
            }

            _protector.IngresoCorrecto(nombre, equipo);
            await _repo.ActualizarUltimoAccesoAsync(usuario.Id);

            var debeCambiarClave = vm.Password == SeguridadIngreso.ClaveInicial;
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                SeguridadIngreso.CrearPrincipal(usuario, debeCambiarClave),
                new AuthenticationProperties { IsPersistent = vm.Recordarme });

            return debeCambiarClave ? RedirectToAction(nameof(CambiarPassword)) : RedirectToAction("Index", "Home");
        }

        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        [AllowAnonymous]
        public IActionResult AccesoDenegado() => View();

        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Index()
        {
            ViewBag.Roles = await _repo.ObtenerRolesAsync();
            var usuarios = await _repo.ObtenerTodosAsync();
            ViewBag.ConClaveInicial = usuarios.Where(u => u.Activo && SeguridadIngreso.UsaClaveInicial(u)).Select(u => u.Id).ToHashSet();
            return View(usuarios);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Crear(string nombreCompleto, string nombreUsuario, string email, string password, int rolId)
        {
            try
            {
                if (rolId <= 0)
                    throw new InvalidOperationException("Elegí un rol.");
                ValidarPasswordNueva(password);
                var id = await _repo.CrearAsync(new Usuario
                {
                    NombreCompleto = nombreCompleto.Trim(),
                    NombreUsuario = nombreUsuario.Trim(),
                    Email = email.Trim(),
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                    RolId = rolId
                });
                await AuditarAsync("Alta", id, $"Alta de usuario {nombreUsuario}");
                TempData["Exito"] = "Usuario creado correctamente.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Editar(int id)
        {
            var usuario = await _repo.ObtenerPorIdAsync(id);
            if (usuario == null) return NotFound();
            var vm = new UsuarioEditarViewModel
            {
                Id = usuario.Id, NombreCompleto = usuario.NombreCompleto, Email = usuario.Email, RolId = usuario.RolId
            };
            await CompletarAsync(vm, usuario);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Editar(UsuarioEditarViewModel vm)
        {
            var usuario = await _repo.ObtenerPorIdAsync(vm.Id);
            if (usuario == null) return NotFound();
            var esPropio = usuario.Id == ObtenerUsuarioActualId();
            if (ModelState.IsValid)
            {
                try
                {
                    // Nadie puede cambiarse el rol a sí mismo: así siempre queda un administrador
                    var rolElegido = esPropio ? usuario.RolId : vm.RolId;
                    var rol = (await _repo.ObtenerRolesAsync()).FirstOrDefault(r => r.Id == rolElegido)
                        ?? throw new InvalidOperationException("Elegí un rol válido.");
                    var rolAnterior = usuario.RolNombre;

                    usuario.NombreCompleto = vm.NombreCompleto.Trim();
                    usuario.Email = vm.Email.Trim();
                    usuario.RolId = rol.Id;
                    usuario.RolNombre = rol.Nombre;
                    await _repo.ActualizarAsync(usuario);

                    var detalle = $"Actualización del usuario {usuario.NombreUsuario}";
                    if (rolAnterior != rol.Nombre) detalle += $" (rol {rolAnterior} → {rol.Nombre})";
                    await AuditarAsync("Modificación", usuario.Id, detalle);

                    // Se renueva la sesión propia para que se vea el nombre nuevo
                    if (esPropio)
                    {
                        var sesion = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        await HttpContext.SignInAsync(
                            CookieAuthenticationDefaults.AuthenticationScheme,
                            SeguridadIngreso.CrearPrincipal(usuario, false),
                            new AuthenticationProperties { IsPersistent = sesion.Properties?.IsPersistent ?? false });
                    }
                    TempData["Exito"] = $"Usuario {usuario.NombreUsuario} actualizado.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                }
            }
            await CompletarAsync(vm, usuario);
            return View(vm);
        }

        private async Task CompletarAsync(UsuarioEditarViewModel vm, Usuario usuario)
        {
            vm.NombreUsuario = usuario.NombreUsuario;
            vm.EsPropio = usuario.Id == ObtenerUsuarioActualId();
            vm.Roles = await _repo.ObtenerRolesAsync();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> RestablecerPassword(int id, string passwordNueva)
        {
            try
            {
                ValidarPasswordNueva(passwordNueva);
                await _repo.ActualizarPasswordHashAsync(id, BCrypt.Net.BCrypt.HashPassword(passwordNueva));
                await AuditarAsync("Contraseña", id, "Contraseña restablecida por un administrador");
                TempData["Exito"] = "Contraseña actualizada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> CambiarEstado(int id, bool activo)
        {
            try
            {
                if (id == ObtenerUsuarioActualId())
                    throw new InvalidOperationException("No puede desactivar su propio usuario.");
                await _repo.ActualizarEstadoAsync(id, activo);
                await AuditarAsync(activo ? "Activación" : "Desactivación", id, "Cambio de estado de usuario");
                TempData["Exito"] = activo ? "Usuario activado." : "Usuario desactivado.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = MensajesError.Obtener(ex);
            }
            return RedirectToAction(nameof(Index));
        }

        [Authorize]
        public IActionResult CambiarPassword() => View(new CambiarPasswordViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> CambiarPassword(CambiarPasswordViewModel vm)
        {
            if (!ModelState.IsValid) return View(vm);
            try
            {
                var usuario = await _repo.ObtenerPorNombreUsuarioAsync(User.FindFirst("Usuario")?.Value ?? string.Empty);
                if (usuario == null || !await VerificarPasswordAsync(usuario, vm.PasswordActual))
                {
                    ModelState.AddModelError(string.Empty, "La contraseña actual no es correcta.");
                    return View(vm);
                }
                ValidarPasswordNueva(vm.PasswordNueva);
                if (vm.PasswordNueva == vm.PasswordActual)
                    throw new InvalidOperationException("La contraseña nueva tiene que ser distinta de la actual.");

                usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(vm.PasswordNueva);
                await _repo.ActualizarPasswordHashAsync(usuario.Id, usuario.PasswordHash);
                await AuditarAsync("Contraseña", usuario.Id, "Cambio de contraseña propia");

                // Se renueva esta sesión; las abiertas en otros equipos dejan de valer
                var sesion = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    SeguridadIngreso.CrearPrincipal(usuario, false),
                    new AuthenticationProperties { IsPersistent = sesion.Properties?.IsPersistent ?? false });
                TempData["Exito"] = "Contraseña cambiada. Úsela la próxima vez que ingrese.";
                return RedirectToAction("Index", "Home");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, MensajesError.Obtener(ex));
                return View(vm);
            }
        }

        private async Task<bool> VerificarPasswordAsync(Usuario usuario, string password)
        {
            // Los scripts SQL dejan un hash provisorio: en el primer ingreso se reemplaza por uno real
            if (usuario.PasswordHash == SeguridadIngreso.HashProvisorio)
            {
                if (password != SeguridadIngreso.ClaveInicial) return false;
                usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
                await _repo.ActualizarPasswordHashAsync(usuario.Id, usuario.PasswordHash);
                return true;
            }
            try
            {
                return BCrypt.Net.BCrypt.Verify(password, usuario.PasswordHash);
            }
            catch
            {
                return false;
            }
        }

        private static void ValidarPasswordNueva(string? password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
                throw new InvalidOperationException("La contraseña debe tener al menos 8 caracteres.");
            if (password.Equals(SeguridadIngreso.ClaveInicial, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Esa es la contraseña inicial del sistema. Elegí otra.");
        }

        private Task AuditarAsync(string accion, int usuarioAfectadoId, string detalle)
            => _auditoria.RegistrarAuditoriaAsync(ObtenerUsuarioActualId(), "Usuarios", accion, "Usuario", usuarioAfectadoId, detalle);

        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Auditoria()
        {
            var logs = await _repo.ObtenerAuditoriaAsync(150);
            return View(logs);
        }
    }
}