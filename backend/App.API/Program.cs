using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using UIForge.API.Data;
using UIForge.API.Modules.Logistics;
using UIForge.Core.Extensions;
using UIForge.Core.Hubs;
using UIForge.Core.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Multi-branch Database (SqlServer | PostgreSQL | SQLite)
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var http = sp.GetService<IHttpContextAccessor>()?.HttpContext;
    var branch = http?.User?.FindFirst("branch")?.Value
                 ?? http?.Request?.Headers["X-Branch"].FirstOrDefault();
    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseUIForgeDatabase(config, branch)
        .Options;
    return new AppDbContext(options);
});

// 2. Đăng ký UIForge.Core (kèm Hangfire-style Auto-Schema & Multi-Branch Factory)
builder.Services.AddUIForgeCore<AppDbContext>(builder.Configuration, opt =>
{
    opt.AutoEnsureCoreSchema = true;
    opt.SeedDefaultData = true;
    opt.IncludeHostEntities = true;
});

// 3. JWT Authentication & Authorization (chuẩn UIForge.Core + SignalR)
builder.Services.AddUIForgeJwtAuthentication(builder.Configuration);

// 4. Controllers & JSON options
builder.Services.AddControllers()
    .AddUIForgeControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString;
    });

// 5. CORS Configuration
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (allowedOrigins == null || allowedOrigins.Length == 0)
{
    allowedOrigins = new[] { "http://localhost:3000", "http://localhost:5173" };
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// 6. Swagger, SignalR Hub & Background Maintenance
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "UIForge App Demo API", Version = "v1", Description = "Host API built on UIForge.Core" });
});

builder.Services.AddSignalR();
builder.Services.AddHostedService<ScheduledMaintenanceService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();

// 7. Hangfire-style Auto-Schema + Logistics Demo Seeder
await app.UseUIForgeAutoSchemaAsync();
await LogisticsSeeder.SeedDefaultBranchAsync(app.Services);

app.MapControllers();
app.MapHub<UIForgeHub>("/hubs/uiforge");

app.Run();
