# Sistema Web Integral de Gestión de Personal, Pañol, Materiales y Viandas

Aplicación web administrativa desarrollada en **C#**, **ASP.NET Core MVC (.NET 8)**, **ADO.NET puro** (`Microsoft.Data.SqlClient`) y **Microsoft SQL Server**, diseñada para empresas de plomería, construcción, mantenimiento e infraestructura para obras públicas.

## Arquitectura del Proyecto

El proyecto implementa una arquitectura **MVC con separación estricta por capas** e Inyección de Dependencias nativa de .NET 8 (sin Entity Framework ni ORM):

- **Controllers/**: Reciben las solicitudes HTTP, validan los `ViewModels` y delegan la lógica a los servicios. No contienen SQL ni reglas de negocio.
- **Models/**: Entidades de dominio organizadas por módulo (`Personal`, `Asistencia`, `Herramientas`, `Materiales`, `Categorias`, `UnidadesMedida`, `Movimientos`, `Obras`, `Viandas`, `Usuarios`).
- **ViewModels/**: Objetos dedicados a la vista y formularios, separados de las entidades de dominio.
- **Data/**: `ConfiguracionBaseDatos.cs` y `Conexion.cs` para la gestión centralizada de conexiones `SqlConnection`.
- **Repositories/**: Acceso a datos con **ADO.NET puro**, consultas SQL 100% parametrizadas y **transacciones SQL (`SqlTransaction` + `UPDLOCK`)** para garantizar integridad en inventario de herramientas, materiales y viandas.
- **Services/**: Reglas de negocio, validaciones, auditoría y exportación a **Excel (`ClosedXML`)** y **PDF (`QuestPDF`)**.
- **Views/ y wwwroot/**: Interfaz responsive con **Bootstrap 5**, Bootstrap Icons, CSS personalizado, JavaScript y logotipo corporativo editable en `wwwroot/images/logo-empresa.svg`.
- **Database/**: Scripts SQL (`BaseDeDatosDemo.sql` y `RestablecerAdmin.sql`).

## Requisitos Previos

- **Visual Studio 2022** (v17.8 o superior) con carga de trabajo *Desarrollo de ASP.NET y web*.
- **.NET 8 SDK**.
- **Microsoft SQL Server** (Express, Developer o Standard) y SQL Server Management Studio (SSMS).

## Instalación y Puesta en Marcha

1. **Clonar el repositorio** y abrir `GestionIntegralObras.sln` en Visual Studio 2022.
2. **Crear la base de datos**: en SSMS, ejecutar completo `GestionIntegralObras.Web/Database/BaseDeDatosDemo.sql`. Crea la base `GestionIntegralObrasDB_Demo` con las tablas y datos de prueba (12 trabajadores, obras, herramientas, materiales, asistencias y viandas). Todos los datos son inventados.
3. **Revisar la cadena de conexión** en `appsettings.json` y `appsettings.Development.json`. Viene configurada para `localhost\SQLEXPRESS`; cambiarla si el servidor tiene otro nombre.
4. **Ejecutar**: en Visual Studio, `F5` (o `dotnet run` desde `GestionIntegralObras.Web/`).

## Acceso

Los usuarios de prueba usan la contraseña **`Admin123!`**. Cambiala después del primer ingreso con el botón **Mi contraseña** (arriba a la derecha).

| Usuario | Rol |
| :--- | :--- |
| `admin` | Administrador |
| `personal` | Encargado de personal |
| `panol` | Encargado de pañol |
| `materiales` | Responsable de materiales |
| `viandas` | Responsable de viandas |
| `supervisor` | Supervisor |

Si se pierde la contraseña del administrador, ejecutar `Database/RestablecerAdmin.sql`: vuelve a dejarla en `Admin123!`.

## Uso rápido de Viandas

1. Elegir día y turno y presionar **Iniciar control de viandas**.
2. Cargar cuántas viandas llegaron.
3. Por cada trabajador: **Entregada**, **No le corresponde** o **Problema** (requiere nota). **Deshacer** lo vuelve a pendiente.
4. Al terminar, **Cerrar el día**. Solo un administrador puede reabrirlo.

## Exportar a PDF y Excel

En **Reportes** se elige el reporte y los filtros, y después **Ver en pantalla**, **Descargar Excel**, **Ver PDF** (se abre en otra pestaña) o **Descargar PDF**. Los archivos descargados quedan en la carpeta Descargas del navegador (`Ctrl + J`).

## Publicación en Producción (IIS / Windows Server)

1. En Visual Studio, clic derecho sobre `GestionIntegralObras.Web` > **Publicar**.
2. Seleccionar destino **Carpeta** o **IIS**, configuración **Release**, marco **net8.0**.
3. Asegurarse de tener instalado el **ASP.NET Core 8.0 Hosting Bundle** en el servidor IIS y configurar la cadena de conexión de producción en `appsettings.json` o variables de entorno.
