using System.Globalization;
using ClosedXML.Excel;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Reportes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GestionIntegralObras.Web.Services
{
    public class ReportesService : IReportesService
    {
        private static readonly string[] ColumnasNumericas = { "Recibidas", "Entregadas", "Sobrantes", "Faltantes", "Cantidad", "Pendiente", "Edad" };
        private static readonly string[] ColumnasAnchas = { "Apellido y nombre", "Trabajador", "Herramienta", "Material", "Nota" };

        private readonly IPersonalRepository _personalRepo;
        private readonly IAsistenciaRepository _asistenciaRepo;
        private readonly IHerramientasRepository _herramientasRepo;
        private readonly IMaterialesRepository _materialesRepo;
        private readonly IMovimientosMaterialesRepository _movimientosRepo;
        private readonly IViandasRepository _viandasRepo;
        private readonly IDashboardRepository _dashboardRepo;

        public ReportesService(
            IPersonalRepository personalRepo,
            IAsistenciaRepository asistenciaRepo,
            IHerramientasRepository herramientasRepo,
            IMaterialesRepository materialesRepo,
            IMovimientosMaterialesRepository movimientosRepo,
            IViandasRepository viandasRepo,
            IDashboardRepository dashboardRepo)
        {
            _personalRepo = personalRepo;
            _asistenciaRepo = asistenciaRepo;
            _herramientasRepo = herramientasRepo;
            _materialesRepo = materialesRepo;
            _movimientosRepo = movimientosRepo;
            _viandasRepo = viandasRepo;
            _dashboardRepo = dashboardRepo;
        }

        public async Task<DashboardViewModel> ObtenerDashboardAsync()
        {
            // Los totales salen de una sola consulta; las listas solo traen lo que se muestra
            var dashboard = await _dashboardRepo.ObtenerTotalesAsync(DateTime.Today);
            var stockBajo = await _materialesRepo.ObtenerTodosAsync(disponibilidad: "StockBajo");
            var pendientes = await _herramientasRepo.ObtenerEntregasAsync(estado: "ConPendiente");
            dashboard.AlertasStockBajo = stockBajo.Take(10).ToList();
            dashboard.AlertasDevolucionesPendientes = pendientes.Take(10).ToList();
            dashboard.AlertasIncidenciasViandas = await _viandasRepo.ObtenerIncidenciasRecientesAsync();
            return dashboard;
        }

        public async Task<ReporteFiltroViewModel> GenerarReporteAsync(ReporteFiltroViewModel filtro)
        {
            filtro.Columnas = new();
            filtro.Filas = new();
            filtro.Error = null;

            if (!ReporteFiltroViewModel.Tipos.ContainsKey(filtro.TipoReporte ?? ""))
                filtro.TipoReporte = "Asistencias";
            if (filtro.FechaDesde > filtro.FechaHasta)
                (filtro.FechaDesde, filtro.FechaHasta) = (filtro.FechaHasta, filtro.FechaDesde);

            var turno = string.IsNullOrWhiteSpace(filtro.Turno) ? null : filtro.Turno;

            switch (filtro.TipoReporte)
            {
                case "Asistencias":
                    filtro.Columnas = new() { "Fecha", "Legajo", "Trabajador", "Sector", "Entrada", "Salida", "Estado" };
                    var asist = await _asistenciaRepo.ObtenerPorFiltroAsync(filtro.FechaDesde, filtro.FechaHasta, filtro.TrabajadorId);
                    foreach (var a in asist)
                        filtro.Filas.Add(new() { a.Fecha.ToString("dd/MM/yyyy"), a.TrabajadorLegajo, a.TrabajadorNombre, a.TrabajadorSector, a.HoraEntrada?.ToString(@"hh\:mm") ?? "-", a.HoraSalida?.ToString(@"hh\:mm") ?? "-", a.Estado });
                    break;

                case "Viandas":
                    filtro.Columnas = new() { "Fecha", "Turno", "Recibidas", "Entregadas", "Sobrantes", "Faltantes", "Cerrada" };
                    var jornadas = await _viandasRepo.ObtenerHistorialJornadasAsync(filtro.FechaDesde, filtro.FechaHasta);
                    foreach (var v in jornadas.Where(j => turno == null || j.Turno == turno))
                        filtro.Filas.Add(new() { v.Fecha.ToString("dd/MM/yyyy"), v.Turno, v.ViandasRecibidas.ToString(), v.ViandasEntregadas.ToString(), v.ViandasSobrantes.ToString(), v.ViandasFaltantes.ToString(), v.Cerrada ? "Sí" : "No" });
                    break;

                case "ViandasDetalle":
                    filtro.Columnas = new() { "Fecha", "Turno", "Legajo", "Trabajador", "Estado", "Hora", "Nota" };
                    var detalle = await _viandasRepo.ObtenerDetalleEntregasAsync(filtro.FechaDesde, filtro.FechaHasta, turno);
                    foreach (var e in detalle)
                    {
                        var estado = e.Estado == "NoCorresponde" ? "No le corresponde" : e.Estado == "Incidencia" ? "Problema" : e.Estado;
                        filtro.Filas.Add(new() { e.Fecha.ToString("dd/MM/yyyy"), e.Turno, e.TrabajadorLegajo, e.TrabajadorNombre, estado, e.HoraEntrega?.ToString(@"hh\:mm") ?? "-", e.Observaciones ?? "" });
                    }
                    break;

                case "Personal":
                    filtro.EstadoTrabajador = string.IsNullOrWhiteSpace(filtro.EstadoTrabajador) ? "Activo" : filtro.EstadoTrabajador;
                    filtro.Columnas = new() { "Legajo", "Apellido y nombre", "DNI", "CUIL", "Nacimiento", "Edad", "Sector", "Puesto", "Estado" };
                    var personal = await _personalRepo.ObtenerTodosAsync(estado: filtro.EstadoTrabajador == "Todos" ? null : filtro.EstadoTrabajador);
                    foreach (var t in personal)
                        filtro.Filas.Add(new() { t.Legajo, t.NombreCompleto, t.DNI, t.CUIL ?? "-", t.FechaNacimiento?.ToString("dd/MM/yyyy") ?? "-", t.Edad?.ToString() ?? "-", t.Sector, t.Puesto, t.Estado });
                    break;

                case "HerramientasPrestadas":
                    filtro.Columnas = new() { "Fecha", "Código", "Herramienta", "Trabajador", "Obra", "Cantidad", "Pendiente", "Estado" };
                    var entregas = await _herramientasRepo.ObtenerEntregasAsync(obraId: filtro.ObraId);
                    foreach (var e in entregas.Where(x => x.FechaHoraEntrega.Date >= filtro.FechaDesde.Date && x.FechaHoraEntrega.Date <= filtro.FechaHasta.Date))
                        filtro.Filas.Add(new() { e.FechaHoraEntrega.ToString("dd/MM/yyyy HH:mm"), e.HerramientaCodigo, e.HerramientaNombre, e.TrabajadorNombre, e.ObraNombre ?? "-", e.Cantidad.ToString(), e.CantidadPendiente.ToString(), e.EstadoEntrega });
                    break;

                case "StockBajo":
                    filtro.Columnas = new() { "Código", "Material", "Categoría", "Stock Actual", "Stock Mínimo", "Unidad" };
                    var mats = await _materialesRepo.ObtenerTodosAsync(disponibilidad: "StockBajo");
                    foreach (var m in mats)
                        filtro.Filas.Add(new() { m.Codigo, m.Nombre, m.CategoriaNombre, m.StockActual.ToString("N2"), m.StockMinimo.ToString("N2"), m.UnidadMedidaAbreviatura });
                    break;

                case "MovimientosMateriales":
                    filtro.Columnas = new() { "Fecha", "Tipo", "Material", "Cant.", "Stock Ant.", "Stock Res.", "Obra", "Responsable" };
                    var movs = await _movimientosRepo.ObtenerHistorialAsync(filtro.FechaDesde, filtro.FechaHasta, filtro.MaterialId, filtro.ObraId);
                    foreach (var m in movs)
                        filtro.Filas.Add(new() { m.FechaHora.ToString("dd/MM/yyyy HH:mm"), m.TipoMovimiento, m.MaterialNombre, $"{m.Cantidad:N2} {m.UnidadAbreviatura}", m.StockAnterior.ToString("N2"), m.StockResultante.ToString("N2"), m.ObraNombre ?? "-", m.UsuarioResponsableNombre });
                    break;
            }

            return filtro;
        }

        public byte[] ExportarAExcel(ReporteFiltroViewModel reporte)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Reporte");

            for (int c = 0; c < reporte.Columnas.Count; c++)
            {
                var cell = ws.Cell(1, c + 1);
                cell.Value = reporte.Columnas[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A5F");
                cell.Style.Font.FontColor = XLColor.White;
            }

            for (int r = 0; r < reporte.Filas.Count; r++)
            {
                for (int c = 0; c < reporte.Filas[r].Count; c++)
                {
                    var valor = reporte.Filas[r][c];
                    // Las cantidades se guardan como número para poder sumarlas en Excel
                    if (ColumnasNumericas.Contains(reporte.Columnas[c]) && int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numero))
                        ws.Cell(r + 2, c + 1).Value = numero;
                    else
                        ws.Cell(r + 2, c + 1).Value = valor;
                }
            }

            ws.SheetView.FreezeRows(1);
            if (reporte.Filas.Count > 0)
                ws.Range(1, 1, reporte.Filas.Count + 1, reporte.Columnas.Count).SetAutoFilter();
            ws.Columns().AdjustToContents();

            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            return ms.ToArray();
        }

        public byte[] ExportarAPdf(ReporteFiltroViewModel reporte)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var subtitulo = reporte.UsaFechas
                ? $"Período: {reporte.FechaDesde:dd/MM/yyyy} al {reporte.FechaHasta:dd/MM/yyyy}"
                : "Situación actual";
            if (!string.IsNullOrWhiteSpace(reporte.Turno) && reporte.TipoReporte.StartsWith("Viandas"))
                subtitulo += $" | Turno: {reporte.Turno}";
            subtitulo += $" | {reporte.Filas.Count} registro(s) | Generado: {DateTime.Now:dd/MM/yyyy HH:mm}";

            var doc = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(25);
                    page.DefaultTextStyle(x => x.FontSize(9));

                    page.Header().Column(col =>
                    {
                        col.Item().Text(reporte.Titulo).SemiBold().FontSize(15).FontColor(Colors.Blue.Darken3);
                        col.Item().Text(subtitulo).FontSize(8).FontColor(Colors.Grey.Darken1);
                        col.Item().PaddingBottom(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                    });

                    if (reporte.Filas.Count == 0)
                    {
                        page.Content().Text("No hay registros para los filtros elegidos.").FontSize(11);
                    }
                    else
                    {
                        page.Content().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                foreach (var nombre in reporte.Columnas)
                                    columns.RelativeColumn(ColumnasAnchas.Contains(nombre) ? 2.2f : 1f);
                            });

                            table.Header(header =>
                            {
                                foreach (var col in reporte.Columnas)
                                    header.Cell().Background(Colors.Blue.Darken3).Padding(4).Text(col).SemiBold().FontColor(Colors.White);
                            });

                            foreach (var fila in reporte.Filas)
                            {
                                foreach (var valor in fila)
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(valor ?? "");
                            }
                        });
                    }

                    page.Footer().AlignCenter().Text(x =>
                    {
                        x.Span("Sistema Integral de Gestión de Obras - Página ");
                        x.CurrentPageNumber();
                        x.Span(" de ");
                        x.TotalPages();
                    });
                });
            });

            return doc.GeneratePdf();
        }
    }
}
