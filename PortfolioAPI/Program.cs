using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PortfolioAPI.Data;
using PortfolioAPI.Models;
using PortfolioAPI.Services;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Bind PORT when deployed on container hosts (Koyeb, Render, Railway)
var portEnv = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(portEnv) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{portEnv}");
}

static string ParsePostgresUri(string dbUrl)
{
    var uri = new Uri(dbUrl);
    var userInfo = uri.UserInfo.Split(':', 2);
    var username = Uri.UnescapeDataString(userInfo[0]);
    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
    var database = uri.AbsolutePath.TrimStart('/');
    var port = uri.Port > 0 ? uri.Port : 5432;
    return $"Host={uri.Host};Port={port};Database={database};Username={username};Password={password};SSL Mode=Require;Trust Server Certificate=true";
}

static string ResolvePostgresConnectionString(IConfiguration configuration, bool preferUnpooled = false)
{
    if (preferUnpooled)
    {
        var unpooledUrl = Environment.GetEnvironmentVariable("DATABASE_URL_UNPOOLED");
        if (!string.IsNullOrWhiteSpace(unpooledUrl) &&
            (unpooledUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
             unpooledUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
        {
            return ParsePostgresUri(unpooledUrl);
        }
    }

    var dbUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
    if (!string.IsNullOrWhiteSpace(dbUrl) &&
        (dbUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
         dbUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
    {
        if (preferUnpooled && dbUrl.Contains("-pooler.", StringComparison.OrdinalIgnoreCase))
        {
            dbUrl = dbUrl.Replace("-pooler.", ".", StringComparison.OrdinalIgnoreCase);
        }
        return ParsePostgresUri(dbUrl);
    }

    return configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
}

// Add services
builder.Services.AddControllers();
builder.Services.AddHttpClient();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(ResolvePostgresConnectionString(builder.Configuration, preferUnpooled: false)));

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

//Email
builder.Services.Configure<SmtpSettings>(
    builder.Configuration.GetSection("SmtpSettings"));

// Register EmailService for dependency injection
builder.Services.AddScoped<EmailService>();

// Rate limiting for contact form and visitor endpoint
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("contactPolicy", limiterOptions =>
    {
        limiterOptions.PermitLimit = 5;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0; // Set to 0 to reject immediately instead of queuing
    });
    options.AddFixedWindowLimiter("visitorPolicy", limiterOptions =>
    {
        limiterOptions.PermitLimit = 30;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("playgroundPolicy", limiterOptions =>
    {
        limiterOptions.PermitLimit = 6;
        limiterOptions.Window = TimeSpan.FromSeconds(30);
        limiterOptions.QueueLimit = 0;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var retrySeconds = 60;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            retrySeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        }

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers["Retry-After"] = retrySeconds.ToString();
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            message = $"Too many requests. Please wait {retrySeconds} seconds before trying again.",
            retryAfterSeconds = retrySeconds
        }, cancellationToken);
    };
});

// CORS for Angular
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular",
        policy => policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Retry-After"));
});

var app = builder.Build();

// Ensure pending EF Core migrations run on the direct (unpooled) connection on startup
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var migrationConnStr = ResolvePostgresConnectionString(app.Configuration, preferUnpooled: true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(migrationConnStr)
            .Options;
        using var migrationDb = new AppDbContext(options);
        await migrationDb.Database.MigrateAsync();
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Could not apply database migrations automatically on startup.");
    }
}

// Swagger in development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Apply rate limiting middleware


if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRouting();


app.UseCors("AllowAngular");
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();

app.Run();