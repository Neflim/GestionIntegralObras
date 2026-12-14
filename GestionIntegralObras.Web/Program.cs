using GestionIntegralObras.Web.Controllers.Api;
using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Repositories;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services;
using GestionIntegralObras.Web.Services.Importacion;
using GestionIntegralObras.Web.Services.Interfaces;
using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews(options =>
{
    // Los avisos de datos vacíos o mal escritos salen en español
    var mensajes = options.ModelBindingMessageProvider;
    mensajes.SetValueMustNotBeNullAccessor(_ => "Falta completar un número o una fecha.");
    mensajes.SetValueMustBeANumberAccessor(campo => $"{campo} tiene que ser un número.");
    mensajes.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"'{valor}' no es un valor válido para {campo}.");
    mensajes.SetValueIsInvalidAccessor(valor => $"'{valor}' no es un valor válido.");
})
.ConfigureApiBehaviorOptions(options =>
{
    // La API del celular responde los datos mal cargados con el mismo formato que el resto de sus errores
    options.InvalidModelStateResponseFactory = contexto =>
    {
        var mensaje = contexto.ModelState.Values.SelectMany(v => v.Errors)
            .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Hay un dato que no es válido." : e.ErrorMessage)
            .FirstOrDefault() ?? "Hay un dato que no es válido.";
        return new BadRequestObjectResult(new ErrorDto(mensaje, "datos_invalidos"));
    };
});

// Capa de Datos (ADO.NET)
builder.Services.AddSingleton<ConfiguracionBaseDatos>();
builder.Services.AddScoped<Conexion>();

// Repositorios (Inyección de Dependencias)
builder.Services.AddScoped<IPersonalRepository, PersonalRepository>();
builder.Services.AddScoped<IAsistenciaRepository, AsistenciaRepository>();
builder.Services.AddScoped<IHerramientasRepository, HerramientasRepository>();
builder.Services.AddScoped<IMaterialesRepository, MaterialesRepository>();
builder.Services.AddScoped<IMovimientosMaterialesRepository, MovimientosMaterialesRepository>();
builder.Services.AddScoped<IObrasRepository, ObrasRepository>();
builder.Services.AddScoped<IViandasRepository, ViandasRepository>();
builder.Services.AddScoped<IUsuariosRepository, UsuariosRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.AddScoped<IOperacionesAppRepository, OperacionesAppRepository>();

// Servicios de Negocio (Inyección de Dependencias)
builder.Services.AddScoped<IPersonalService, PersonalService>();
builder.Services.AddScoped<IAsistenciaService, AsistenciaService>();
builder.Services.AddScoped<IPanolService, PanolService>();
builder.Services.AddScoped<IMaterialesService, MaterialesService>();
builder.Services.AddScoped<IObrasService, ObrasService>();
builder.Services.AddScoped<IViandasService, ViandasService>();
builder.Services.AddScoped<IReportesService, ReportesService>();

// Protección del ingreso (un solo contador para toda la aplicación)
builder.Services.AddSingleton<ProtectorIngreso>();

// Hora de la obra (appsettings.json, "Reloj:ZonaHoraria"; por defecto Argentina), sea cual sea la del servidor
Reloj.Configurar(builder.Configuration);

// Claves que cifran las sesiones de la web y los tokens del celular. Se guardan en una carpeta
// del sitio para que un reinicio del hosting no deje a todos afuera. Nunca se suben al repo.
var carpetaClaves = builder.Configuration["Sesiones:CarpetaClaves"];
if (string.IsNullOrWhiteSpace(carpetaClaves)) carpetaClaves = "App_Data/ClavesSesion";
if (!Path.IsPathRooted(carpetaClaves)) carpetaClaves = Path.Combine(builder.Environment.ContentRootPath, carpetaClaves);
builder.Services.AddDataProtection()
    .SetApplicationName("GestionIntegralObras")
    .PersistKeysToFileSystem(new DirectoryInfo(carpetaClaves));

// Turnos de viandas de esta obra (appsettings.json, "Viandas:Turnos"; por defecto solo Almuerzo)
TurnosViandas.Configurar(builder.Configuration);

// Reglas de contraseñas (las usan la web y la API del celular)
builder.Services.AddScoped<ClavesService>();

// API del celular: comprueba en cada pedido que el token siga valiendo
builder.Services.AddScoped<ValidadorTokenApi>();
// API del celular: lo que se reenvía después de un corte de señal no se carga dos veces
builder.Services.AddScoped<OperacionUnicaApi>();

// Copias de seguridad
builder.Services.AddScoped<CopiaSeguridadService>();

// Importación de trabajadores desde Excel o PDF
builder.Services.AddScoped<ImportadorTrabajadores>();

// Autenticación por Cookies y Autorización por Roles
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Usuarios/Login";
        options.AccessDeniedPath = "/Usuarios/AccesoDenegado";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnValidatePrincipal = ValidadorSesion.ValidarAsync;
    })
    // Tokens para la app del celular (vienen con .NET 8, no hace falta otro paquete).
    // Solo los usan las rutas /api; la web sigue con la cookie.
    .AddBearerToken(options =>
    {
        options.BearerTokenExpiration = TimeSpan.FromHours(8);   // una jornada de trabajo
        options.RefreshTokenExpiration = TimeSpan.FromDays(14);  // después hay que volver a escribir la contraseña
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Cabeceras básicas de protección del navegador
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    await next(context);
});

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

// Quien entró con la contraseña inicial no puede usar el sistema hasta cambiarla
app.Use(async (context, next) =>
{
    var ruta = context.Request.Path;
    // La API del celular tiene su propio control (ValidadorTokenApi) y nunca redirige a una página
    if (!ruta.StartsWithSegments("/api") && context.User.HasClaim(c => c.Type == SeguridadIngreso.ClaimCambiarClave)
        && !ruta.StartsWithSegments("/Usuarios/CambiarPassword")
        && !ruta.StartsWithSegments("/Usuarios/Logout")
        && !ruta.StartsWithSegments("/Home/Error"))
    {
        context.Response.Redirect($"{context.Request.PathBase}/Usuarios/CambiarPassword");
        return;
    }
    await next(context);
});

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
