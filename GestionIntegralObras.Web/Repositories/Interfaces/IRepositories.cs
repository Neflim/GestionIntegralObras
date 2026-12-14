using GestionIntegralObras.Web.Models.Asistencia;
using GestionIntegralObras.Web.Models.Categorias;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Models.Materiales;
using GestionIntegralObras.Web.Models.Movimientos;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Models.Personal;
using GestionIntegralObras.Web.Models.UnidadesMedida;
using GestionIntegralObras.Web.Models.Usuarios;
using GestionIntegralObras.Web.Models.Viandas;
using GestionIntegralObras.Web.ViewModels.Reportes;

namespace GestionIntegralObras.Web.Repositories.Interfaces
{
    public interface IPersonalRepository
    {
        Task<List<Trabajador>> ObtenerTodosAsync(string? busqueda = null, string? sector = null, string? puesto = null, string? estado = null);
        Task<Trabajador?> ObtenerPorIdAsync(int id);
        Task<int> CrearAsync(Trabajador trabajador);
        Task CrearVariosAsync(List<Trabajador> trabajadores);
        Task ActualizarAsync(Trabajador trabajador);
        Task DarDeBajaAsync(int id, string motivoBaja);
        Task<List<string>> ObtenerSectoresAsync();
        Task<List<string>> ObtenerPuestosAsync();
    }

    public interface IAsistenciaRepository
    {
        Task<List<Asistencia>> ObtenerPorFiltroAsync(DateTime fechaDesde, DateTime fechaHasta, int? trabajadorId = null, string? sector = null);
        Task<Asistencia?> ObtenerPorTrabajadorYFechaAsync(int trabajadorId, DateTime fecha);
        Task<Asistencia?> ObtenerPorIdAsync(int id);
        Task<int> RegistrarEntradaAsync(Asistencia asistencia);
        Task RegistrarSalidaAsync(int asistenciaId, TimeSpan horaSalida, int usuarioId, string? observaciones);
        Task<int> RegistrarPresentesFaltantesAsync(DateTime fecha, TimeSpan horaEntrada, int usuarioId);
        Task ActualizarAsync(Asistencia asistencia, int usuarioModificacionId);
        Task EliminarAsync(int id);
        Task RegistrarAuditoriaAsync(int usuarioId, string modulo, string accion, string entidad, int? entidadId, string detalle);
    }

    public interface IHerramientasRepository
    {
        Task<List<Herramienta>> ObtenerTodasAsync(string? busqueda = null, int? categoriaId = null);
        Task<Herramienta?> ObtenerPorIdAsync(int id);
        Task<string> ProximoCodigoAsync();
        Task<int> CrearAsync(Herramienta herramienta);
        Task ActualizarAsync(Herramienta herramienta);
        Task RegistrarReparacionAsync(int id, int cantidad, bool descartar);
        Task<List<CategoriaHerramienta>> ObtenerCategoriasAsync(bool soloActivas = false);
        Task<int> CrearCategoriaAsync(CategoriaHerramienta categoria);
        Task CambiarEstadoCategoriaAsync(int id, bool activa);
        Task<List<EntregaHerramienta>> ObtenerEntregasAsync(string? estado = null, int? obraId = null);
        Task<EntregaHerramienta?> ObtenerEntregaPorIdAsync(int id);
        Task<int> RegistrarEntregaTransaccionalAsync(EntregaHerramienta entrega);
        Task RegistrarDevolucionTransaccionalAsync(DevolucionHerramienta devolucion);
    }

    public interface IMaterialesRepository
    {
        Task<List<Material>> ObtenerTodosAsync(string? busqueda = null, int? categoriaId = null, string? disponibilidad = null);
        Task<Material?> ObtenerPorIdAsync(int id);
        Task<string> ProximoCodigoAsync();
        Task<int> CrearAsync(Material material);
        Task ActualizarAsync(Material material);
        Task<bool> TieneMovimientosAsync(int materialId);
        Task<List<CategoriaMaterial>> ObtenerCategoriasAsync(bool soloActivas = false);
        Task<int> CrearCategoriaAsync(CategoriaMaterial categoria);
        Task ActualizarCategoriaAsync(CategoriaMaterial categoria);
        Task CambiarEstadoCategoriaAsync(int id, bool activa);
        Task<List<UnidadMedida>> ObtenerUnidadesMedidaAsync();
    }

    public interface IMovimientosMaterialesRepository
    {
        Task<List<MovimientoMaterial>> ObtenerHistorialAsync(DateTime? desde = null, DateTime? hasta = null, int? materialId = null, int? obraId = null, string? tipo = null);
        Task<int> RegistrarMovimientoTransaccionalAsync(MovimientoMaterial movimiento);
    }

    public interface IObrasRepository
    {
        Task<List<Obra>> ObtenerTodasAsync(string? estado = null);
        Task<Obra?> ObtenerPorIdAsync(int id);
        Task<string> ProximoCodigoAsync(DateTime fechaInicio);
        Task<int> CrearAsync(Obra obra);
        Task ActualizarAsync(Obra obra);
        Task FinalizarObraAsync(int id, DateTime fechaFinalizacion);
    }

    public interface IViandasRepository
    {
        Task<ViandaJornada?> ObtenerJornadaAsync(DateTime fecha, string turno);
        Task IniciarJornadaAsync(DateTime fecha, string turno, int usuarioId);
        Task AgregarTrabajadoresFaltantesAsync(int jornadaId, int usuarioId);
        Task<List<EntregaVianda>> ObtenerEntregasJornadaAsync(int jornadaId);
        /// <summary>[hora]: la hora en que se marcó en el celular (si se mandó más tarde, sin señal). Null = la de ahora.</summary>
        Task ActualizarEntregaAsync(int entregaId, string estado, int usuarioId, string? observaciones, TimeSpan? hora = null);
        Task<int> MarcarPendientesComoEntregadasAsync(int jornadaId, int usuarioId, TimeSpan? hora = null);
        Task ActualizarRecibidasAsync(int jornadaId, int recibidas, string? observaciones);
        Task CerrarJornadaAsync(int jornadaId, int usuarioId);
        Task ReabrirJornadaAsync(int jornadaId);
        Task<List<ViandaJornada>> ObtenerHistorialJornadasAsync(DateTime desde, DateTime hasta);
        Task<List<EntregaVianda>> ObtenerDetalleEntregasAsync(DateTime desde, DateTime hasta, string? turno = null);
        Task<List<EntregaVianda>> ObtenerIncidenciasRecientesAsync();
    }

    public interface IDashboardRepository
    {
        Task<DashboardViewModel> ObtenerTotalesAsync(DateTime hoy);
    }

    public interface IUsuariosRepository
    {
        Task<Usuario?> ObtenerPorNombreUsuarioAsync(string nombreUsuario);
        Task<Usuario?> ObtenerPorIdAsync(int id);
        Task<List<Usuario>> ObtenerTodosAsync();
        Task<List<Rol>> ObtenerRolesAsync();
        Task<int> CrearAsync(Usuario usuario);
        Task ActualizarAsync(Usuario usuario);
        Task ActualizarEstadoAsync(int id, bool activo);
        Task ActualizarUltimoAccesoAsync(int id);
        Task ActualizarPasswordHashAsync(int id, string hash);
        Task<List<AuditoriaRegistro>> ObtenerAuditoriaAsync(int top = 100);
    }
}
