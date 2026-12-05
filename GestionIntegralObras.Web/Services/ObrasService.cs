using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Obras;

namespace GestionIntegralObras.Web.Services
{
    public class ObrasService : IObrasService
    {
        private readonly IObrasRepository _obrasRepo;
        private readonly IMovimientosMaterialesRepository _movRepo;
        private readonly IHerramientasRepository _herrRepo;
        private readonly IAsistenciaRepository _auditoria;

        public ObrasService(IObrasRepository obrasRepo, IMovimientosMaterialesRepository movRepo, IHerramientasRepository herrRepo, IAsistenciaRepository auditoria)
        {
            _obrasRepo = obrasRepo;
            _movRepo = movRepo;
            _herrRepo = herrRepo;
            _auditoria = auditoria;
        }

        public Task<List<Obra>> ListarAsync(string? estado = null) => _obrasRepo.ObtenerTodasAsync(estado);
        public Task<Obra?> ObtenerPorIdAsync(int id) => _obrasRepo.ObtenerPorIdAsync(id);

        public async Task<ObraDetalleViewModel?> ObtenerDetalleCompletoAsync(int id)
        {
            var obra = await _obrasRepo.ObtenerPorIdAsync(id);
            if (obra == null) return null;

            var movimientos = await _movRepo.ObtenerHistorialAsync(obraId: id);
            var herramientas = await _herrRepo.ObtenerEntregasAsync(obraId: id);

            var resumen = movimientos
                .Where(m => m.TipoMovimiento == "Salida")
                .GroupBy(m => new { m.MaterialCodigo, m.MaterialNombre, m.UnidadAbreviatura })
                .Select(g => new ConsumoMaterialResumen
                {
                    MaterialCodigo = g.Key.MaterialCodigo,
                    MaterialNombre = g.Key.MaterialNombre,
                    Unidad = g.Key.UnidadAbreviatura,
                    TotalConsumido = g.Sum(x => x.Cantidad)
                }).ToList();

            var trabajadores = movimientos.Where(m => !string.IsNullOrWhiteSpace(m.TrabajadorNombre) && m.TrabajadorNombre != "-")
                .Select(m => m.TrabajadorNombre!)
                .Union(herramientas.Select(h => h.TrabajadorNombre))
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            return new ObraDetalleViewModel
            {
                Obra = obra,
                MovimientosMateriales = movimientos,
                HerramientasAsignadas = herramientas,
                ResumenConsumo = resumen,
                TrabajadoresRelacionados = trabajadores
            };
        }

        public async Task<int> CrearAsync(Obra obra, int usuarioId)
        {
            var id = await _obrasRepo.CrearAsync(obra);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Obras", "Alta", "Obra", id, $"Alta de obra {obra.CodigoObra} - {obra.Nombre}");
            return id;
        }

        public async Task ActualizarAsync(Obra obra, int usuarioId)
        {
            await _obrasRepo.ActualizarAsync(obra);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Obras", "Modificación", "Obra", obra.Id, $"Actualización de obra {obra.CodigoObra}");
        }

        public async Task FinalizarAsync(int id, DateTime fechaFinalizacion, int usuarioId)
        {
            await _obrasRepo.FinalizarObraAsync(id, fechaFinalizacion);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Obras", "Finalización", "Obra", id, $"Obra finalizada con fecha {fechaFinalizacion:dd/MM/yyyy}");
        }
    }
}
