using Athena.Api.Common.Configuration;
using Athena.Api.Features.Health;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Flache Umgebungsvariablen aus deploy/.env.example (z. B. JWT_SIGNING_KEY) auf Konfigurationsschluessel abbilden.
    builder.Configuration.AddFlatEnvironmentVariables();

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    // Konfiguration validieren und beim Start abbrechen, wenn sie fehlt oder unsicher ist.
    builder.Services.AddSingleton<IValidateOptions<AthenaOptions>>(sp =>
        new AthenaOptionsValidator(sp.GetRequiredService<IHostEnvironment>().EnvironmentName));
    builder.Services.AddOptions<AthenaOptions>()
        .BindConfiguration(AthenaOptions.SectionName)
        .ValidateOnStart();

    var connectionString = builder.Configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Die Datenbankverbindung fehlt. Setze DB_CONNECTION (siehe deploy/.env.example) oder ConnectionStrings:Default.");
    }

    builder.Services.AddDbContext<AthenaDbContext>(options => options
        .UseNpgsql(connectionString)
        .UseSnakeCaseNamingConvention());

    builder.Services.AddProblemDetails();
    builder.Services.AddOpenApi();

    var app = builder.Build();

    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseSerilogRequestLogging();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi("/api/openapi/{documentName}.json");
    }

    app.MapHealthEndpoints();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "ATHENA konnte nicht gestartet werden");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}

return 0;

// Fuer WebApplicationFactory in den Integrationstests sichtbar machen.
public partial class Program;
