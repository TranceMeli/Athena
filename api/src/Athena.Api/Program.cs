using Athena.Api.Common.Configuration;
using Athena.Api.Common.Email;
using Athena.Api.Common.RateLimiting;
using Athena.Api.Common.Security;
using Athena.Api.Features.Conversations;
using Athena.Api.Features.Disciplines;
using Athena.Api.Features.Health;
using Athena.Api.Features.Identity;
using Athena.Api.Features.Media;
using Athena.Api.Features.Profiles;
using Athena.Api.Features.Social;
using Athena.Api.Features.Works;
using Athena.Api.Infrastructure.Email;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

// Einfacher Logger fuer Fehler beim Start. Bewusst kein Bootstrap-Logger: der laesst sich nur einmal
// pro Prozess "einfrieren" und liess parallel gestartete Hosts (Integrationstests) gelegentlich scheitern.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Flache Umgebungsvariablen aus deploy/.env.example (z. B. JWT_SIGNING_KEY) auf Konfigurationsschluessel abbilden.
    builder.Configuration.AddFlatEnvironmentVariables();

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(),
        preserveStaticLogger: true);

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
            "The database connection is missing. Set DB_CONNECTION (see deploy/.env.example) or ConnectionStrings:Default.");
    }

    builder.Services.AddSingleton(TimeProvider.System);

    builder.Services.AddDbContext<AthenaDbContext>(options => options
        .UseNpgsql(connectionString)
        .UseSnakeCaseNamingConvention());

    // Schluessel fuer E-Mail-/Reset-Token in der Datenbank, damit sie Neustarts und mehrere Instanzen ueberleben.
    builder.Services.AddDataProtection()
        .SetApplicationName("athena")
        .PersistKeysToDbContext<AthenaDbContext>();

    builder.Services.AddSingleton<IEmailSender, DevFileEmailSender>();
    builder.Services.AddAthenaRateLimiting(
        builder.Configuration.GetValue("Athena:RateLimits:AuthPerMinute", 10),
        builder.Configuration.GetValue("Athena:RateLimits:CommentsPerMinute", 10),
        builder.Configuration.GetValue("Athena:RateLimits:InquiriesPer10Minutes", 5));

    builder.Services.AddAthenaCsrf();
    builder.Services.AddIdentityFeature();
    builder.Services.AddProfilesFeature();
    builder.Services.AddDisciplinesFeature();
    builder.Services.AddMediaFeature();
    builder.Services.AddWorksFeature();
    builder.Services.AddSocialFeature();
    builder.Services.AddConversationsFeature();

    builder.Services.AddProblemDetails();
    builder.Services.AddOpenApi();

    var app = builder.Build();

    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseSerilogRequestLogging();
    app.UseAuthentication();
    app.UseRateLimiter(); // nach der Anmeldung, damit die Kommentar-Grenze je Nutzer greift

    app.UseAuthorization();
    app.UseAthenaCsrf();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi("/api/openapi/{documentName}.json");
    }

    app.MapHealthEndpoints();
    app.MapCsrfEndpoint();
    app.MapAuthEndpoints();
    app.MapProfileEndpoints();
    app.MapDisciplineEndpoints();
    app.MapMediaEndpoints();
    app.MapWorkEndpoints();
    app.MapCollectionEndpoints();
    app.MapSocialEndpoints();
    app.MapConversationsEndpoints();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "ATHENA failed to start");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}

return 0;

// Fuer WebApplicationFactory in den Integrationstests sichtbar machen.
public partial class Program;
