using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PortfolioAPI.Data;
using PortfolioAPI.Models;
using PortfolioAPI.Services;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

//Email
builder.Services.Configure<SmtpSettings>(
    builder.Configuration.GetSection("SmtpSettings"));

// Register EmailService for dependency injection
builder.Services.AddScoped<EmailService>();

// Rate limiting for contact form
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("contactPolicy", limiterOptions =>
    {
        limiterOptions.PermitLimit = 5;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0; // Set to 0 to reject immediately instead of queuing
    });
    // CUSTOMIZE THE REJECTION RESPONSE
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// CORS for Angular
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular",
        policy => policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

// Swagger in development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Apply rate limiting middleware


app.UseHttpsRedirection();

app.UseRouting();


app.UseCors("AllowAngular");
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();

app.Run();