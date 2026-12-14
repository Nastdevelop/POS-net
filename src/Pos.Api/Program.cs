using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Pos.Api.Configuration;
using Pos.Api.Endpoints;
using Pos.Api.Hubs;
using Pos.Api.Middleware;
using Pos.Api.Notifications;
using Pos.Api.Security;
using Pos.Application;
using Pos.Application.Common;
using Pos.Infrastructure;
using Pos.Infrastructure.Authentication;
using Pos.Infrastructure.Payments;
using Pos.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// StackExchange.Redis accepts host:port,password=..., while hosts such as Render
// inject redis:// URLs. Normalize both forms.
static string? NormalizeRedisConnection(string? value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return null;
    }

    var connection = value.Trim();
    if (!connection.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) &&
        !connection.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
    {
        return connection.Contains("abortConnect=", StringComparison.OrdinalIgnoreCase)
            ? connection
            : $"{connection},abortConnect=false";
    }

    var uri = new Uri(connection);
    var password = uri.UserInfo.Length == 0
        ? null
        : Uri.UnescapeDataString(uri.UserInfo.Split(':', 2).Last());

    var parts = new List<string> { $"{uri.Host}:{(uri.IsDefaultPort ? 6379 : uri.Port)}" };
    if (!string.IsNullOrEmpty(password))
    {
        parts.Add($"password={password}");
    }

    if (uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase))
    {
        parts.Add("ssl=true");
    }

    if (!connection.Contains("abortConnect=", StringComparison.OrdinalIgnoreCase))
    {
        parts.Add("abortConnect=false");
    }

    return string.Join(',', parts);
}

// Local development only: .env is gitignored and may live at the repository root.
DotEnv.LoadUpwards(builder.Environment.ContentRootPath);

// Render injects PORT (default 10000). Bind to it so the service receives traffic.
if (int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var port) && port is > 0 and < 65536)
{
    builder.WebHost.UseUrls($"http://+:{port}");
}

builder.Services.AddPosApplication();
builder.Services.AddPosInfrastructure();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<IPosRealtimeNotifier, SignalRPosNotifier>();

var signalR = builder.Services.AddSignalR();

// Multiple instances need a backplane so broadcasts reach every cashier.
// Accepts REDIS_CONNECTION_STRING or a host-injected REDIS_URL.
var redisConnection = NormalizeRedisConnection(
    Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING") ??
    Environment.GetEnvironmentVariable("REDIS_URL"));
if (redisConnection is not null)
{
    signalR.AddStackExchangeRedis(redisConnection);
}

builder.Services.AddSingleton(new ReceiptOptions
{
    BusinessName = builder.Configuration["Business:Name"] is { Length: > 0 } businessName
        ? businessName
        : "Restaurant POS",
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var allowedOrigins = builder.Configuration
    .GetSection("Frontend:AllowedOrigins")
    .Get<string[]>() is { Length: > 0 } configuredOrigins
    ? configuredOrigins
    : ["http://localhost:5173", "https://pos-modern.vercel.app"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Restaurant POS API",
        Version = "v1",
        Description = "Restaurant POS: QR ordering, cashier workflow, payments, receipts, cash book, reports, and audit.",
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the JWT from POST /api/v1/auth/login. Do not include the 'Bearer ' prefix.",
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
    });
});

var jwtOptions = JwtOptions.FromEnvironment();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        };

        // SignalR browsers cannot set Authorization headers; accept the access_token query for the hub only.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/hubs/pos"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddProblemDetails();

var app = builder.Build();

var gatewayOptions = app.Services.GetRequiredService<PaymentGatewayOptions>();
if (gatewayOptions.IsDefaultDevelopmentSecret && !app.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "PAYMENT_WEBHOOK_SECRET must be set in production. Refusing to start with the development webhook secret.");
}

if (gatewayOptions.IsDefaultDevelopmentSecret)
{
    app.Logger.LogWarning("PAYMENT_WEBHOOK_SECRET is not set; using the development webhook secret.");
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

// Demo default: Swagger is on unless explicitly disabled. Edge 404s caused by a
// missing env flag are harder to debug than an exposed demo API.
var swaggerFlag = Environment.GetEnvironmentVariable("ENABLE_SWAGGER")?.Trim();
var enableSwagger = app.Environment.IsDevelopment() ||
                    !string.Equals(swaggerFlag, "false", StringComparison.OrdinalIgnoreCase);

if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Restaurant POS API v1");
        options.DocumentTitle = "Restaurant POS API";
        options.RoutePrefix = "swagger";
    });
}

// Render terminates TLS at the load balancer; redirecting here would loop. Local dev still redirects.
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok", timeUtc = DateTime.UtcNow }))
    .AllowAnonymous()
    .WithTags("Health");

app.MapHub<PosHub>("/hubs/pos");

var api = app.MapGroup("/api/v1");
api.MapAuthEndpoints();
api.MapPublicEndpoints();
api.MapCashierEndpoints();
api.MapManagerEndpoints();
api.MapWebhookEndpoints();

await DbSeeder.SeedAsync(app.Services, app.Logger);

app.Run();

public partial class Program { }
