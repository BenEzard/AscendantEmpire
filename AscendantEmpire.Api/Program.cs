
using AscendantEmpire.Api.Authentication;
using AscendantEmpire.Api.HealthChecks;
using AscendantEmpire.Api.Middleware.ExceptionHandling;
using AscendantEmpire.Api.Options;
using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application;
using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Authentication;

using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using Serilog;
using Serilog.Events;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AscendantEmpire.Api
{
    public class Program
    {
        /// <summary>
        /// Tag marking a health check as part of readiness rather than liveness.
        /// </summary>
        /// <remarks>
        /// The readiness endpoint selects by this tag rather than by check name, so a second dependency — a cache, a file share — can join readiness by
        /// being registered with the tag, without the endpoint mapping below having to name it.
        /// </remarks>
        private const string _READINESS_TAG = "ready";

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Host.UseSerilog((ctx, lc) => lc.ReadFrom.Configuration(ctx.Configuration));

            // Add services to the container.

            builder.Services.AddControllers(options =>
            {
                // Use kebab-case for route parameters
                options.Conventions.Add(new RouteTokenTransformerConvention(new KebabCaseParameterTransformer()));

                // Remove in F-18. Drops the [DevelopmentOnly] controllers — currently just DevController — from the application model outside Development,
                // so their routes do not exist rather than merely refusing callers.
                if (builder.Environment.IsDevelopment() == false)
                {
                    options.Conventions.Add(new DevelopmentOnlyControllerConvention());
                }
            })
            .AddJsonOptions(options =>
            {
                // Serialize/deserialize enums by their name (e.g. "Classification") rather than the
                // default numeric value. The React frontend sends and reads enum *names* across the
                // whole app (TagType, ComponentType, etc.), so without this the names fail to bind and
                // ASP.NET returns a 400 before any handler runs.
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });

            // Development only, matching the UseSwagger branch further down.
            if (builder.Environment.IsDevelopment())
            {
                // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
                builder.Services.AddEndpointsApiExplorer();
                builder.Services.AddSwaggerGen(c =>
                {
                    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                    c.IncludeXmlComments(xmlPath);

                    // Add a "Authorize" button to Swagger UI so a bearer token can be pasted in and
                    // sent on protected endpoints while testing.
                    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                    {
                        Name = "Authorization",
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        In = ParameterLocation.Header,
                        Description = "Paste the JWT (without the 'Bearer ' prefix) returned by /auth/login.",
                    });

                    // Swashbuckle 10 takes a factory so the requirement can reference the document.
                    c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
                    {
                        {
                            // In Microsoft.OpenApi v2 a scheme is referenced by id via this reference type.
                            new OpenApiSecuritySchemeReference("Bearer", doc, null),
                            new List<string>()
                        }
                    });
                });

                // Exports to the Aspire Dashboard on the default OTLP endpoint, localhost:4317. Nothing fails when it isn't running.
                builder.Services.AddOpenTelemetry()
                    .ConfigureResource(resource => resource.AddService("AscendantEmpire.Api"))
                    .WithTracing(tracing => tracing
                        .AddSource(ApplicationTelemetry.SOURCE_NAME)
                        .AddAspNetCoreInstrumentation()
                        .AddSqlClientInstrumentation()
                        .AddOtlpExporter());
            }

            // Add CORS policy to allow requests from the React app (note line further down to set it up). The origins come from the "Cors" section rather
            // than a literal: which host the frontend is served from belongs to the deployment, so pinning one here made every new environment a code
            // change and a redeploy.
            //
            // A missing section binds to null rather than to an empty CorsSettings, so fall back to a default instance and let GetValidatedOrigins speak:
            // "no origins configured" is the same problem whether the section is absent or present and empty, and it already says what to set.
            CorsSettings corsSettings = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();

            // Validated here, at startup, for the reason set out on GetValidatedOrigins: a wrong origin list is invisible from the server's side, so the
            // alternative to failing fast is a frontend that silently cannot reach the API. Not registered with Configure<> — nothing injects
            // IOptions<CorsSettings>, because the policy is built once, here.
            string[] allowedOrigins = corsSettings.GetValidatedOrigins();

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowReactApp",
                    policy => policy.WithOrigins(allowedOrigins)
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    // AllowAnyHeader governs which *request* headers the browser may send. A response header stays invisible to JavaScript unless it is named
                    // here, so without this line the correlation id on an error response could be read by curl and Swagger but not by the app that needs it.
                    .WithExposedHeaders(GlobalExceptionHandler.CorrelationIdHeaderName));
            });

            // Auto-registers every request handler in the Application assembly, plus the mediator that dispatches to them.
            builder.Services.AddMediator(typeof(ApplicationStartup).Assembly);

            // Request validators and the pipeline behaviour that runs them are registered by AddApplicationServices below, alongside the requests they
            // validate.

            // Turns anything that escapes a handler into the { errors: [] } contract the frontend reads, instead of the framework default (a text/plain stack
            // trace in Development, an empty 500 in Production). Registered as a singleton by AddExceptionHandler, so it may only depend on singletons.
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

            builder.Services.AddApplicationServices();

            // Strongly-typed options for the Application layer.
            builder.Services.Configure<Application.Options.ExportSettings>(builder.Configuration.GetSection("ExportSettings"));
            builder.Services.Configure<Application.Options.ImportSettings>(builder.Configuration.GetSection("ImportSettings"));
            builder.Services.Configure<Application.Options.BackgroundProcessingSettings>(builder.Configuration.GetSection("BackgroundProcessingSettings"));
            builder.Services.Configure<Application.Options.GameSettings>(builder.Configuration.GetSection("GameSettings"));

            // Separate from the Jwt section below on purpose: that one holds what the Api decides about tokens (lifetimes, signing), while this holds
            // what the Application layer decides for itself about the sessions behind them — reuse tolerance and row retention.
            builder.Services.Configure<Application.Options.RefreshSessionSettings>(builder.Configuration.GetSection("RefreshSessionSettings"));

            // The base appsettings.json deliberately carries no connection string, so that no single machine's SQL Server becomes the silent fallback for
            // every environment. That only helps if a missing value is noticed: UseSqlServer accepts null and defers the failure to the first query, which
            // would surface as a broken request long after startup. Check it here instead, matching the fail-fast treatment Jwt:SigningKey gets below.
            string? databaseConnectionString = builder.Configuration.GetConnectionString("AscendantEmpireDatabase");

            if (string.IsNullOrWhiteSpace(databaseConnectionString))
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:AscendantEmpireDatabase is not configured. Set it via user-secrets, an environment variable "
                    + "(ConnectionStrings__AscendantEmpireDatabase), or the environment's appsettings file.");
            }

            builder.Services.AddDbContextFactory<AscendantEmpireContext>(options =>
                options.UseSqlServer(databaseConnectionString)
            );

            // --- Health checks -----------------------------------------------------------------
            // Registered after the context factory because the database check resolves it. Only the database is checked: liveness deliberately checks
            // nothing at all (see the endpoint mapping below), and nothing else this process depends on can fail independently of it.
            builder.Services.AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>(DatabaseHealthCheck.CHECK_NAME, tags: [_READINESS_TAG]);

            // --- Authentication ----------------------------------------------------------------
            // Bind the "Jwt" settings section and register the service that builds tokens.
            builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
            builder.Services.AddSingleton<ITokenService, JwtTokenService>();

            // Grants every permission to the configured administrator when nobody holds SystemPanel yet, so a
            // database with no administrator can still be administered. No-ops when the setting is blank.
            builder.Services.Configure<BootstrapSettings>(builder.Configuration.GetSection(BootstrapSettings.SectionName));
            builder.Services.AddHostedService<PermissionBootstrapService>();

            // Microsoft sign-in. The configuration manager caches Microsoft's signing keys and refetches them when the validator reports an unknown key.
            // With no MicrosoftSignIn section the endpoints answer 404, so dev machines and CI need nothing configured.
            builder.Services.Configure<MicrosoftSignInSettings>(builder.Configuration.GetSection(MicrosoftSignInSettings.SECTION_NAME));
            builder.Services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(_ => new ConfigurationManager<OpenIdConnectConfiguration>(
                "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration",
                new OpenIdConnectConfigurationRetriever(),
                new HttpDocumentRetriever { RequireHttps = true }));
            builder.Services.AddSingleton<IMicrosoftAccessTokenValidator, MicrosoftAccessTokenValidator>();

            JwtSettings jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
                ?? throw new InvalidOperationException("Missing 'Jwt' configuration section.");

            if (string.IsNullOrWhiteSpace(jwtSettings.SigningKey))
            {
                // Fail fast with a clear message rather than producing unverifiable tokens.
                throw new InvalidOperationException(
                    "Jwt:SigningKey is not configured. Set it via user-secrets or an environment variable.");
            }

            // Measured in bytes rather than characters, because that is what the algorithm sees and what its own error reports.
            int signingKeyBytes = Encoding.UTF8.GetByteCount(jwtSettings.SigningKey);

            if (signingKeyBytes < JwtSettings.MINIMUM_SIGNING_KEY_BYTES)
            {
                // Checked here because HS256 does not: a short key passes configuration binding and throws on the first token signed, which surfaces as a
                // failed login rather than a failed boot.
                throw new InvalidOperationException(
                    $"Jwt:SigningKey is {signingKeyBytes} bytes; HS256 needs at least {JwtSettings.MINIMUM_SIGNING_KEY_BYTES}. "
                    + "Set a longer one via user-secrets or an environment variable.");
            }

            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    // Validate everything we put into the token so a tampered or foreign token is rejected.
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwtSettings.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwtSettings.Audience,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
                        ValidateLifetime = true,
                        // Don't grant the usual 5-minute grace period on expiry.
                        ClockSkew = TimeSpan.Zero,
                    };
                });

            // Deny by default. Without a fallback policy ASP.NET treats an action with no [Authorize] attribute as anonymous, which is how most of the API
            // ended up publicly writable. Anything genuinely public now has to opt out in the open with [AllowAnonymous] — currently only register, login,
            // refresh and the Microsoft sign-in pair on AuthController, since you can't require a token to ask for one.
            builder.Services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();

                // One policy per permission, named after the enum member, so a controller can say
                // [Authorize(Policy = nameof(PermissionType.MapEditor))] and get a compile-checked name rather than a
                // string literal. Registering them in a loop means a new enum member can never be forgotten here.
                foreach (PermissionType permission in Enum.GetValues<PermissionType>())
                {
                    options.AddPolicy(permission.ToString(),
                        policy => policy.RequireClaim(AuthClaimTypes.Permission, permission.ToString()));
                }
            });

            var app = builder.Build();

            // Configure the HTTP request pipeline.

            // Outside the exception handler, so a failed request is logged with the status the client received.
            app.UseSerilogRequestLogging(options => options.GetLevel = GetRequestLogLevel);

            // Ahead of everything but request logging, so it wraps every middleware below it as well as the endpoints themselves. Keeping UseCors inside it
            // is what lets the browser read an error response at all: the CORS middleware applies its headers from an OnStarting callback, and that callback
            // survives the Response.Clear() the exception handling middleware performs before it hands over.
            //
            // The options object is not optional. UseExceptionHandler() throws at startup unless ExceptionHandler, ExceptionHandlingPath or a registered
            // IProblemDetailsService is present, and registered IExceptionHandler services do not satisfy that check. Naming our own fallback rather than
            // calling AddProblemDetails() keeps every error body in the DTApiErrorResult shape; ProblemDetails would emit application/problem+json, which the
            // frontend cannot read. GlobalExceptionHandler still runs first and handles everything, so the fallback is a safety net rather than a code path.
            app.UseExceptionHandler(new ExceptionHandlerOptions
            {
                ExceptionHandler = GlobalExceptionHandler.WriteFallbackResponseAsync,
            });

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                
                app.UseSwaggerUI(c =>
                {
                    c.DefaultModelsExpandDepth(-1); // Disable schemas from being shown in Swagger UI
                });
            }

            app.UseHttpsRedirection();

            // Use CORS - this line must be placed before UseAuthorization
            app.UseCors("AllowReactApp");

            // Authentication must run before authorization so the user identity is established
            // from the bearer token before [Authorize] checks happen.
            app.UseAuthentication();

            app.UseAuthorization();

            // Two probes with two different jobs, which is why one endpoint would not do. Liveness answers "is this process still the one that should be
            // running" — an orchestrator restarts the container when it fails, so it must not fail over a dependency a restart cannot fix; a database
            // outage would otherwise take every instance into a restart loop. Readiness answers "should this instance be sent traffic", and a process
            // that cannot reach SQL Server has nothing useful to answer a request with, so that one does open a connection.
            //
            // AllowAnonymous is required, not decorative: the fallback policy above applies to every endpoint that carries no authorization metadata of
            // its own, health endpoints included, and a probe that has to hold a bearer token is no probe at all.
            //
            // Both sit behind UseHttpsRedirection, so a probe must be configured against https — an http one is answered with a 307 rather than a status,
            // which most orchestrators read as a failure.
            app.MapHealthChecks("/health", new HealthCheckOptions
            {
                // No checks: a 200 here means the host is up and the pipeline is intact, nothing more.
                Predicate = _ => false,
            })
            .AllowAnonymous();

            app.MapHealthChecks("/health/ready", new HealthCheckOptions
            {
                Predicate = registration => registration.Tags.Contains(_READINESS_TAG),
            })
            .AllowAnonymous();

            app.MapControllers();

            app.Run();
        }

        /// <summary>
        /// Chooses the level a completed request is logged at.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Successful health probes drop to Verbose, below every configured minimum, so polling does not fill the log. A failing probe is still an error.
        /// </para>
        /// <para>
        /// Allowed CORS preflights drop with them. A refused one is also answered 204, so the allow-origin header is what tells them apart, and it stays at Information.
        /// </para>
        /// </remarks>
        private static LogEventLevel GetRequestLogLevel(HttpContext httpContext, double elapsedMilliseconds, Exception? exception)
        {
            if (exception != null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError)
            {
                return LogEventLevel.Error;
            }

            if (httpContext.Request.Path.StartsWithSegments("/health"))
            {
                return LogEventLevel.Verbose;
            }

            bool isAllowedPreflight = HttpMethods.IsOptions(httpContext.Request.Method)
                && httpContext.Response.StatusCode == StatusCodes.Status204NoContent
                && httpContext.Response.Headers.AccessControlAllowOrigin.Count > 0;

            if (isAllowedPreflight)
            {
                return LogEventLevel.Verbose;
            }

            return LogEventLevel.Information;
        }
    }

    /// <summary>
    /// Transforms parameter names from camelCase to kebab-case for URL routing.
    /// </summary>
    public class KebabCaseParameterTransformer : IOutboundParameterTransformer
    {
        public string? TransformOutbound(object? value)
        {
            if (value == null) return null;

            // Split camel case and lowercase it
            return Regex.Replace(value.ToString()!, "([a-z])([A-Z])", "$1-$2").ToLower();
        }
    }
}
