using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Models.UnidadesMedida;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;

namespace GestionIntegralObras.Web.Services
{
    public class MaterialesService : IMaterialesService
    {
        private readonly IMaterialesRepository _matRepo;
        private readonly IMovimientosMaterialesRepository _movRepo;
        private readonly IAsistenciaRepository _auditoria;

        public MaterialesService(IMaterialesRepository matRepo, IMovimientosMaterialesRepository movRepo, IAsistenciaRepository auditoria)
        {
            _matRepo = matRepo;
            _movRepo = movRepo;
            _auditoria = auditoria;
        }

        public Task<List<Material>> ListarMaterialesAsync(string? busqueda = null, int? categoriaId = null, string? disponibilidad = null)
            => _matRepo.ObtenerTodosAsync(busqueda, categoriaId, disponibilidad);

        public Task<Material?> ObtenerMaterialAsync(int id) => _matRepo.ObtenerPorIdAsync(id);

        public Task<string> ProximoCodigoAsync() => _matRepo.ProximoCodigoAsync();

        public Task<bool> TieneMovimientosAsync(int materialId) => _matRepo.TieneMovimientosAsync(materialId);

        public async Task<int> CrearMaterialAsync(Material m, int usuarioId)
        {
            await ValidarDecimalesAsync(m.UnidadMedidaId, m.StockActual, m.StockMinimo);
            var id = await _matRepo.CrearAsync(m);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Materiales", "Alta", "Material", id, $"Alta de material {m.Codigo} - {m.Nombre}");
            return id;
        }

        public async Task ActualizarMaterialAsync(Material m, int usuarioId)
        {
            var actual = await _matRepo.ObtenerPorIdAsync(m.Id)
                ?? throw new InvalidOperationException("El material no existe.");
            if (m.Estado is not ("Activo" or "Inactivo"))
                throw new InvalidOperationException("Estado de material no válido.");

            var cambiaUnidad = m.UnidadMedidaId != actual.UnidadMedidaId;
            if (cambiaUnidad && await _matRepo.TieneMovimientosAsync(m.Id))
                throw new InvalidOperationException("No se puede cambiar la unidad de medida porque el material ya tiene movimientos.");
            if (cambiaUnidad)
                await ValidarDecimalesAsync(m.UnidadMedidaId, actual.StockActual, m.StockMinimo);
            else
                await ValidarDecimalesAsync(m.UnidadMedidaId, m.StockMinimo);

            m.Codigo = actual.Codigo;
            await _matRepo.ActualizarAsync(m);

            var cambio = m.Estado == actual.Estado ? "" : m.Estado == "Inactivo" ? " (dado de baja)" : " (reactivado)";
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Materiales", "Modificación", "Material", m.Id, $"Actualización de material {m.Codigo} - {m.Nombre}{cambio}");
        }

        private async Task ValidarDecimalesAsync(int unidadId, params decimal[] cantidades)
        {
            var unidad = (await _matRepo.ObtenerUnidadesMedidaAsync()).FirstOrDefault(u => u.Id == unidadId);
            if (unidad is { PermiteDecimales: false } && cantidades.Any(c => c % 1 != 0))
                throw new InvalidOperationException($"La unidad {unidad.Nombre} no permite cantidades con decimales.");
        }

        public Task<List<CategoriaMaterial>> ListarCategoriasAsync(bool soloActivas = false) => _matRepo.ObtenerCategoriasAsync(soloActivas);
        public Task<int> CrearCategoriaAsync(CategoriaMaterial c) => _matRepo.CrearCategoriaAsync(c);
        public Task ActualizarCategoriaAsync(CategoriaMaterial c) => _matRepo.ActualizarCategoriaAsync(c);
        public Task CambiarEstadoCategoriaAsync(int id, bool activa) => _matRepo.CambiarEstadoCategoriaAsync(id, activa);
        public Task<List<UnidadMedida>> ListarUnidadesAsync() => _matRepo.ObtenerUnidadesMedidaAsync();

        public Task<List<MovimientoMaterial>> ListarMovimientosAsync(DateTime? desde = null, DateTime? hasta = null, int? materialId = null, int? obraId = null, string? tipo = null)
            => _movRepo.ObtenerHistorialAsync(desde, hasta, materialId, obraId, tipo);

        public async Task<int> RegistrarMovimientoAsync(MovimientoMaterial mv)
        {
            if (mv.Cantidad <= 0)
                throw new InvalidOperationException("La cantidad debe ser mayor a cero.");

            if ((mv.TipoMovimiento == "AjustePositivo" || mv.TipoMovimiento == "AjusteNegativo") && string.IsNullOrWhiteSpace(mv.MotivoAjuste))
                throw new InvalidOperationException("El motivo de ajuste es obligatorio para movimientos de ajuste de inventario.");

            int id = await _movRepo.RegistrarMovimientoTransaccionalAsync(mv);
            await _auditoria.RegistrarAuditoriaAsync(mv.UsuarioResponsableId, "Materiales", mv.TipoMovimiento, "MovimientoMaterial", id, $"Movimiento {mv.TipoMovimiento} Material ID {mv.MaterialId} Cant: {mv.Cantidad}");
            return id;
        }
    }
}
