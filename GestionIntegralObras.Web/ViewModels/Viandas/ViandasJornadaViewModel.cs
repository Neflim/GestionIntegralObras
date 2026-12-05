using GestionIntegralObras.Web.Models.Viandas;

namespace GestionIntegralObras.Web.ViewModels.Viandas
{
    public class ViandasJornadaViewModel
    {
        public static readonly string[] Turnos = { "Desayuno", "Almuerzo", "Merienda", "Cena" };

        public DateTime Fecha { get; set; } = DateTime.Today;
        public string Turno { get; set; } = "Almuerzo";
        /// <summary>Es null cuando todavía no se inició el control de ese día y turno.</summary>
        public ViandaJornada? Jornada { get; set; }
        public List<EntregaVianda> Entregas { get; set; } = new();

        public int TotalPendientes => Entregas.Count(e => e.Estado == "Pendiente");
        public int TotalEntregadas => Entregas.Count(e => e.Estado == "Entregada");
        public int TotalNoCorresponde => Entregas.Count(e => e.Estado == "NoCorresponde");
        public int TotalIncidencias => Entregas.Count(e => e.Estado == "Incidencia");
    }
}
