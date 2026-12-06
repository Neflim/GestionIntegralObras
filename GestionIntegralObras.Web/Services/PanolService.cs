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

        public Task<string> ProximoCodigoAsync() => _repo.ProximoCodigoAsync();

        public async Task<int> CrearHerramientaAsync(Herramienta h, int usuarioId)
        {
            Validar(h);
            // Una herramienta nueva está toda en el pañol
            h.CantidadDisponible = h.CantidadTotal;
            var id = await _repo.CrearAsync(h);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Pañol", "Alta", "Herramienta", id, $"Alta de herramienta {h.Codigo} - {h.Nombre}");
            return id;
        }

        public async Task ActualizarHerramientaAsync(Herramienta h, int usuarioId)
        {
            Validar(h);
            var actual = await _repo.ObtenerPorIdAsync(h.Id)
                ?? throw new InvalidOperationException("La herramienta no existe.");
            h.Codigo = actual.Codigo;
            await _repo.ActualizarAsync(h);

            var cambios = new List<string>();
            if (h.CantidadTotal != actual.CantidadTotal) cambios.Add($"total {actual.CantidadTotal} → {h.CantidadTotal}");
            if (h.Estado != actual.Estado) cambios.Add($"estado {actual.Estado} → {h.Estado}");
            var detalle = $"Actualización de herramienta {h.Codigo}" + (cambios.Count > 0 ? $" ({string.Join(", ", cambios)})" : "");
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Pañol", "Modificación", "Herramienta", h.Id, detalle);
        }

        public async Task RegistrarReparacionAsync(int id, int cantidad, bool descartar, int usuarioId)
        {
            if (cantidad <= 0)
                throw new InvalidOperationException("La cantidad debe ser mayor que cero.");
            await _repo.RegistrarReparacionAsync(id, cantidad, descartar);
            var accion = descartar ? "Descarte" : "Reparación";
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Pañol", accion, "Herramienta", id, $"{accion} de {cantidad} unidad(es) dañada(s)");
        }

        private static void Validar(Herramienta h)
        {
            if (h.Estado is not ("Operativa" or "Mantenimiento" or "Baja"))
                throw new InvalidOperationException("Estado de herramienta no válido.");
            if (h.CantidadTotal < 0)
                throw new InvalidOperationException("La cantidad total no puede ser negativa.");
        }

        public Task<List<CategoriaHerramienta>> ListarCategoriasAsync(bool soloActivas = false) => _repo.ObtenerCategoriasAsync(soloActivas);
        public Task<int> CrearCategoriaAsync(CategoriaHerramienta c) => _repo.CrearCategoriaAsync(c);
        public Task CambiarEstadoCategoriaAsync(int id, bool activa) => _repo.CambiarEstadoCategoriaAsync(id, activa);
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
