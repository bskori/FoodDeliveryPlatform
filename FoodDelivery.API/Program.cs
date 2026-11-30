using FoodDelivery.Data;
using Microsoft.EntityFrameworkCore;
using FoodDelivery.Data.Repositories.Interfaces;
using FoodDelivery.Data.Repositories.Implementations;
using FoodDelivery.API.Mappings;
using FoodDelivery.API.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using FoodDelivery.API.Services;
using Microsoft.AspNetCore.Identity;
using FoodDelivery.Data.Entities;
using FoodDelivery.API.Configuration;
using Serilog;
using FoodDelivery.API.Filters;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .MinimumLevel.Information()
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            "Logs/food-delivery-.log",
            rollingInterval: RollingInterval.Day
        );
});

builder.Services.Configure<RazorpaySettings>(builder.Configuration.GetSection("Razorpay"));

var connectionString = builder.Configuration
    .GetConnectionString("FoodDeliveryConnection")
    ?? throw new InvalidOperationException(
        "Database connection string is missing");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlServer(connectionString);
});

//Register application health check
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

builder.Services.AddAutoMapper(
    configuration =>
    {

    },
    typeof(ItemMappingProfile));

builder.Services.AddScoped(
    typeof(IGenricRepository<>),
    typeof(GenericRepository<>));

builder.Services.AddScoped<RefreshTokenService>();

builder.Services.AddScoped<PaymentService>();

builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();

// Add services to the container.
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi

builder.Services.AddScoped<ActionLoggingFilter>();

builder.Services.AddOpenApi();

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("JWT Issuer is missing.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("JWT Audience is missing.");

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT Key is missing");

var jwtKeyBytes = Convert.FromBase64String(jwtKey);

if(jwtKeyBytes.Length < 32)
{
    throw new InvalidOperationException("JWT signing key must be at least 32 bytes");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,

            ValidateAudience = true,
            ValidAudience = jwtAudience,

            ValidateLifetime = true,

            ValidateIssuerSigningKey = true,

            IssuerSigningKey = new SymmetricSecurityKey(jwtKeyBytes),

            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<JwtTokenService>();

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Enable Serilog request logging
app.UseSerilogRequestLogging();

app.UseHttpsRedirection();

app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseMiddleware<CommonResponseMiddleware>();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();


//Health Check Endpoint
app.MapHealthChecks("/health");

app.Run();
