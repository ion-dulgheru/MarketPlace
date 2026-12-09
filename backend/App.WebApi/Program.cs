using App.Application;
using App.Infrastructure;
using App.Infrastructure.Auth;
using App.Persistence;
using App.WebApi.Infrastructure;
using System.Text;
using System.Threading.RateLimiting;
using Azure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Security.Cryptography.X509Certificates;

var builder = WebApplication.CreateBuilder(args);

var keyVaultUri = builder.Configuration["KeyVault:Uri"] ?? builder.Configuration["KeyVault__Uri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
{
    var clientId = builder.Configuration["AZURE_CLIENT_ID"] ?? builder.Configuration["Azure:ClientId"];
    var credential = !string.IsNullOrWhiteSpace(clientId)
        ? new DefaultAzureCredential(new DefaultAzureCredentialOptions { ManagedIdentityClientId = clientId })
        : new DefaultAzureCredential();
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), credential);
}

var signingCertificate = JwtCertificateLoader.Load(builder.Configuration);
builder.Services.AddSingleton(signingCertificate);

builder.Services.AddApplication();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddGlobalExceptionHandling();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new X509SecurityKey(signingCertificate),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, SecurityAuthorizationMiddlewareResultHandler>();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy
        .RequireRole("Admin")
        .RequireClaim("mfa", "true"));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    // App Service terminates TLS in its front end, which is the only way to reach the container and
    // appends the client address last. One hop only: earlier values can be forged by the client.
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

builder.Services
    .AddControllers(options => options.Filters.Add<InvalidBodyFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new NullCharacterStringConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter a valid JWT token."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
    });
});

// Only the exact frontend origin (plus localhost in Development). With the refresh token in a
// cookie and AllowCredentials, allowing any *.azurewebsites.net would let any app hosted there
// call /api/auth/refresh with the victim's cookie and read the new access token.
builder.Services.AddCors(options =>
{
    var frontendBaseUrl = builder.Configuration["Frontend:BaseUrl"];
    var isDevelopment = builder.Environment.IsDevelopment();
    options.AddPolicy("Frontend", policy =>
        policy.SetIsOriginAllowed(origin =>
        {
            if (string.IsNullOrWhiteSpace(origin)) return false;
            if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            {
                if (isDevelopment && (uri.Host == "localhost" || uri.Host == "127.0.0.1")) return true;
                if (!string.IsNullOrWhiteSpace(frontendBaseUrl) &&
                    origin.TrimEnd('/').Equals(frontendBaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders();
}

app.Use(async (context, next) =>
{
    // OnStarting: the exception handler clears the headers already set on the response.
    context.Response.OnStarting(() =>
    {
        SetSecurityHeaders(context);
        return Task.CompletedTask;
    });
    await next();
});

app.UseGlobalExceptionHandling();
app.UseMiddleware<NullCharacterQueryMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");
app.UseRateLimiter();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" }));
app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));

app.Run();

void SetSecurityHeaders(HttpContext context)
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    // Uploaded listing photos (local storage) are shown by the frontend, which runs on another
    // origin, so only they may be embedded cross-origin; API responses stay same-origin.
    headers["Cross-Origin-Resource-Policy"] =
        context.Request.Path.StartsWithSegments("/uploads") ? "cross-origin" : "same-origin";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()";
    if (!app.Environment.IsDevelopment())
    {
        // Skipped in Development: Swagger UI relies on an inline <script>, which a strict CSP blocks.
        headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; object-src 'none'";
    }
}
