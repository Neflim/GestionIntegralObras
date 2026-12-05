namespace GestionIntegralObras.Web.ViewModels.Personal
{
    /// <summary>Un trabajador leído de un archivo, antes de guardarlo.</summary>
    public class FilaImportada
    {
        public int Numero { get; set; }
        public string Original { get; set; } = string.Empty;
        public string Apellido { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string DNI { get; set; } = string.Empty;
        public string? CUIL { get; set; }
        public DateTime? FechaNacimiento { get; set; }
        public DateTime? FechaIngreso { get; set; }
        public string? Legajo { get; set; }
        public string? Sector { get; set; }
        public string? Puesto { get; set; }
        public string? Observaciones { get; set; }

        // Lo que se notó al leer el archivo
        public List<string> AvisosLectura { get; set; } = new();
        public List<string> NotasLectura { get; set; } = new();

        // Resultado de la revisión contra la base de datos
        public List<string> Errores { get; set; } = new();
        /// <summary>Se guardan en las observaciones del trabajador para revisarlos después.</summary>
        public List<string> Avisos { get; set; } = new();
        public List<string> Notas { get; set; } = new();
        public bool YaCargado { get; set; }

        public bool SePuedeImportar => !YaCargado && Errores.Count == 0;
    }

    public class ImportacionViewModel
    {
        public string NombreArchivo { get; set; } = string.Empty;
        public List<FilaImportada> Filas { get; set; } = new();
        public List<string> LineasIgnoradas { get; set; } = new();
        /// <summary>Las filas en formato JSON, para no tener que volver a subir el archivo al confirmar.</summary>
        public string Datos { get; set; } = string.Empty;
    }
}
