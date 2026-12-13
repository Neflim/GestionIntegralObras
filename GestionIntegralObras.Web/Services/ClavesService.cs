using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Repositories.Interfaces;

namespace GestionIntegralObras.Web.Services
{
    /// <summary>
    /// Reglas de contraseñas compartidas por la web y la API del celular,
    /// para que las dos comprueben y validen exactamente igual.
    /// </summary>
    public class ClavesService
    {
        private readonly IUsuariosRepository _repo;

        public ClavesService(IUsuariosRepository repo)
        {
            _repo = repo;
        }

        public async Task<bool> VerificarAsync(Usuario usuario, string password)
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

        public static void ValidarNueva(string? password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
                throw new InvalidOperationException("La contraseña debe tener al menos 8 caracteres.");
            if (password.Equals(SeguridadIngreso.ClaveInicial, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Esa es la contraseña inicial del sistema. Elegí otra.");
        }
    }
}
