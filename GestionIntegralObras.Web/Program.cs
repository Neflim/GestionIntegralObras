using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Helpers;
using GestionIntegralObras.Web.Repositories;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services;
using GestionIntegralObras.Web.Services.Importacion;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.Cookies;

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
    if (context.User.HasClaim(c => c.Type == SeguridadIngreso.ClaimCambiarClave)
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
