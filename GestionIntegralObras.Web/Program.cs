using GestionIntegralObras.Web.Data;
using GestionIntegralObras.Web.Repositories;
using GestionIntegralObras.Web.Repositories.Interfaces;
using GestionIntegralObras.Web.Services;
using GestionIntegralObras.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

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

// Autenticación por Cookies y Autorización por Roles
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Usuarios/Login";
        options.AccessDeniedPath = "/Usuarios/AccesoDenegado";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
