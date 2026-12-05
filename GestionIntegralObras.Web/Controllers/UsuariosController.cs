using System.Security.Claims;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Repositories.Interfaces;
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
        private const string HashProvisorio = "$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6";

        private readonly IUsuariosRepository _repo;
        private readonly IAsistenciaRepository _auditoria;

        public UsuariosController(IUsuariosRepository repo, IAsistenciaRepository auditoria)
        {
            _repo = repo;
            _auditoria = auditoria;
        }

        [AllowAnonymous]
        public IActionResult Login() => View(new LoginViewModel());

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel vm)
        {
            if (!ModelState.IsValid) return View(vm);

            Usuario? usuario;
            try
            {
                usuario = await _repo.ObtenerPorNombreUsuarioAsync(vm.NombreUsuario.Trim());
            }
            catch (SqlException ex)
            {
                ModelState.AddModelError(string.Empty, "No se pudo conectar con la base de datos. Verifique que SQL Server esté encendido y que exista la base indicada en appsettings.json. Detalle: " + ex.Message);
                return View(vm);
            }

            if (usuario == null || !usuario.Activo || !await VerificarPasswordAsync(usuario, vm.Password))
            {
                ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
                return View(vm);
            }

            await _repo.ActualizarUltimoAccesoAsync(usuario.Id);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new(ClaimTypes.Name, usuario.NombreCompleto),
                new(ClaimTypes.Role, usuario.RolNombre),
                new("Usuario", usuario.NombreUsuario)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = vm.Recordarme });

            return RedirectToAction("Index", "Home");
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
            return View(usuarios);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Crear(string nombreCompleto, string nombreUsuario, string email, string password, int rolId)
        {
            try
            {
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
                await _repo.ActualizarPasswordHashAsync(usuario.Id, BCrypt.Net.BCrypt.HashPassword(vm.PasswordNueva));
                await AuditarAsync("Contraseña", usuario.Id, "Cambio de contraseña propia");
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
            if (usuario.PasswordHash == HashProvisorio)
            {
                if (password != "Admin123!") return false;
                await _repo.ActualizarPasswordHashAsync(usuario.Id, BCrypt.Net.BCrypt.HashPassword(password));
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