using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using GestionIntegralObras.Web.ViewModels.Personal;
using UglyToad.PdfPig;
using GestionIntegralObras.Web.Helpers;

namespace GestionIntegralObras.Web.Services.Importacion
{
    public class ResultadoLectura
    {
        public List<FilaImportada> Filas { get; } = new();
        public List<string> LineasIgnoradas { get; } = new();
    }

    /// <summary>Saca la lista de trabajadores de un Excel (.xlsx) o de un PDF con texto.</summary>
    public static class LectorTrabajadores
    {
        public const int MaximoFilas = 500;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static readonly Regex CuilConGuiones = new(@"(?<!\d)(\d{2})\s?-\s?(\d{6,8})\s?-\s?(\d)(?!\d)", RegexOptions.Compiled);
        private static readonly Regex CuilCorrido = new(@"(?<!\d)(20|23|24|25|26|27|30|33|34)(\d{8})(\d)(?!\d)", RegexOptions.Compiled);
        private static readonly Regex Fecha = new(@"(?<!\d)(\d{1,2})\s?[/-]\s?(\d{1,2})\s?[/-]\s?(\d{4}|\d{2})(?!\d)", RegexOptions.Compiled);
        private static readonly Regex Documento = new(@"(?<![\d.,/-])(\d{1,3}\.\d{3}\.\d{3}|\d{7,8})(?![\d/-])(?![.,]\d)", RegexOptions.Compiled);
        private static readonly Regex Numeracion = new(@"^\s*\d{1,3}\s*[.):-]?\s+", RegexOptions.Compiled);
        private static readonly Regex Etiquetas = new(@"\b(d\.?n\.?i\.?|cuil|cuit|nro\.?)(?![a-záéíóúñ])\s*:?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Dictionary<string, string> Encabezados = CrearEncabezados();

        /// <summary>Una fila a la que todavía falta interpretarle las fechas.</summary>
        private sealed class Leida
        {
            public FilaImportada Fila = new();
            public string? Nacimiento;
            public string? Ingreso;
        }

        // ------------------------------------------------------------------ Excel

        public static ResultadoLectura LeerExcel(Stream archivo, bool mesPrimero)
        {
            using var libro = new XLWorkbook(archivo);
            var resultado = new ResultadoLectura();
            var leidas = new List<Leida>();

            foreach (var hoja in libro.Worksheets)
            {
                var usado = hoja.RangeUsed();
                if (usado == null) continue;
                var primera = usado.FirstRow().RowNumber();
                var ultima = usado.LastRow().RowNumber();
                var desdeColumna = usado.FirstColumn().ColumnNumber();
                var hastaColumna = usado.LastColumn().ColumnNumber();

                for (var fila = primera; fila <= Math.Min(primera + 9, ultima); fila++)
                {
                    var columnas = BuscarEncabezados(hoja, fila, desdeColumna, hastaColumna);
                    if (columnas == null) continue;

                    for (var f = fila + 1; f <= ultima; f++)
                    {
                        var leida = LeerFilaConColumnas(hoja, f, columnas);
                        if (leida != null) Agregar(leidas, leida);
                    }
                    ResolverFechas(leidas, mesPrimero);
                    resultado.Filas.AddRange(leidas.Select(l => l.Fila));
                    return resultado;
                }
            }

            // Sin títulos reconocibles: se interpreta cada fila como un renglón de texto
            var primeraHoja = libro.Worksheets.FirstOrDefault(h => h.RangeUsed() != null);
            if (primeraHoja == null) return resultado;
            foreach (var fila in primeraHoja.RangeUsed()!.Rows())
            {
                var textos = new List<string>();
                var fechas = new List<DateTime>();
                foreach (var celda in fila.Cells())
                {
                    if (celda.Value.IsDateTime) fechas.Add(celda.Value.GetDateTime());
                    else if (!celda.Value.IsBlank) textos.Add(TextoCelda(celda));
                }
                var linea = string.Join(" ", textos).Trim();
                if (linea.Length == 0) continue;

                var leida = InterpretarLinea(linea, fila.RowNumber());
                if (leida == null)
                {
                    resultado.LineasIgnoradas.Add(linea);
                    continue;
                }
                if (fechas.Count > 0)
                {
                    fechas.Sort();
                    leida.Nacimiento = Iso(fechas[0]);
                    if (fechas.Count > 1) leida.Ingreso = Iso(fechas[^1]);
                }
                Agregar(leidas, leida);
            }
            ResolverFechas(leidas, mesPrimero);
            resultado.Filas.AddRange(leidas.Select(l => l.Fila));
            return resultado;
        }

        private static Dictionary<string, int>? BuscarEncabezados(IXLWorksheet hoja, int fila, int desde, int hasta)
        {
            var columnas = new Dictionary<string, int>();
            for (var c = desde; c <= hasta; c++)
            {
                var titulo = Normalizar(TextoCelda(hoja.Cell(fila, c)));
                if (Encabezados.TryGetValue(titulo, out var campo) && !columnas.ContainsKey(campo))
                    columnas[campo] = c;
            }

            // Una única columna "Nombre" suele traer el nombre completo
            if (columnas.ContainsKey("Nombre") && !columnas.ContainsKey("Apellido") && !columnas.ContainsKey("Completo"))
            {
                columnas["Completo"] = columnas["Nombre"];
                columnas.Remove("Nombre");
            }

            var tieneNombre = (columnas.ContainsKey("Apellido") && columnas.ContainsKey("Nombre"))
                              || columnas.ContainsKey("Completo") || columnas.ContainsKey("CompletoNombrePrimero");
            var tieneDocumento = columnas.ContainsKey("DNI") || columnas.ContainsKey("CUIL");
            return tieneNombre && tieneDocumento ? columnas : null;
        }

        private static Leida? LeerFilaConColumnas(IXLWorksheet hoja, int numero, Dictionary<string, int> columnas)
        {
            string Valor(string campo) => columnas.TryGetValue(campo, out var c) ? TextoCelda(hoja.Cell(numero, c)).Trim() : string.Empty;

            var textos = columnas.Values.Distinct().OrderBy(c => c)
                .Select(c => TextoCelda(hoja.Cell(numero, c)).Trim())
                .Where(t => t.Length > 0)
                .ToList();
            if (textos.Count == 0) return null;

            var leida = new Leida
            {
                Fila = new FilaImportada
                {
                    Numero = numero,
                    Original = string.Join(" · ", textos),
                    Apellido = Valor("Apellido"),
                    Nombre = Valor("Nombre"),
                    DNI = Valor("DNI"),
                    CUIL = Opcional(Valor("CUIL")),
                    Legajo = Opcional(Valor("Legajo")),
                    Sector = Opcional(Valor("Sector")),
                    Puesto = Opcional(Valor("Puesto")),
                    Observaciones = Opcional(Valor("Observaciones"))
                }
            };

            if (columnas.ContainsKey("Completo")) SepararNombre(leida.Fila, Valor("Completo"), false);
            else if (columnas.ContainsKey("CompletoNombrePrimero")) SepararNombre(leida.Fila, Valor("CompletoNombrePrimero"), true);

            leida.Nacimiento = columnas.TryGetValue("Nacimiento", out var n) ? FechaDeCelda(hoja.Cell(numero, n)) : null;
            leida.Ingreso = columnas.TryGetValue("Ingreso", out var i) ? FechaDeCelda(hoja.Cell(numero, i)) : null;
            return leida;
        }

        private static string TextoCelda(IXLCell celda)
        {
            var valor = celda.Value;
            if (valor.IsBlank) return string.Empty;
            if (valor.IsNumber)
            {
                var numero = valor.GetNumber();
                return numero == Math.Floor(numero) ? ((long)numero).ToString(Inv) : numero.ToString(Inv);
            }
            if (valor.IsDateTime) return valor.GetDateTime().ToString("dd'/'MM'/'yyyy", Inv);
            return valor.IsText ? valor.GetText() : valor.ToString();
        }

        private static string? FechaDeCelda(IXLCell celda)
        {
            var valor = celda.Value;
            if (valor.IsBlank) return null;
            if (valor.IsDateTime) return Iso(valor.GetDateTime());
            // Fecha guardada como número, sin formato de fecha
            if (valor.IsNumber && valor.GetNumber() > 10000 && valor.GetNumber() < 60000)
                return Iso(DateTime.FromOADate(valor.GetNumber()));
            return Opcional(TextoCelda(celda).Trim());
        }

        // ------------------------------------------------------------------ PDF

        public static ResultadoLectura LeerPdf(byte[] contenido, bool mesPrimero)
        {
            var resultado = new ResultadoLectura();
            var leidas = new List<Leida>();
            var numero = 0;

            using (var documento = PdfDocument.Open(contenido))
            {
                foreach (var pagina in documento.GetPages())
                {
                    var palabras = pagina.GetWords()
                        .Where(p => p.Letters.Count > 0)
                        // Se usa la línea base de la letra: no cambia con letras que bajan, como la g o la p
                        .Select(p => (Texto: p.Text, Altura: (double)p.Letters[0].StartBaseLine.Y, Izquierda: (double)p.BoundingBox.Left))
                        .Where(p => !string.IsNullOrWhiteSpace(p.Texto))
                        .OrderByDescending(p => p.Altura)
                        .ToList();

                    // Las palabras que están a la misma altura forman un renglón
                    var inicio = 0;
                    while (inicio < palabras.Count)
                    {
                        var altura = palabras[inicio].Altura;
                        var fin = inicio + 1;
                        while (fin < palabras.Count && altura - palabras[fin].Altura <= 3) fin++;

                        var linea = string.Join(" ", palabras.GetRange(inicio, fin - inicio).OrderBy(p => p.Izquierda).Select(p => p.Texto)).Trim();
                        inicio = fin;
                        numero++;

                        var leida = InterpretarLinea(linea, numero);
                        if (leida == null) resultado.LineasIgnoradas.Add(linea);
                        else Agregar(leidas, leida);
                    }
                }
            }

            ResolverFechas(leidas, mesPrimero);
            resultado.Filas.AddRange(leidas.Select(l => l.Fila));
            return resultado;
        }

        // ------------------------------------------------------------------ Renglones de texto

        /// <summary>Interpreta un renglón como "APELLIDO Nombre 20-12345678-9 5/3/1990". Devuelve null si no parece un trabajador.</summary>
        private static Leida? InterpretarLinea(string linea, int numero)
        {
            const char Marca = '|';
            var resto = linea.Replace(Marca, ' ');
            var fila = new FilaImportada { Numero = numero, Original = linea };

            var cuil = CuilConGuiones.Match(resto);
            if (!cuil.Success) cuil = CuilCorrido.Match(resto);
            if (cuil.Success)
            {
                fila.CUIL = $"{cuil.Groups[1].Value}-{cuil.Groups[2].Value}-{cuil.Groups[3].Value}";
                resto = resto.Remove(cuil.Index, cuil.Length).Insert(cuil.Index, Marca.ToString());
            }

            var fechas = Fecha.Matches(resto).Cast<Match>().OrderBy(m => AnioCompleto(m.Groups[3].Value)).ToList();
            resto = Fecha.Replace(resto, Marca.ToString());

            var documento = Documento.Match(resto);
            if (documento.Success)
            {
                fila.DNI = documento.Value;
                resto = resto.Remove(documento.Index, documento.Length).Insert(documento.Index, Marca.ToString());
            }

            if (!cuil.Success && !documento.Success) return null;

            var nombre = resto.Split(Marca)
                .Select(parte => Etiquetas.Replace(Numeracion.Replace(parte, ""), " ").Trim(' ', '-', ';', ':', ',', '\t'))
                .FirstOrDefault(parte => parte.Count(char.IsLetter) >= 2);
            if (nombre == null) return null;
            SepararNombre(fila, nombre, false);

            return new Leida
            {
                Fila = fila,
                Nacimiento = fechas.Count > 0 ? fechas[0].Value : null,
                Ingreso = fechas.Count > 1 ? fechas[^1].Value : null
            };
        }

        /// <summary>Divide un nombre completo. Si el apellido está en MAYÚSCULAS se usa esa pista.</summary>
        private static void SepararNombre(FilaImportada fila, string completo, bool nombrePrimero)
        {
            completo = completo.Trim();
            var coma = completo.IndexOf(',');
            if (coma >= 0)
            {
                fila.Apellido = completo[..coma].Trim();
                fila.Nombre = completo[(coma + 1)..].Trim();
                return;
            }

            var partes = completo.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length < 2)
            {
                fila.Apellido = completo;
                fila.Nombre = string.Empty;
                return;
            }

            var mayusculasAlInicio = partes.TakeWhile(EnMayusculas).Count();
            var mayusculasAlFinal = Enumerable.Reverse(partes).TakeWhile(EnMayusculas).Count();
            if (mayusculasAlInicio > 0 && mayusculasAlInicio < partes.Length)
            {
                fila.Apellido = string.Join(" ", partes.Take(mayusculasAlInicio));
                fila.Nombre = string.Join(" ", partes.Skip(mayusculasAlInicio));
            }
            else if (mayusculasAlFinal > 0 && mayusculasAlFinal < partes.Length)
            {
                fila.Nombre = string.Join(" ", partes.Take(partes.Length - mayusculasAlFinal));
                fila.Apellido = string.Join(" ", partes.Skip(partes.Length - mayusculasAlFinal));
            }
            else
            {
                var corte = nombrePrimero ? partes.Length - 1 : 1;
                var primeraParte = string.Join(" ", partes.Take(corte));
                var segundaParte = string.Join(" ", partes.Skip(corte));
                fila.Apellido = nombrePrimero ? segundaParte : primeraParte;
                fila.Nombre = nombrePrimero ? primeraParte : segundaParte;
                fila.AvisosLectura.Add("confirmar cuál es el apellido y cuál el nombre");
            }
        }

        private static bool EnMayusculas(string palabra) => palabra.Any(char.IsLetter) && !palabra.Any(char.IsLower);

        // ------------------------------------------------------------------ Fechas

        private static void ResolverFechas(List<Leida> leidas, bool mesPrimero)
        {
            // ¿Hay en el archivo alguna fecha que solo se pueda leer en el orden contrario al elegido?
            var mezclado = leidas.SelectMany(l => new[] { l.Nacimiento, l.Ingreso })
                .Any(t => t != null && Probar(t, mesPrimero) == null && Probar(t, !mesPrimero) != null);

            foreach (var leida in leidas)
            {
                leida.Fila.FechaNacimiento = Resolver(leida.Fila, "nacimiento", leida.Nacimiento, mesPrimero, mezclado);
                leida.Fila.FechaIngreso = Resolver(leida.Fila, "ingreso", leida.Ingreso, mesPrimero, mezclado);
            }
        }

        private static DateTime? Resolver(FilaImportada fila, string cual, string? texto, bool mesPrimero, bool mezclado)
        {
            if (texto == null) return null;
            if (DateTime.TryParseExact(texto, "yyyy-MM-dd", Inv, DateTimeStyles.None, out var exacta)) return exacta;

            var elegida = Probar(texto, mesPrimero);
            var contraria = Probar(texto, !mesPrimero);
            if (elegida != null)
            {
                if (mezclado && contraria != null && contraria != elegida)
                    fila.AvisosLectura.Add($"confirmar día y mes de la fecha de {cual} ({texto}); el archivo mezcla órdenes");
                return elegida;
            }
            if (contraria != null)
            {
                fila.NotasLectura.Add($"La fecha de {cual} ({texto}) estaba en el otro orden y se leyó así.");
                return contraria;
            }
            fila.AvisosLectura.Add($"no se entendió la fecha de {cual} ({texto})");
            return null;
        }

        private static DateTime? Probar(string texto, bool mesPrimero)
        {
            var m = Fecha.Match(texto);
            if (!m.Success) return null;
            var primero = int.Parse(m.Groups[1].Value, Inv);
            var segundo = int.Parse(m.Groups[2].Value, Inv);
            var anio = AnioCompleto(m.Groups[3].Value);
            var mes = mesPrimero ? primero : segundo;
            var dia = mesPrimero ? segundo : primero;
            if (anio < 1900 || anio > 2100 || mes < 1 || mes > 12 || dia < 1 || dia > DateTime.DaysInMonth(anio, mes)) return null;
            return new DateTime(anio, mes, dia);
        }

        private static int AnioCompleto(string texto)
        {
            var anio = int.Parse(texto, Inv);
            if (texto.Length > 2) return anio;
            return anio <= Reloj.Hoy.Year % 100 ? 2000 + anio : 1900 + anio;
        }

        private static string Iso(DateTime fecha) => fecha.ToString("yyyy-MM-dd", Inv);

        // ------------------------------------------------------------------ Utilidades

        private static void Agregar(List<Leida> leidas, Leida leida)
        {
            if (leidas.Count >= MaximoFilas)
                throw new InvalidOperationException($"El archivo tiene más de {MaximoFilas} trabajadores. Dividilo en partes.");
            leidas.Add(leida);
        }

        private static string? Opcional(string texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        private static string Normalizar(string texto)
        {
            var salida = new StringBuilder();
            foreach (var c in texto.Normalize(NormalizationForm.FormKD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                salida.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
            }
            return string.Join(" ", salida.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        private static Dictionary<string, string> CrearEncabezados()
        {
            var mapa = new Dictionary<string, string>();
            void Poner(string campo, params string[] titulos)
            {
                foreach (var titulo in titulos) mapa[titulo] = campo;
            }

            Poner("Apellido", "apellido", "apellidos");
            Poner("Nombre", "nombre", "nombres");
            Poner("Completo", "apellido y nombre", "apellidos y nombres", "apellido y nombres", "apellido nombre", "apellidos nombres", "nombre completo", "trabajador", "empleado", "obrero");
            Poner("CompletoNombrePrimero", "nombre y apellido", "nombres y apellidos", "nombre apellido");
            Poner("DNI", "dni", "d n i", "documento", "nro documento", "nro de documento", "numero de documento", "n documento", "no documento", "nro dni");
            Poner("CUIL", "cuil", "c u i l", "cuit", "cuil cuit", "cuit cuil", "nro cuil", "nro de cuil");
            Poner("Nacimiento", "fecha de nacimiento", "fecha nacimiento", "nacimiento", "fec nac", "fecha nac", "fecha de nac", "f nac", "f nacimiento", "f de nacimiento");
            Poner("Legajo", "legajo", "nro legajo", "nro de legajo", "numero de legajo", "n legajo", "no legajo");
            Poner("Sector", "sector", "area");
            Poner("Puesto", "puesto", "cargo", "categoria", "oficio", "funcion");
            Poner("Ingreso", "fecha de ingreso", "fecha ingreso", "ingreso", "fecha de alta", "alta");
            Poner("Observaciones", "observaciones", "observacion", "obs", "notas", "nota");
            return mapa;
        }
    }
}
