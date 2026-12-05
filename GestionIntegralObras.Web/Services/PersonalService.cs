using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;

namespace GestionIntegralObras.Web.Services
{
    public class PersonalService : IPersonalService
    {
        private readonly IPersonalRepository _repo;
        private readonly IAsistenciaRepository _auditoriaRepo;

        public PersonalService(IPersonalRepository repo, IAsistenciaRepository auditoriaRepo)
        {
            _repo = repo;
            _auditoriaRepo = auditoriaRepo;
        }

        public Task<List<Trabajador>> ListarAsync(string? busqueda = null, string? sector = null, string? puesto = null, string? estado = null)
            => _repo.ObtenerTodosAsync(busqueda, sector, puesto, estado);

        public Task<Trabajador?> ObtenerPorIdAsync(int id) => _repo.ObtenerPorIdAsync(id);

        public async Task<int> CrearAsync(Trabajador trabajador, int usuarioId)
        {
            var id = await _repo.CrearAsync(trabajador);
            await _auditoriaRepo.RegistrarAuditoriaAsync(usuarioId, "Personal", "Alta", "Trabajador", id, $"Alta de trabajador {trabajador.NombreCompleto} (Legajo {trabajador.Legajo})");
            return id;
        }

        public async Task ActualizarAsync(Trabajador trabajador, int usuarioId)
        {
            await _repo.ActualizarAsync(trabajador);
            await _auditoriaRepo.RegistrarAuditoriaAsync(usuarioId, "Personal", "Modificación", "Trabajador", trabajador.Id, $"Actualización de datos de {trabajador.NombreCompleto}");
        }

        public async Task DarDeBajaAsync(int id, string motivo, int usuarioId)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new InvalidOperationException("El motivo de baja administrativa es obligatorio.");
            await _repo.DarDeBajaAsync(id, motivo);
            await _auditoriaRepo.RegistrarAuditoriaAsync(usuarioId, "Personal", "Baja", "Trabajador", id, $"Baja administrativa. Motivo: {motivo}");
        }

        public Task<List<string>> ObtenerSectoresAsync() => _repo.ObtenerSectoresAsync();
        public Task<List<string>> ObtenerPuestosAsync() => _repo.ObtenerPuestosAsync();
    }
}
