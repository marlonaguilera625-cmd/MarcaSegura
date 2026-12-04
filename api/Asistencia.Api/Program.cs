using System.Text.Json.Serialization;
using Asistencia.Api.Security;
using Asistencia.Application;
using Asistencia.Infrastructure;
using Asistencia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

if (args is ["--reset-demo-passwords"])
{
    if (!builder.Environment.IsDevelopment())
    {
        Console.Error.WriteLine("El restablecimiento de cuentas de prueba requiere el entorno Development.");
        Environment.ExitCode = 1;
        return;
    }

    var secrets = new ConfigurationBuilder()
        .AddUserSecrets<Program>(optional: true)
        .Build();
    var password = secrets["Demo:Password"];
    if (string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 1024)
    {
        Console.Error.WriteLine("Configura Demo:Password en los secretos de usuario de Asistencia.Api con una contraseña de 12 a 1024 caracteres.");
        Environment.ExitCode = 1;
        return;
    }

    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddApiAuthentication(builder.Configuration);
    await using var commandApp = builder.Build();
    await using var scope = commandApp.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DemoSeed>().RestablecerPasswordsAsync(password);
    Console.WriteLine("Se restablecieron las contraseñas de las cinco cuentas de demostración.");
    return;
}

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<SitioService>();
builder.Services.AddScoped<HistorialService>();
builder.Services.AddScoped<MarcacionService>();
builder.Services.AddScoped<SupervisorService>();
builder.Services.AddApiAuthentication(builder.Configuration);
builder.Services.AddAuthorization();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo { Title = "Marca Segura", Version = "v1" });
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        });
        options.OperationFilter<SwaggerBearerOperationFilter>();
    });
}

var app = builder.Build();

if (args is ["--migrate"] or ["--seed-demo"])
{
    await using var scope = app.Services.CreateAsyncScope();
    if (args[0] == "--migrate")
    {
        await scope.ServiceProvider.GetRequiredService<AsistenciaDbContext>().Database.MigrateAsync();
    }
    else
    {
        if (!app.Environment.IsDevelopment())
            throw new InvalidOperationException("Los datos de prueba requieren el entorno Development.");

        var password = app.Configuration["Demo:Password"]
            ?? throw new InvalidOperationException("Configura Demo:Password para crear las cuentas de prueba.");
        await scope.ServiceProvider.GetRequiredService<DemoSeed>().AplicarAsync(password);
    }
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers().RequireAuthorization();

app.Run();
