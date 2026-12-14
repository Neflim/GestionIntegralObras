using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Obras;
using GestionIntegralObras.Web.Helpers;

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
                .Where(m => m.TipoMovimiento is "Salida" or "Devolucion")
                .GroupBy(m => new { m.MaterialCodigo, m.MaterialNombre, m.UnidadAbreviatura })
                .Select(g => new ConsumoMaterialResumen
                {
                    MaterialCodigo = g.Key.MaterialCodigo,
                    MaterialNombre = g.Key.MaterialNombre,
                    Unidad = g.Key.UnidadAbreviatura,
                    Salida = g.Where(x => x.TipoMovimiento == "Salida").Sum(x => x.Cantidad),
                    Devuelto = g.Where(x => x.TipoMovimiento == "Devolucion").Sum(x => x.Cantidad)
                })
                .OrderBy(c => c.MaterialCodigo)
                .ToList();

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

        public Task<string> ProximoCodigoAsync(DateTime fechaInicio) => _obrasRepo.ProximoCodigoAsync(fechaInicio);

        public async Task<int> CrearAsync(Obra obra, int usuarioId)
        {
            Validar(obra);
            var id = await _obrasRepo.CrearAsync(obra);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Obras", "Alta", "Obra", id, $"Alta de obra {obra.CodigoObra} - {obra.Nombre}");
            return id;
        }

        public async Task ActualizarAsync(Obra obra, int usuarioId)
        {
            var actual = await _obrasRepo.ObtenerPorIdAsync(obra.Id)
                ?? throw new InvalidOperationException("La obra no existe.");
            obra.CodigoObra = actual.CodigoObra;

            // Una obra en curso o pausada no tiene fecha de fin; al finalizarla sin fecha se toma la de hoy
            if (obra.Estado is "Activa" or "Pausada") obra.FechaFinalizacion = null;
            else if (obra.Estado == "Finalizada") obra.FechaFinalizacion ??= Reloj.Hoy;
            Validar(obra);

            await _obrasRepo.ActualizarAsync(obra);
            var cambio = obra.Estado == actual.Estado ? "" : $" ({actual.Estado} → {obra.Estado})";
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Obras", "Modificación", "Obra", obra.Id, $"Actualización de obra {obra.CodigoObra}{cambio}");
        }

        private static void Validar(Obra obra)
        {
            if (obra.Estado is not ("Activa" or "Pausada" or "Finalizada" or "Cancelada"))
                throw new InvalidOperationException("Estado de obra no válido.");
            if (obra.FechaInicio.Year < 2000 || obra.FechaInicio.Year > 2100)
                throw new InvalidOperationException("Revisá el año de la fecha de inicio.");
            if (obra.FechaFinalizacion.HasValue && obra.FechaFinalizacion.Value.Date < obra.FechaInicio.Date)
                throw new InvalidOperationException("La fecha de finalización no puede ser anterior a la de inicio.");
        }

        public async Task FinalizarAsync(int id, DateTime fechaFinalizacion, int usuarioId)
        {
            var obra = await _obrasRepo.ObtenerPorIdAsync(id)
                ?? throw new InvalidOperationException("La obra no existe.");
            if (obra.FechaInicio.Date > fechaFinalizacion.Date)
                throw new InvalidOperationException($"La obra figura con inicio el {obra.FechaInicio:dd/MM/yyyy}. Corregí esa fecha antes de finalizarla.");

            await _obrasRepo.FinalizarObraAsync(id, fechaFinalizacion);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Obras", "Finalización", "Obra", id, $"Obra finalizada con fecha {fechaFinalizacion:dd/MM/yyyy}");
        }
    }
}
