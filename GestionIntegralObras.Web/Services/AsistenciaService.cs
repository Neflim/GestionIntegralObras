using GestionIntegralObras.Web.Models.Asistencia;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;

namespace GestionIntegralObras.Web.Services
{
    public class AsistenciaService : IAsistenciaService
    {
        private static readonly string[] Estados = { "Presente", "Tardanza", "Ausente", "Justificado" };

        private readonly IAsistenciaRepository _repo;

        public AsistenciaService(IAsistenciaRepository repo)
        {
            _repo = repo;
        }

        public Task<List<Asistencia>> ConsultarAsync(DateTime desde, DateTime hasta, int? trabajadorId = null, string? sector = null)
            => _repo.ObtenerPorFiltroAsync(desde, hasta, trabajadorId, sector);

        public async Task RegistrarEntradaAsync(int trabajadorId, DateTime fecha, TimeSpan? horaEntrada, string estado, int usuarioId, string? observaciones)
        {
            if (!Estados.Contains(estado))
                throw new InvalidOperationException("Estado de asistencia no válido.");
            ValidarFecha(fecha);

            var existente = await _repo.ObtenerPorTrabajadorYFechaAsync(trabajadorId, fecha);
            if (existente != null)
                throw new InvalidOperationException("Ya existe un registro de asistencia para este trabajador en la fecha seleccionada.");

            // Quien está ausente o justificado no tiene hora de entrada
            var trabajo = estado == "Presente" || estado == "Tardanza";
            var nueva = new Asistencia
            {
                TrabajadorId = trabajadorId,
                Fecha = fecha.Date,
                HoraEntrada = trabajo ? horaEntrada ?? DateTime.Now.TimeOfDay : null,
                Estado = estado,
                UsuarioResponsableId = usuarioId,
                Observaciones = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim()
            };

            int id = await _repo.RegistrarEntradaAsync(nueva);
            var detalle = nueva.HoraEntrada.HasValue ? $"{estado}, entrada a las {nueva.HoraEntrada.Value.ToString(@"hh\:mm")}" : estado;
            await _repo.RegistrarAuditoriaAsync(usuarioId, "Asistencia", "Registro", "Asistencia", id, detalle);
        }

        public async Task<int> RegistrarPresentesFaltantesAsync(DateTime fecha, TimeSpan horaEntrada, int usuarioId)
        {
            ValidarFecha(fecha);
            var cantidad = await _repo.RegistrarPresentesFaltantesAsync(fecha, horaEntrada, usuarioId);
            await _repo.RegistrarAuditoriaAsync(usuarioId, "Asistencia", "Registro masivo", "Asistencia", null, $"{cantidad} presentes el {fecha:dd/MM/yyyy}");
            return cantidad;
        }

        private static void ValidarFecha(DateTime fecha)
        {
            if (fecha.Date > DateTime.Today)
                throw new InvalidOperationException("No se puede cargar asistencia en una fecha futura.");
        }

        public async Task RegistrarSalidaAsync(int asistenciaId, TimeSpan horaSalida, int usuarioId, string? observaciones)
        {
            var existente = await _repo.ObtenerPorIdAsync(asistenciaId)
                ?? throw new InvalidOperationException("Registro de asistencia no encontrado.");

            if (existente.Estado != "Presente" && existente.Estado != "Tardanza")
                throw new InvalidOperationException("Solo se puede marcar la salida de quien estuvo presente.");

            if (existente.HoraSalida.HasValue)
                throw new InvalidOperationException("La salida ya fue registrada para esta jornada.");

            if (existente.HoraEntrada.HasValue && horaSalida < existente.HoraEntrada.Value)
                throw new InvalidOperationException("La hora de salida no puede ser anterior a la hora de entrada.");

            await _repo.RegistrarSalidaAsync(asistenciaId, horaSalida, usuarioId, observaciones);
            await _repo.RegistrarAuditoriaAsync(usuarioId, "Asistencia", "Salida", "Asistencia", asistenciaId, $"Registro de salida a las {horaSalida.ToString(@"hh\:mm")}");
        }

        public async Task ModificarAsistenciaAsync(Asistencia asistencia, int usuarioId, string motivoModificacion)
        {
            if (string.IsNullOrWhiteSpace(motivoModificacion))
                throw new InvalidOperationException("Debe indicar un motivo para modificar una asistencia.");

            await _repo.ActualizarAsync(asistencia, usuarioId);
            await _repo.RegistrarAuditoriaAsync(usuarioId, "Asistencia", "Modificación", "Asistencia", asistencia.Id, $"Modificación autorizada: {motivoModificacion}");
        }
    }
}
