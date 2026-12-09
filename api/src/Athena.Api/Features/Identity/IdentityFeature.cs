using Athena.Api.Common.Authorization;
using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Athena.Api.Features.Identity;

public static class IdentityFeature
{
    public static IServiceCollection AddIdentityFeature(this IServiceCollection services)
    {
        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // Laenge statt Zeichenklassen (NIST): mindestens 12 Zeichen.
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 4;

                options.SignIn.RequireConfirmedEmail = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AthenaDbContext>()
            .AddDefaultTokenProviders();

        // Links zur E-Mail-Bestaetigung und zum Zuruecksetzen sind 24 Stunden gueltig.
        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromHours(24));

        services.AddSingleton<TokenService>();
        services.AddSingleton<AuthCookies>();
        services.AddScoped<SessionService>();
        services.AddScoped<IAccountStatus, AccountStatus>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AthenaOptions>, AuthCookies, TimeProvider>(ConfigureJwt);

        services.AddAuthorization(options =>
            options.AddPolicy(AuthPolicies.Admin, policy => policy.RequireRole(Roles.Admin).AddRequirements(new AdminMfaRequirement())));
        services.AddScoped<IAuthorizationHandler, AdminMfaHandler>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddHostedService<AuditPurgeService>();
        services.AddSingleton<IAuthorizationHandler, OwnerAuthorizationHandler>();

        return services;
    }

    private static void ConfigureJwt(
        JwtBearerOptions options, IOptions<AthenaOptions> athena, AuthCookies cookies, TimeProvider timeProvider)
    {
        var auth = athena.Value.Auth;

        // Claim-Namen unveraendert lassen (sub, sid, role) statt sie auf lange Microsoft-URIs abzubilden.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = auth.Issuer,
            ValidateAudience = true,
            ValidAudience = auth.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = TokenService.CreateKey(auth.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role",
            // Eigene Zeitquelle (TimeProvider), damit Tests die Zeit vorstellen koennen.
            LifetimeValidator = (notBefore, expires, _, parameters) =>
            {
                var now = timeProvider.GetUtcNow().UtcDateTime;
                return expires is not null
                    && expires.Value.Add(parameters.ClockSkew) > now
                    && (notBefore is null || notBefore.Value.Subtract(parameters.ClockSkew) <= now);
            },
        };

        options.Events = new JwtBearerEvents
        {
            // Das Access Token kommt aus dem HttpOnly-Cookie, nie aus einem Header oder Storage.
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies.TryGetValue(cookies.AccessName, out var token) ? token : null;
                return Task.CompletedTask;
            },

            // Sofortiger Widerruf: Das Token gilt nur, solange seine Sitzung nicht widerrufen wurde.
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.GetUserId();
                var sessionId = context.Principal?.GetSessionId();
                if (userId is null || sessionId is null)
                {
                    context.Fail("Token without user or session.");
                    return;
                }

                var sessions = context.HttpContext.RequestServices.GetRequiredService<SessionService>();
                if (!await sessions.IsSessionActiveAsync(
                        userId.Value, sessionId.Value, context.HttpContext.RequestAborted))
                {
                    context.Fail("Session revoked.");
                }
            },
        };
    }
}
