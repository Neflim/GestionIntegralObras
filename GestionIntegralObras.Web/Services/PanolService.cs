using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;

namespace GestionIntegralObras.Web.Services
{
    public class PanolService : IPanolService
    {
        private readonly IHerramientasRepository _repo;
        private readonly IAsistenciaRepository _auditoria;

        public PanolService(IHerramientasRepository repo, IAsistenciaRepository auditoria)
        {
            _repo = repo;
            _auditoria = auditoria;
        }

        public Task<List<Herramienta>> ListarHerramientasAsync(string? busqueda = null, int? categoriaId = null)
            => _repo.ObtenerTodasAsync(busqueda, categoriaId);

        public Task<Herramienta?> ObtenerHerramientaAsync(int id) => _repo.ObtenerPorIdAsync(id);

        public async Task<int> CrearHerramientaAsync(Herramienta h, int usuarioId)
        {
            if (h.CantidadDisponible > h.CantidadTotal)
                throw new InvalidOperationException("La cantidad disponible no puede superar la cantidad total.");
            var id = await _repo.CrearAsync(h);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Pañol", "Alta", "Herramienta", id, $"Alta de herramienta {h.Codigo} - {h.Nombre}");
            return id;
        }

        public async Task ActualizarHerramientaAsync(Herramienta h, int usuarioId)
        {
            if (h.CantidadDisponible > h.CantidadTotal)
                throw new InvalidOperationException("La cantidad disponible no puede superar la cantidad total.");
            await _repo.ActualizarAsync(h);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Pañol", "Modificación", "Herramienta", h.Id, $"Actualización de herramienta {h.Codigo}");
        }

        public Task<List<CategoriaHerramienta>> ListarCategoriasAsync() => _repo.ObtenerCategoriasAsync();
        public Task<int> CrearCategoriaAsync(CategoriaHerramienta c) => _repo.CrearCategoriaAsync(c);
        public Task<List<EntregaHerramienta>> ListarEntregasAsync(string? estado = null, int? obraId = null) => _repo.ObtenerEntregasAsync(estado, obraId);
        public Task<EntregaHerramienta?> ObtenerEntregaAsync(int id) => _repo.ObtenerEntregaPorIdAsync(id);

        public async Task<int> RegistrarEntregaAsync(EntregaHerramienta e)
        {
            if (e.Cantidad <= 0)
                throw new InvalidOperationException("La cantidad a entregar debe ser mayor que cero.");
            var id = await _repo.RegistrarEntregaTransaccionalAsync(e);
            await _auditoria.RegistrarAuditoriaAsync(e.UsuarioResponsableId, "Pañol", "Entrega", "EntregaHerramienta", id, $"Entrega de herramienta ID {e.HerramientaId} (Cant: {e.Cantidad})");
            return id;
        }

        public async Task RegistrarDevolucionAsync(DevolucionHerramienta d)
        {
            if (d.CantidadDevuelta <= 0)
                throw new InvalidOperationException("La cantidad devuelta debe ser mayor que cero.");
            if (d.EstadoDevolucion is not ("BuenEstado" or "Danada" or "Perdida"))
                throw new InvalidOperationException("Estado de devolución no válido.");
            await _repo.RegistrarDevolucionTransaccionalAsync(d);
            await _auditoria.RegistrarAuditoriaAsync(d.UsuarioResponsableId, "Pañol", "Devolución", "EntregaHerramienta", d.EntregaHerramientaId, $"Devolución Cant: {d.CantidadDevuelta}, Estado: {d.EstadoDevolucion}");
        }
    }
}
