using GestionIntegralObras.Web.Models.Asistencia;
using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Models.UnidadesMedida;
using GestionIntegralObras.Web.Models.Viandas;
using GestionIntegralObras.Web.ViewModels.Obras;
using GestionIntegralObras.Web.ViewModels.Reportes;
using GestionIntegralObras.Web.ViewModels.Viandas;

namespace GestionIntegralObras.Web.Services.Interfaces
{
    public interface IPersonalService
    {
        Task<List<Trabajador>> ListarAsync(string? busqueda = null, string? sector = null, string? puesto = null, string? estado = null);
        Task<Trabajador?> ObtenerPorIdAsync(int id);
        Task<int> CrearAsync(Trabajador trabajador, int usuarioId);
        Task ActualizarAsync(Trabajador trabajador, int usuarioId);
        Task DarDeBajaAsync(int id, string motivo, int usuarioId);
        Task<List<string>> ObtenerSectoresAsync();
        Task<List<string>> ObtenerPuestosAsync();
    }

    public interface IAsistenciaService
    {
        Task<List<Asistencia>> ConsultarAsync(DateTime desde, DateTime hasta, int? trabajadorId = null, string? sector = null);
        Task RegistrarEntradaAsync(int trabajadorId, DateTime fecha, TimeSpan? horaEntrada, string estado, int usuarioId, string? observaciones);
        Task<int> RegistrarPresentesFaltantesAsync(DateTime fecha, TimeSpan horaEntrada, int usuarioId);
        Task RegistrarSalidaAsync(int asistenciaId, TimeSpan horaSalida, int usuarioId, string? observaciones);
        Task<Asistencia?> ObtenerAsync(int id);
        Task ModificarAsync(int id, string estado, TimeSpan? horaEntrada, TimeSpan? horaSalida, string? observaciones, int usuarioId, string motivo);
        Task<int> EliminarAsync(List<int> ids, int usuarioId, string motivo);
    }

    public interface IPanolService
    {
        Task<List<Herramienta>> ListarHerramientasAsync(string? busqueda = null, int? categoriaId = null);
        Task<Herramienta?> ObtenerHerramientaAsync(int id);
        Task<string> ProximoCodigoAsync();
        Task<int> CrearHerramientaAsync(Herramienta h, int usuarioId);
        Task ActualizarHerramientaAsync(Herramienta h, int usuarioId);
        Task RegistrarReparacionAsync(int id, int cantidad, bool descartar, int usuarioId);
        Task<List<CategoriaHerramienta>> ListarCategoriasAsync(bool soloActivas = false);
        Task<int> CrearCategoriaAsync(CategoriaHerramienta c);
        Task CambiarEstadoCategoriaAsync(int id, bool activa);
        Task<List<EntregaHerramienta>> ListarEntregasAsync(string? estado = null, int? obraId = null);
        Task<EntregaHerramienta?> ObtenerEntregaAsync(int id);
        Task<int> RegistrarEntregaAsync(EntregaHerramienta e);
        Task RegistrarDevolucionAsync(DevolucionHerramienta d);
    }

    public interface IMaterialesService
    {
        Task<List<Material>> ListarMaterialesAsync(string? busqueda = null, int? categoriaId = null, string? disponibilidad = null);
        Task<Material?> ObtenerMaterialAsync(int id);
        Task<string> ProximoCodigoAsync();
        Task<int> CrearMaterialAsync(Material m, int usuarioId);
        Task ActualizarMaterialAsync(Material m, int usuarioId);
        Task<bool> TieneMovimientosAsync(int materialId);
        Task<List<CategoriaMaterial>> ListarCategoriasAsync(bool soloActivas = false);
        Task<int> CrearCategoriaAsync(CategoriaMaterial c);
        Task ActualizarCategoriaAsync(CategoriaMaterial c);
        Task CambiarEstadoCategoriaAsync(int id, bool activa);
        Task<List<UnidadMedida>> ListarUnidadesAsync();
        Task<List<MovimientoMaterial>> ListarMovimientosAsync(DateTime? desde = null, DateTime? hasta = null, int? materialId = null, int? obraId = null, string? tipo = null);
        Task<int> RegistrarMovimientoAsync(MovimientoMaterial mv);
    }

    public interface IObrasService
    {
        Task<List<Obra>> ListarAsync(string? estado = null);
        Task<Obra?> ObtenerPorIdAsync(int id);
        Task<ObraDetalleViewModel?> ObtenerDetalleCompletoAsync(int id);
        Task<string> ProximoCodigoAsync(DateTime fechaInicio);
        Task<int> CrearAsync(Obra obra, int usuarioId);
        Task ActualizarAsync(Obra obra, int usuarioId);
        Task FinalizarAsync(int id, DateTime fechaFinalizacion, int usuarioId);
    }

    public interface IViandasService
    {
        Task<ViandasJornadaViewModel> ObtenerJornadaAsync(DateTime fecha, string turno, int usuarioId, bool puedeEditar);
        Task IniciarJornadaAsync(DateTime fecha, string turno, int usuarioId);
        Task RegistrarEntregaIndividualAsync(int entregaId, string estado, int usuarioId, string? observaciones, TimeSpan? hora = null);
        Task<int> MarcarPendientesComoEntregadasAsync(int jornadaId, int usuarioId, TimeSpan? hora = null);
        Task GuardarRecibidasAsync(int jornadaId, int recibidas, int usuarioId, string? observaciones);
        Task CerrarJornadaAsync(int jornadaId, int usuarioId);
        Task ReabrirJornadaAsync(int jornadaId, int usuarioId);
    }

    public interface IReportesService
    {
        Task<DashboardViewModel> ObtenerDashboardAsync();
        Task<ReporteFiltroViewModel> GenerarReporteAsync(ReporteFiltroViewModel filtro);
        byte[] ExportarAExcel(ReporteFiltroViewModel reporte);
        byte[] ExportarAPdf(ReporteFiltroViewModel reporte);
    }
}
