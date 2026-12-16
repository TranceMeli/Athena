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
    public const int PasswordHashIterations = 210_000;

    public static IServiceCollection AddIdentityFeature(this IServiceCollection services)
    {
        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // Length instead of character classes (NIST): at least 12 characters.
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
            .AddPasswordValidator<WeakPasswordValidator>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AthenaDbContext>()
            .AddDefaultTokenProviders();

        // Links for email confirmation and reset are valid for 24 hours.
        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromHours(24));

        // PBKDF2-HMAC-SHA512: OWASP recommends at least 210,000 iterations (Identity's default is 100,000).
        // Older hashes are replaced automatically at the next sign-in.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = PasswordHashIterations);

        services.AddSingleton<TokenService>();
        services.AddSingleton<AuthCookies>();
        services.AddScoped<SessionService>();
        services.AddScoped<TotpVerifier>();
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

        // Leave claim names unchanged (sub, sid, role) instead of mapping them to long Microsoft URIs.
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
            // Own time source (TimeProvider), so that tests can set the time forward.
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
            // The access token comes from the HttpOnly cookie, never from a header or storage.
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies.TryGetValue(cookies.AccessName, out var token) ? token : null;
                return Task.CompletedTask;
            },

            // Immediate revocation: the token is valid only as long as its session has not been revoked.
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
