using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using GroupSwitch.Api.Hyperplanning;
using GroupSwitch.Api.Services;
using GroupSwitch.Api.Hubs;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ========================================
// DATABASE SQLITE
// ========================================

var sqliteConnection = new SqliteConnectionStringBuilder(
    builder.Configuration.GetConnectionString("DefaultConnection"));

if (!Path.IsPathRooted(sqliteConnection.DataSource) &&
    sqliteConnection.DataSource != ":memory:")
{
    sqliteConnection.DataSource = Path.Combine(
        builder.Environment.ContentRootPath,
        sqliteConnection.DataSource);
}

builder.Services.AddDbContext<GroupSwitchDbContext>(options =>
    options.UseSqlite(sqliteConnection.ToString()));

// ========================================
// SERVICES
// ========================================

builder.Services.AddScoped<IStudentService, StudentService>();

builder.Services.AddScoped<IStudyBlockService, StudyBlockService>();

builder.Services.AddScoped<IPedagogicalGroupService, PedagogicalGroupService>();

builder.Services.AddScoped<IAssignmentService, AssignmentService>();

builder.Services.AddScoped<IChangeRequestService, ChangeRequestService>();

builder.Services.AddScoped<IExchangeService, ExchangeService>();

builder.Services.AddScoped<IActivityService, ActivityService>();

builder.Services.AddScoped<IStudentActivityService, StudentActivityService>();

builder.Services.AddScoped<IVirtualCategoryService, VirtualCategoryService>();

builder.Services.AddScoped<IStudentVirtualCategoryService, StudentVirtualCategoryService>();

builder.Services.AddScoped<IScheduledSessionService, ScheduledSessionService>();

builder.Services.AddScoped<ITimetableService, TimetableService>();

builder.Services.AddScoped<IInitialDistributionService, InitialDistributionService>();

// ========================================
// CSV IMPORT / EXPORT
// ========================================

builder.Services.AddScoped<ICsvService, CsvService>();

// ========================================
// PDF EXPORT
// ========================================

builder.Services.AddScoped<IGroupPdfService, GroupPdfService>();

// ========================================
// GROQ AI
// ========================================

builder.Services.AddHttpClient<IAiAnalysisService, GroqAiAnalysisService>();

builder.Services.AddScoped<ISolutionSearchService, SolutionSearchService>();

// ========================================
// HYPERPLANNING
// ========================================

var hyperplanning = builder.Configuration.GetSection("Hyperplanning")
    .Get<HyperplanningOptions>() ?? new HyperplanningOptions();

// Rejouer une période passée uniquement lors d’une démonstration locale.
if (hyperplanning.IncludePastSessions && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Historical timetable mode requires Development.");

if (hyperplanning.IncludePastSessions)
    Console.WriteLine($"Historical timetable mode: {hyperplanning.FromDate:d} to {hyperplanning.UntilExclusive:d} (exclusive).");

builder.Services.AddSingleton(hyperplanning);

builder.Services.AddSingleton<HyperplanningParser>();

builder.Services.AddScoped<IHyperplanningImportService, HyperplanningImportService>();

// Synchronisation automatique
builder.Services.Configure<HyperplanningBrowserOptions>(
    builder.Configuration.GetSection("HyperplanningBrowser"));

builder.Services.AddScoped<HyperplanningBrowserSynchronizer>();

builder.Services.AddSingleton<HyperplanningSyncCoordinator>();

// ========================================
// USERS / AUTHENTICATION
// ========================================

builder.Services.AddScoped<IUserService, UserService>();

builder.Services.AddScoped<IUserImportService, UserImportService>();

builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

// ========================================
// NOTIFICATIONS
// ========================================

builder.Services.AddScoped<NotificationService>();

// ========================================
// SIGNALR
// ========================================

builder.Services.AddSignalR();

// ========================================
// CONTROLLERS
// ========================================

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();

// ========================================
// SWAGGER
// ========================================

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(
        "Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT token"
        });

    options.AddSecurityRequirement(
        new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                new List<string>()
            }
        });
});

// ========================================
// JWT AUTHENTICATION
// ========================================

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = builder.Configuration["Jwt:Issuer"],

                ValidAudience = builder.Configuration["Jwt:Audience"],

                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(
                        builder.Configuration["Jwt:Key"]
                        ?? throw new InvalidOperationException(
                            "Missing JWT key."))),

                ClockSkew = TimeSpan.Zero
            };

        // JWT pour SignalR
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken =
                    context.Request.Query["access_token"];

                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) &&
                    path.StartsWithSegments("/hubs/notifications"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

// ========================================
// CORS ANGULAR
// ========================================

builder.Services.AddCors(options =>
{
    options.AddPolicy("Angular", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddAuthorization();

// ========================================
// BUILD APPLICATION
// ========================================

var app = builder.Build();

// ========================================
// CREATE COORDINATOR ACCOUNT
// ========================================

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var context = scope.ServiceProvider
        .GetRequiredService<GroupSwitchDbContext>();

    var userService = scope.ServiceProvider
        .GetRequiredService<IUserService>();

    bool exists = await context.Users
        .AnyAsync(u => u.Username == "medol");

    if (!exists)
    {
        string password =
            app.Configuration["SeedAdmin:Password"]
            ?? throw new InvalidOperationException(
                "Missing Medol password.");

        await userService.CreateAsync(
            "medol",
            password,
            "Coordinator",
            null);
    }
}

// ========================================
// SWAGGER
// ========================================

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// ========================================
// MIDDLEWARE
// ========================================

app.UseHttpsRedirection();

app.UseCors("Angular");

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

// ========================================
// SIGNALR ENDPOINT
// ========================================

app.MapHub<NotificationHub>("/hubs/notifications");

// ========================================
// START APPLICATION
// ========================================

app.Run();