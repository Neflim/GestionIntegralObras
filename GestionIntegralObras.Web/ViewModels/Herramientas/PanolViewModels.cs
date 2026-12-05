using System.ComponentModel.DataAnnotations;
using GestionIntegralObras.Web.Models.Herramientas;
using GestionIntegralObras.Web.Models.Obras;
using GestionIntegralObras.Web.Models.Personal;

namespace GestionIntegralObras.Web.ViewModels.Herramientas
{
    public class HerramientaFormViewModel
    {
        public int Id { get; set; }
        [Required] public string Codigo { get; set; } = string.Empty;
        [Required] public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        [Required] public int CategoriaId { get; set; }
        [Range(0, 10000)] public int CantidadTotal { get; set; }
        [Range(0, 10000)] public int CantidadDisponible { get; set; }
        public string Estado { get; set; } = "Operativa";
        public string? Observaciones { get; set; }
        public List<CategoriaHerramienta> Categorias { get; set; } = new();
    }

    public class EntregaHerramientaFormViewModel
    {
        [Required] public int HerramientaId { get; set; }
        [Required] public int TrabajadorId { get; set; }
        public int? ObraId { get; set; }
        [Range(1, 1000)] public int Cantidad { get; set; } = 1;
        [Required] public string EstadoInicial { get; set; } = "Buen estado";
        public string? Observaciones { get; set; }

        public List<Herramienta> HerramientasDisponibles { get; set; } = new();
        public List<Trabajador> Trabajadores { get; set; } = new();
        public List<Obra> ObrasActivas { get; set; } = new();
    }

    public class DevolucionHerramientaFormViewModel
    {
        [Required] public int EntregaHerramientaId { get; set; }
        [Range(1, 1000)] public int CantidadDevuelta { get; set; } = 1;
        [Required] public string EstadoDevolucion { get; set; } = "BuenEstado";
        public string? Observaciones { get; set; }
        public EntregaHerramienta? Entrega { get; set; }
    }
}
