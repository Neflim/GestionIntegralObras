using GestionIntegralObras.Web.Models.Asistencia;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.Helpers;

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
                HoraEntrada = trabajo ? horaEntrada ?? Reloj.HoraActual : null,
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
            if (fecha.Date > Reloj.Hoy)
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

        public Task<Asistencia?> ObtenerAsync(int id) => _repo.ObtenerPorIdAsync(id);

        public async Task ModificarAsync(int id, string estado, TimeSpan? horaEntrada, TimeSpan? horaSalida, string? observaciones, int usuarioId, string motivo)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new InvalidOperationException("Escribí el motivo de la corrección.");
            if (!Estados.Contains(estado))
                throw new InvalidOperationException("Estado de asistencia no válido.");

            var registro = await _repo.ObtenerPorIdAsync(id)
                ?? throw new InvalidOperationException("Registro de asistencia no encontrado.");
            var antes = Describir(registro);

            var trabajo = estado == "Presente" || estado == "Tardanza";
            if (trabajo && !horaEntrada.HasValue)
                throw new InvalidOperationException("Ingresá la hora de entrada.");
            if (trabajo && horaSalida.HasValue && horaSalida.Value < horaEntrada!.Value)
                throw new InvalidOperationException("La hora de salida no puede ser anterior a la hora de entrada.");

            registro.Estado = estado;
            registro.HoraEntrada = trabajo ? horaEntrada : null;
            registro.HoraSalida = trabajo ? horaSalida : null;
            registro.Observaciones = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim();

            await _repo.ActualizarAsync(registro, usuarioId);
            await _repo.RegistrarAuditoriaAsync(usuarioId, "Asistencia", "Modificación", "Asistencia", id,
                Recortar($"{registro.TrabajadorNombre}, {registro.Fecha:dd/MM/yyyy}. Antes: {antes}. Ahora: {Describir(registro)}. Motivo: {motivo.Trim()}"));
        }

        public async Task<int> EliminarAsync(List<int> ids, int usuarioId, string motivo)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new InvalidOperationException("Escribí el motivo para borrar.");
            if (ids.Count == 0)
                throw new InvalidOperationException("Marcá al menos un registro para borrar.");

            var borrados = 0;
            foreach (var id in ids.Distinct())
            {
                var registro = await _repo.ObtenerPorIdAsync(id);
                if (registro == null) continue;
                await _repo.EliminarAsync(id);
                // La auditoría guarda lo que tenía el registro, porque después ya no existe
                await _repo.RegistrarAuditoriaAsync(usuarioId, "Asistencia", "Eliminación", "Asistencia", id,
                    Recortar($"{registro.TrabajadorNombre}, {registro.Fecha:dd/MM/yyyy}. Tenía: {Describir(registro)}. Motivo: {motivo.Trim()}"));
                borrados++;
            }
            return borrados;
        }

        private static string Describir(Asistencia a)
        {
            var texto = a.Estado;
            if (a.HoraEntrada.HasValue) texto += $", entrada {a.HoraEntrada.Value.ToString(@"hh\:mm")}";
            if (a.HoraSalida.HasValue) texto += $", salida {a.HoraSalida.Value.ToString(@"hh\:mm")}";
            return texto;
        }

        private static string Recortar(string texto) => texto.Length <= 1000 ? texto : texto[..1000];
    }
}
