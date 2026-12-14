using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Viandas;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Services
{
    public class ViandasService : IViandasService
    {
        private static readonly string[] Estados = { "Pendiente", "Entregada", "NoCorresponde", "Incidencia" };

        private readonly IViandasRepository _repo;
        private readonly IAsistenciaRepository _auditoria;

        public ViandasService(IViandasRepository repo, IAsistenciaRepository auditoria)
        {
            _repo = repo;
            _auditoria = auditoria;
        }

        public async Task<ViandasJornadaViewModel> ObtenerJornadaAsync(DateTime fecha, string turno, int usuarioId, bool puedeEditar)
        {
            turno = ValidarTurno(turno);
            var vm = new ViandasJornadaViewModel { Fecha = fecha.Date, Turno = turno };
            vm.Jornada = await _repo.ObtenerJornadaAsync(fecha, turno);
            if (vm.Jornada == null) return vm;

            // Solo se agregan trabajadores nuevos a días abiertos de hoy en adelante
            if (puedeEditar && !vm.Jornada.Cerrada && fecha.Date >= Reloj.Hoy)
                await _repo.AgregarTrabajadoresFaltantesAsync(vm.Jornada.Id, usuarioId);

            vm.Entregas = await _repo.ObtenerEntregasJornadaAsync(vm.Jornada.Id);
            return vm;
        }

        public async Task IniciarJornadaAsync(DateTime fecha, string turno, int usuarioId)
        {
            turno = ValidarTurno(turno);
            await _repo.IniciarJornadaAsync(fecha, turno, usuarioId);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Viandas", "Inicio", "ViandasJornada", null, $"Inicio de control {turno} {fecha:dd/MM/yyyy}");
        }

        public async Task RegistrarEntregaIndividualAsync(int entregaId, string estado, int usuarioId, string? observaciones, TimeSpan? hora = null)
        {
            if (!Estados.Contains(estado))
                throw new InvalidOperationException("Estado de vianda no válido.");
            if (estado == "Incidencia" && string.IsNullOrWhiteSpace(observaciones))
                throw new InvalidOperationException("Para reportar un problema, escriba en la nota qué pasó.");

            await _repo.ActualizarEntregaAsync(entregaId, estado, usuarioId, observaciones, hora);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Viandas", "Entrega", "EntregaVianda", entregaId, $"Estado actualizado a {estado}");
        }

        public async Task<int> MarcarPendientesComoEntregadasAsync(int jornadaId, int usuarioId, TimeSpan? hora = null)
        {
            var cantidad = await _repo.MarcarPendientesComoEntregadasAsync(jornadaId, usuarioId, hora);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Viandas", "Entrega masiva", "ViandasJornada", jornadaId, $"{cantidad} pendientes marcadas como entregadas");
            return cantidad;
        }

        public async Task GuardarRecibidasAsync(int jornadaId, int recibidas, int usuarioId, string? observaciones)
        {
            if (recibidas < 0 || recibidas > 10000)
                throw new InvalidOperationException("La cantidad de viandas recibidas debe estar entre 0 y 10000.");
            await _repo.ActualizarRecibidasAsync(jornadaId, recibidas, observaciones);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Viandas", "Control Cantidades", "ViandasJornada", jornadaId, $"Recibidas: {recibidas}");
        }

        public async Task CerrarJornadaAsync(int jornadaId, int usuarioId)
        {
            await _repo.CerrarJornadaAsync(jornadaId, usuarioId);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Viandas", "Cierre Diario", "ViandasJornada", jornadaId, "Cierre del día");
        }

        public async Task ReabrirJornadaAsync(int jornadaId, int usuarioId)
        {
            await _repo.ReabrirJornadaAsync(jornadaId);
            await _auditoria.RegistrarAuditoriaAsync(usuarioId, "Viandas", "Reapertura", "ViandasJornada", jornadaId, "Reapertura del día");
        }

        private static string ValidarTurno(string? turno)
            => ViandasJornadaViewModel.Turnos.Contains(turno) ? turno! : ViandasJornadaViewModel.Turnos[0];
    }
}
