# Sistema Web Integral de Gestión de Personal, Pañol, Materiales y Viandas

Aplicación web administrativa desarrollada en **C#**, **ASP.NET Core MVC (.NET 10)**, **ADO.NET puro** (`Microsoft.Data.SqlClient`) y **Microsoft SQL Server**, diseñada para empresas de plomería, construcción, mantenimiento e infraestructura para obras públicas.

## Arquitectura del Proyecto

El proyecto implementa una arquitectura **MVC con separación estricta por capas** e Inyección de Dependencias nativa de .NET (sin Entity Framework ni ORM):

- **Controllers/**: Reciben las solicitudes HTTP, validan los `ViewModels` y delegan la lógica a los servicios. No contienen SQL ni reglas de negocio.
- **Models/**: Entidades de dominio organizadas por módulo (`Personal`, `Asistencia`, `Herramientas`, `Materiales`, `Categorias`, `UnidadesMedida`, `Movimientos`, `Obras`, `Viandas`, `Usuarios`).
- **ViewModels/**: Objetos dedicados a la vista y formularios, separados de las entidades de dominio.
- **Data/**: `ConfiguracionBaseDatos.cs` y `Conexion.cs` para la gestión centralizada de conexiones `SqlConnection`.
- **Repositories/**: Acceso a datos con **ADO.NET puro**, consultas SQL 100% parametrizadas y **transacciones SQL (`SqlTransaction` + `UPDLOCK`)** para garantizar integridad en inventario de herramientas, materiales y viandas.
- **Services/**: Reglas de negocio, validaciones, auditoría y exportación a **Excel (`ClosedXML`)** y **PDF (`QuestPDF`)**.
- **Views/ y wwwroot/**: Interfaz responsive con **Bootstrap 5**, Bootstrap Icons, CSS personalizado y JavaScript, con modo claro y oscuro.

Desarrollado con el apoyo de **Claude** (Anthropic) como asistente de programación.
- **Database/**: Scripts SQL (`BaseDeDatosDemo.sql`, `RestablecerAdmin.sql` y `Esquema.sql`, que la aplicación usa para armar las copias de seguridad).

## Requisitos Previos

- **Visual Studio 2026** (o posterior) con carga de trabajo *Desarrollo de ASP.NET y web*. Visual Studio 2022 no tiene soporte para .NET 10; la edición Community es gratis y se instala al lado de la 2022.
- **.NET 10 SDK** (viene con Visual Studio 2026).
- **Microsoft SQL Server** (Express, Developer o Standard) y SQL Server Management Studio (SSMS).
- **Internet en la primera compilación**: se descargan los paquetes NuGet y Bootstrap (ver *Uso sin internet*).

## Instalación y Puesta en Marcha

1. **Clonar el repositorio** y abrir `GestionIntegralObras.sln` en Visual Studio 2026.
2. **Crear la base de datos**: en SSMS, ejecutar completo `GestionIntegralObras.Web/Database/BaseDeDatosDemo.sql`. Crea la base `GestionIntegralObrasDB_Demo` con las tablas y datos de prueba (12 trabajadores, obras, herramientas, materiales, asistencias y viandas). Todos los datos son inventados.
3. **Revisar la cadena de conexión** en `appsettings.json` y `appsettings.Development.json`. Viene configurada para `localhost\SQLEXPRESS`; cambiarla si el servidor tiene otro nombre.
4. **Ejecutar**: en Visual Studio, `F5` (o `dotnet run` desde `GestionIntegralObras.Web/`).

## Acceso

Los usuarios de prueba usan la contraseña **`Admin123!`**. En el primer ingreso el sistema obliga a cambiarla por una propia.

| Usuario | Rol |
| :--- | :--- |
| `admin` | Administrador |
| `personal` | Encargado de personal |
| `panol` | Encargado de pañol |
| `materiales` | Responsable de materiales |
| `viandas` | Responsable de viandas |
| `supervisor` | Supervisor |

Si se pierde la contraseña del administrador, ejecutar `Database/RestablecerAdmin.sql`: vuelve a dejarla en `Admin123!` (al entrar pide cambiarla).

## Seguridad de ingreso

- Quien entra con la contraseña inicial no puede usar el sistema hasta cambiarla.
- Después de 5 intentos fallidos con un usuario desde un mismo equipo hay que esperar 15 minutos (el tope por equipo es de 30). El contador se reinicia si se reinicia la aplicación.
- Si a un usuario se le cambia la contraseña o el rol, o se lo desactiva, sus sesiones abiertas dejan de valer.
- En **Usuarios** (solo administrador) se marca quién sigue con la contraseña inicial.

## Copias de seguridad

En **Administración > Copias de seguridad** el administrador descarga un ZIP con:

- `restaurar.sql`: vuelve a armar la base completa. Se ejecuta en una base **nueva y vacía**.
- `datos.xlsx`: los datos para consultar en Excel (sin contraseñas).
- `LEEME.txt`: los pasos para restaurar.

Conviene descargarla al menos una vez por semana, probar una restauración y, además, activar las copias que ofrezca el hosting. El ZIP contiene datos personales: no subirlo a GitHub ni compartirlo.

## Importar trabajadores

En **Personal > Importar desde Excel o PDF**:

- **Excel (.xlsx)**: lo más confiable. Hay una planilla modelo para descargar. Necesita apellido y nombre, y DNI o CUIL.
- **PDF**: debe tener texto (no una foto o escaneo), con un trabajador por renglón.
- Antes de guardar se muestra una vista previa. Los que ya están cargados se omiten y los datos dudosos quedan anotados como `REVISAR` en las observaciones.

## Códigos automáticos

Los asigna el sistema al guardar y no se editan: materiales `MAT-001`, herramientas `HER-001` y obras `OBR-2026-01` (numeradas por año de inicio). Se toma el número más alto usado y se suma uno. Los códigos que ya estaban cargados no cambian.

## Edición y correcciones

- **Materiales, herramientas, obras y usuarios** se editan con el botón **Editar** de cada fila. Un material se da de baja o se reactiva cambiando su estado; la unidad de medida no se puede cambiar si ya tiene movimientos.
- **Herramientas dañadas**: en la edición se registran como reparadas (vuelven a estar disponibles) o descartadas (se restan del total). Las categorías se crean en **Categorías Herr.**
- **Asistencia mal cargada**: el administrador y el encargado de personal pueden **Corregir** un registro o marcar varios y **Borrar los marcados**. Siempre pide un motivo, y la auditoría guarda lo que decía antes.
- **Movimientos de stock** muestra los últimos 30 días; **Ver todo el historial** quita el límite.
- Al dar de baja a un trabajador que no devolvió herramientas, el sistema avisa.

## Reportes por rol

Administrador y supervisor ven todos. El encargado de personal ve asistencias y personal; el de viandas, los tres de viandas; el de pañol, las entregas de herramientas; el de materiales, bajo stock y movimientos.

## Diseño y modo oscuro

- Colores azul y naranja, con el menú agrupado en **Día a día**, **Pañol y stock** y **Gestión**.
- El botón **Modo oscuro / Modo claro** de la barra superior cambia el tema y lo recuerda en ese navegador. La primera vez usa el modo del dispositivo.
- En el celular el menú se abre con el botón de las tres rayas y las tablas se ven como tarjetas, con botones más grandes.
- Los colores están en `wwwroot/css/site.css`, al principio del archivo.

## Uso rápido de Viandas

1. Elegir día y turno y presionar **Iniciar control de viandas**.
2. Cargar cuántas viandas llegaron.
3. Por cada trabajador: **Entregada**, **No le corresponde** o **Problema** (requiere nota). **Deshacer** lo vuelve a pendiente.
4. Al terminar, **Cerrar el día**. Solo un administrador puede reabrirlo.

## Resumen mensual de viandas

En **Reportes** elegir *Viandas: resumen mensual por trabajador* (o el botón **Resumen del mes** en Viandas). Muestra por persona las viandas entregadas por turno, el total y los días, y se puede descargar en Excel o PDF.

## Turnos de viandas

En la obra hay un solo turno: **Almuerzo**. Está configurado en `appsettings.json`:

```json
"Viandas": { "Turnos": [ "Almuerzo" ] }
```

Con un único turno, la web y la app no muestran el selector. Si algún día hace falta otro, se agrega a esa lista (valen `Desayuno`, `Almuerzo`, `Merienda` y `Cena`) y el selector vuelve a aparecer. Los días ya cargados con un turno que se sacó no se borran: siguen contando en los reportes, y en el resumen mensual aparece su columna si hay datos de ese turno.

## App del celular (API)

La app Android no se conecta a SQL Server: usa una API dentro de esta misma web (`Controllers/Api/`), con los mismos servicios, reglas y roles que las pantallas.

- **Ingreso:** `POST /api/sesion/ingresar` con usuario y contraseña devuelve un token, que vale 8 horas y se renueva sin contraseña durante 14 días con `POST /api/sesion/renovar`. Rigen las mismas reglas que en la web: bloqueo por intentos fallidos y cambio obligatorio de la contraseña inicial. Si al usuario se le cambia la contraseña o el rol, o se lo desactiva, sus tokens dejan de valer.
- **Viandas** (`/api/viandas`): ver el día, iniciar, marcar entregas, cargar recibidas y cerrar. Reabrir un día queda en la web.
- **Asistencia** (`/api/asistencia`): ver el día, registrar entradas, presentes de todos y salidas. Corregir o borrar con motivo queda en la web.
- **Pañol** (`/api/panol`): entregas pendientes, entrega nueva y devoluciones.
- A los trabajadores la API los manda solo con id, nombre, legajo y sector: nunca con DNI, CUIL ni fecha de nacimiento.
- **Envíos repetidos:** cada cambio que manda el celular lleva un código único, en el encabezado `X-Operacion-Id`. Si se cortó la señal justo cuando la web contestaba, la app lo reenvía con el mismo código, y la web devuelve la misma respuesta sin cargarlo de nuevo (por ejemplo, una entrega de pañol no se duplica). Los códigos se guardan en la tabla `OperacionesApp` y se borran solos a los 30 días.
- Viandas acepta la hora en que se marcó en el celular, así una vianda marcada sin señal queda con su hora y no con la del momento en que llegó.

**Actualizar una base existente:** para la app sin señal hace falta la tabla `OperacionesApp`. Se agrega ejecutando `Database/ActualizarBase-AppSinSenal.sql` en SSMS (si la base no se llama `GestionIntegralObrasDB_Demo`, hay que cambiar el nombre en la línea `USE`). No cambia nada de lo que ya existe y se puede ejecutar más de una vez. Mientras no se ejecute, la app muestra «Falta actualizar la base de datos». Las bases nuevas, creadas con `Esquema.sql` o `BaseDeDatosDemo.sql`, ya la traen.

**Probar con el celular en la misma red Wi-Fi:**

1. Ejecutar `herramientas/abrir-puerto-celular.cmd` (doble clic). Abre el puerto 5280 en el firewall, solo para redes privadas, y muestra la dirección que hay que poner en la app. `cerrar-puerto-celular.cmd` lo vuelve a cerrar.
2. En Visual Studio, iniciar con el perfil **Celular (Wi-Fi)**.
3. Para probar la API sin el celular, abrir `GestionIntegralObras.Web/Api.http` en Visual Studio y enviar los pedidos.

`pruebas/probar_api.py` prueba la API completa contra una base demo **recién creada**. Cambia las contraseñas de prueba y carga datos, así que nunca hay que correrla contra una base real.

En cada push, GitHub Actions (`.github/workflows/web.yml`) compila la web, levanta SQL Server con la base demo y corre esa prueba. El resultado se ve en la pestaña **Actions** del repositorio.

## App Android (`android/`)

La app está hecha en Kotlin con Jetpack Compose, con la misma estructura y las mismas versiones que Cuentas Claras y la Mezcladora (AGP 9.5.3, Kotlin 2.4.21, Compose BOM 2026.12.00, Gradle 9.9.4). Tiene los colores de la web, en modo claro y oscuro, y no lleva el logo ni el nombre de ninguna empresa.

Hay dos versiones, que se pueden tener instaladas a la vez:

| Versión | Nombre en el celular | Se conecta a |
| :--- | :--- | :--- |
| **prueba** | Obras (prueba), ícono naranja | La PC en el mismo Wi-Fi, por http (`http://IP-de-la-PC:5280`) |
| **final** | Gestión Obras, ícono azul | La web hosteada, solo por https |

- Se ingresa con el mismo usuario y contraseña de la web. El menú muestra solo lo que permite el rol de cada usuario.
- **Viandas:** se elige el día y el turno, se inicia el control, se marca a cada trabajador (con un botón rápido «Entregar» o eligiendo el estado y una nota), se cargan las viandas recibidas, se marcan todas las pendientes y se cierra el día. Reabrir un día queda en la web.
- **Asistencia:** muestra a quiénes falta cargar y a quiénes ya se cargó. Permite registrar presente con la hora del celular en un toque, o tardanza, ausente o justificado; también presentes a todos y la salida. Corregir o borrar queda en la web.
- **Pañol:** muestra las herramientas sin devolver (o todas), registra devoluciones totales o parciales (en buen estado, dañada o perdida) y entregas nuevas, eligiendo herramienta, persona y obra con un buscador.
- Cada parte respeta el rol: el supervisor ve todo con la etiqueta «Solo consulta» y sin botones para cargar. Lo que no se puede deshacer fácil (cerrar el día, presentes a todos) pide confirmación.
- **Sin señal:**
  - La app muestra lo último que se vio de cada pantalla y avisa desde qué hora.
  - Lo que se carga queda en «Sin enviar», marcado en cada fila, y se manda solo cuando vuelve la señal, en el orden en que se cargó. Se manda aunque la app esté cerrada (WorkManager); también hay un botón «Enviar ahora».
  - Las horas son las del momento en que se anotó. Si la web rechaza algo (por ejemplo, el día ya se cerró desde la web), queda marcado con el motivo para reintentarlo o descartarlo.
  - Iniciar el control de viandas e ingresar necesitan señal.
  - Si alguien sale de su usuario con cosas sin enviar, la app avisa antes, porque se pierden.
- La sesión queda guardada en el celular, con los tokens cifrados con el Keystore de Android. Si no hay señal al abrir la app, se muestra lo último guardado.
- Para compilarla: `cd android` y `./gradlew assemblePruebaDebug` (o `assembleFinalRelease`).
- Para correr las pruebas: `./gradlew testPruebaDebugUnitTest`. Con la variable `API_PRUEBA=http://127.0.0.1:5280` también prueba contra una web corriendo con la base demo, y maneja viandas, asistencia y pañol como lo haría la pantalla. **Esas pruebas cargan datos** (en días de hace 45 días o más), así que nunca hay que correrlas contra una base real.
- Para sacar capturas de las pantallas sin emulador: `./gradlew testPruebaDebugUnitTest -Pcapturas`. Quedan en `android/app/build/capturas/`. Con `API_PRUEBA` también saca las de viandas, asistencia y pañol con datos de la base demo.

La firma usa la misma clave que Cuentas Claras, con los secretos `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD` y `ANDROID_KEY_ALIAS` (alias `cuentasclaras`). Sin esos secretos, el APK se firma con una clave temporal.

## Uso sin internet

Al compilar, `libman.json` descarga Bootstrap y sus íconos a `wwwroot/lib`. Desde ese momento la aplicación usa esa copia local. Si la carpeta no existe, los toma de internet.

## Exportar a PDF y Excel

En **Reportes** se elige el reporte y los filtros, y después **Ver en pantalla**, **Descargar Excel**, **Ver PDF** (se abre en otra pestaña) o **Descargar PDF**. Los archivos descargados quedan en la carpeta Descargas del navegador (`Ctrl + J`).

## Publicación en Producción (IIS / Windows Server)

1. En Visual Studio, clic derecho sobre `GestionIntegralObras.Web` > **Publicar**.
2. Seleccionar destino **Carpeta** o **IIS**, configuración **Release**, marco **net10.0**.
3. Asegurarse de tener instalado el **ASP.NET Core 10.0 Hosting Bundle** en el servidor IIS y configurar la cadena de conexión de producción en `appsettings.json` o variables de entorno.

### Antes de publicar en internet

- **Cambiar la contraseña de todos los usuarios, o desactivar los que no se usen, antes de que la dirección sea accesible.** `Admin123!` es conocida: el primero que entre con ella puede quedarse con la cuenta.
- Compilar una vez en la PC y comprobar que exista `wwwroot/lib` antes de publicar.
- Usar **HTTPS** (certificado del hosting).
- Configurar la cadena de conexión del servidor en `appsettings.Production.json` (está en `.gitignore`: queda solo en la PC que publica) o con la variable de entorno `ConnectionStrings__DefaultConnection`, sin guardar contraseñas en el repositorio.
- Ejecutar `Database/RevisarAntesDePublicar.sql` sobre la base: muestra los usuarios activos que siguen con `Admin123!` (tiene que salir vacío).
- La fecha de "hoy" y las horas (asistencia, viandas, pañol, auditoría) salen de la hora de Argentina, no de la del servidor ni de la de SQL Server: un hosting en otro país o Azure SQL (siempre en UTC) no las corre. Para otra zona, cambiar `Reloj:ZonaHoraria` en `appsettings.json` (nombre IANA, por ejemplo `America/Argentina/Cordoba`). Si el nombre no existe, la web no arranca y lo dice.
- Las sesiones de la web y los tokens del celular se cifran con claves que la web guarda en `App_Data/ClavesSesion`, dentro del sitio, para que un reinicio del hosting no cierre todas las sesiones. Esa carpeta no se sube al repo y **no hay que borrarla al publicar**: en Visual Studio, en el perfil de publicación, dejar sin marcar *Quitar archivos adicionales en el destino* (o marcar *Excluir archivos de la carpeta App_Data*). Si se borra, todos vuelven a ingresar una vez. Para guardarlas en otra carpeta: `Sesiones:CarpetaClaves`.
- No usar la base de demostración como base real.

### Publicar en MonsterASP.NET (plan gratis, para pruebas y presentaciones)

El plan gratis tiene 1 sitio, 1 base SQL Server de 1 GB y 256 MB de RAM, servidores solo en Europa, sin copias automáticas y sin garantías. HTTPS se pide por ticket de soporte, después de la primera publicación.

**1. Preparar la base en la PC**
1. En SSMS, sobre la base local que se va a subir, ejecutar `Database/RevisarAntesDePublicar.sql`. Cambiar la contraseña o desactivar los usuarios que aparezcan, hasta que la primera lista salga vacía.
2. Abrir la web local como administrador, ir a **Copias** y descargar la copia (zip con `restaurar.sql`, `datos.xlsx` y `LEEME.txt`).

**2. Crear el sitio y la base en el panel**
1. Crear el sitio (dirección `*.runasp.net`) y la base MSSQL.
2. En la base: **Users > Remote access**, activar el acceso remoto para entrar con SSMS (servidor `dbXXXX.public.databaseasp.net`, autenticación SQL Server). Varios intentos fallidos bloquean la IP 24 horas.
3. En **Users > Connection string** copiar la cadena **Local access** (la que usa el sitio desde el mismo hosting).

**3. Cargar los datos**
1. En SSMS, conectado al hosting, elegir la base del hosting en la lista de bases (no `master`), abrir `restaurar.sql` y ejecutarlo completo. Tiene que terminar con *Restauración terminada correctamente*. Si algo falla, no guarda nada.
2. Ejecutar `RevisarAntesDePublicar.sql` también ahí y comparar las cantidades con las de la PC.

**4. Publicar desde Visual Studio**
1. Crear `GestionIntegralObras.Web/appsettings.Production.json` con la cadena del paso 2.3:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "pegar acá la cadena Local access del panel"
     }
   }
   ```
2. Compilar una vez en la PC (para que exista `wwwroot/lib`).
3. En el panel: **Deploy > Visual Studio access**, activar **WebDeploy** y descargar el perfil (`.publishSettings`).
4. En Visual Studio: clic derecho en el proyecto > **Publicar** > **Importar perfil** > elegir el archivo > **Publicar**. Web Deploy usa el puerto TCP 8172.
5. No marcar *Quitar archivos adicionales en el destino* (borraría `App_Data/ClavesSesion`).

**5. Comprobar**
1. Entrar a la dirección del sitio con un usuario, recorrer Viandas, Asistencia y Pañol.
2. En el administrador de archivos del panel, ver que exista `App_Data/ClavesSesion` con un archivo `.xml`.
3. En la app del celular (APK de prueba), **Ajustes > Cambiar servidor**: `http://<sitio>.runasp.net`.
4. Pedir HTTPS por ticket. Cuando esté activo, la web redirige todo a https: cambiar la dirección de la app a `https://<sitio>.runasp.net`.

Si después de publicar aparece un error 500.30, la web no pudo arrancar (ver la guía de MonsterASP sobre ese error). Los motivos más comunes son un error de escritura en `appsettings.Production.json` o una cadena de conexión equivocada.
