using System.ComponentModel.DataAnnotations;
using GestionIntegralObras.Web.Helpers;

// Datos que viajan entre la API y la app del celular (JSON).
// Fechas como "yyyy-MM-dd" y horas como "HH:mm", en texto, para que la app no dependa de formatos de .NET.
// A los trabajadores se los manda solo con id, nombre, legajo y sector: nunca DNI, CUIL ni fecha de nacimiento.
namespace GestionIntegralObras.Web.ViewModels.Api
{
    // ---------- Sesión ----------

    public class IngresarPedido
    {
        [Required(ErrorMessage = "Escribí el usuario.")]
        [StringLength(60, ErrorMessage = "El usuario es demasiado largo.")]
        public string Usuario { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribí la contraseña.")]
        [StringLength(100, ErrorMessage = "La contraseña es demasiado larga.")]
        public string Clave { get; set; } = string.Empty;
    }

    public class RenovarPedido
    {
        [Required(ErrorMessage = "Falta el código para renovar la sesión.")]
        public string TokenRenovar { get; set; } = string.Empty;
    }

    public class CambiarClavePedido
    {
        [Required(ErrorMessage = "Escribí tu contraseña actual.")]
        public string ClaveActual { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribí la contraseña nueva.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña nueva debe tener al menos 8 caracteres.")]
        public string ClaveNueva { get; set; } = string.Empty;
    }

    public record PermisosDto(
        bool VerViandas, bool EditarViandas,
        bool VerAsistencia, bool EditarAsistencia,
        bool VerPanol, bool EditarPanol);

    public record UsuarioDto(int Id, string Nombre, string Usuario, string Rol, bool DebeCambiarClave, PermisosDto Permisos);

    public record SesionDto(string TokenTipo, string Token, long VenceEnSegundos, string TokenRenovar, UsuarioDto Usuario);

    // ---------- Respuestas generales ----------

    public record ErrorDto(string Error, string? Codigo = null);

    public record EstadoDto(string App, int VersionApi);

    public record MensajeDto(string Mensaje, int? Cantidad = null, int? Id = null);

    public record TrabajadorDto(int Id, string Nombre, string Legajo, string Sector);

    // ---------- Viandas ----------

    public record JornadaDto(int Id, int Recibidas, int Entregadas, int Sobrantes, int Faltantes, bool Cerrada, string? Observaciones);

    public record EntregaViandaDto(int Id, TrabajadorDto Trabajador, string Estado, string? Hora, string? Observaciones);

    public record TotalesViandasDto(int Pendientes, int Entregadas, int NoCorresponde, int Incidencias);

    public record ViandasDiaDto(
        string Fecha, string Turno, IReadOnlyList<string> Turnos, bool PuedeEditar,
        JornadaDto? Jornada, IReadOnlyList<EntregaViandaDto> Entregas, TotalesViandasDto Totales);

    public class IniciarJornadaPedido
    {
        [Required(ErrorMessage = "Falta la fecha.")]
        public string Fecha { get; set; } = string.Empty;

        [Required(ErrorMessage = "Falta el turno.")]
        public string Turno { get; set; } = "Almuerzo";
    }

    public class EstadoViandaPedido
    {
        [Required(ErrorMessage = "Falta el estado.")]
        public string Estado { get; set; } = string.Empty;

        /// <summary>Hora en que se marcó en el celular ("HH:mm"), para cuando se manda más tarde sin señal. Opcional.</summary>
        public string? Hora { get; set; }

        [StringLength(500, ErrorMessage = "La nota puede tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }
    }

    /// <summary>Hora en que se tocó en el celular ("HH:mm"). Opcional: si no viene, la del servidor.</summary>
    public class HoraPedido
    {
        public string? Hora { get; set; }
    }

    public class RecibidasPedido
    {
        [Range(0, 10000, ErrorMessage = "La cantidad de viandas recibidas debe estar entre 0 y 10000.")]
        public int Recibidas { get; set; }

        [StringLength(500, ErrorMessage = "La nota puede tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }
    }

    // ---------- Asistencia ----------

    public record AsistenciaDto(int Id, TrabajadorDto Trabajador, string Estado, string? Entrada, string? Salida, string? Observaciones);

    public record AsistenciaDiaDto(string Fecha, bool PuedeEditar, IReadOnlyList<string> Estados,
        IReadOnlyList<AsistenciaDto> Registros, IReadOnlyList<TrabajadorDto> SinCargar);

    public class EntradaPedido
    {
        [Range(1, int.MaxValue, ErrorMessage = "Elegí el trabajador.")]
        public int TrabajadorId { get; set; }

        [Required(ErrorMessage = "Falta la fecha.")]
        public string Fecha { get; set; } = string.Empty;

        /// <summary>Hora en que se anotó en el celular ("HH:mm"). Si no viene, se usa la del servidor.</summary>
        public string? Hora { get; set; }

        [Required(ErrorMessage = "Elegí el estado.")]
        public string Estado { get; set; } = "Presente";

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }
    }

    public class PresentesPedido
    {
        [Required(ErrorMessage = "Falta la fecha.")]
        public string Fecha { get; set; } = string.Empty;

        public string? Hora { get; set; }
    }

    public class SalidaPedido
    {
        public string? Hora { get; set; }

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }
    }

    // ---------- Pañol ----------

    public record EntregaHerramientaDto(
        int Id, string HerramientaCodigo, string HerramientaNombre, TrabajadorDto Trabajador,
        string? Obra, int Cantidad, int Devuelta, int Pendiente, string FechaHora,
        string EstadoInicial, string Estado, string? Observaciones);

    public record HerramientaDto(int Id, string Codigo, string Nombre, string Categoria, int Disponible);

    public record ObraDto(int Id, string Codigo, string Nombre);

    public record OpcionesPanolDto(IReadOnlyList<HerramientaDto> Herramientas, IReadOnlyList<TrabajadorDto> Trabajadores, IReadOnlyList<ObraDto> Obras);

    public record PanolDto(bool PuedeEditar, IReadOnlyList<EntregaHerramientaDto> Entregas);

    public class NuevaEntregaPedido
    {
        [Range(1, int.MaxValue, ErrorMessage = "Elegí una herramienta.")]
        public int HerramientaId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Elegí quién la recibe.")]
        public int TrabajadorId { get; set; }

        public int? ObraId { get; set; }

        [Range(1, 1000, ErrorMessage = "La cantidad tiene que ser 1 o más.")]
        public int Cantidad { get; set; } = 1;

        [Required(ErrorMessage = "Indicá en qué estado se entrega.")]
        [StringLength(40, ErrorMessage = "El estado inicial puede tener hasta 40 caracteres.")]
        public string EstadoInicial { get; set; } = "Buen estado";

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }

        /// <summary>Cuándo se cargó en el celular ("año-mes-día horas:minutos"), por si llega más tarde por falta de señal.</summary>
        public string? FechaHora { get; set; }
    }

    public class DevolucionPedido
    {
        [Range(1, 1000, ErrorMessage = "La cantidad devuelta tiene que ser 1 o más.")]
        public int Cantidad { get; set; } = 1;

        [Required(ErrorMessage = "Indicá en qué estado vuelve.")]
        public string Estado { get; set; } = "BuenEstado";

        [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
        public string? Observaciones { get; set; }

        /// <summary>Cuándo se cargó en el celular ("año-mes-día horas:minutos"), por si llega más tarde por falta de señal.</summary>
        public string? FechaHora { get; set; }
    }
}
