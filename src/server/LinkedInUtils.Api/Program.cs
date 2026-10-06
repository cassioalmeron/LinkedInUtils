using LinkedInUtils.Api;
using LinkedInUtils.Api.Middleware;
using LinkedInUtils.Core;
using LinkedInUtils.Core.Services;
using Microsoft.EntityFrameworkCore;
using Serilog;

DotNetEnv.Env.TraversePath().Load();

var apiPort = Environment.GetEnvironmentVariable("API_PORT")
    ?? throw new InvalidOperationException("API_PORT is missing. Set it as an environment variable.");

var connectionString = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? throw new InvalidOperationException("CONNECTION_STRING is missing. Set it as an environment variable.");

var builder = WebApplication.CreateBuilder(args);

var logFilePath = Path.Combine(builder.Environment.ContentRootPath, "logs", "log-.log");
const string outputTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

Log.Logger = new LoggerConfiguration()
    .Filter.ByExcluding("StartsWith(SourceContext, 'Microsoft.')")
    .WriteTo.Console(outputTemplate: outputTemplate)
    .WriteTo.File(
        path: logFilePath,                      // file Path
        rollingInterval: RollingInterval.Day,   // Creates a new file per day
        retainedFileCountLimit: 7,              // Keeps just the 7 more recent files
        outputTemplate: outputTemplate
    )
    .CreateLogger();

Log.Information("Starting the application...");

// The default console provider would duplicate the Serilog console sink.
builder.Logging.ClearProviders();

// The host logger forwards to the logger above; writeToProviders feeds the OpenTelemetry log exporter.
builder.Host.UseSerilog(
    (context, configuration) => configuration.WriteTo.Logger(Log.Logger),
    preserveStaticLogger: true,
    writeToProviders: true);

builder.AddApiTelemetry();

builder.WebHost.UseUrls($"http://0.0.0.0:{apiPort}");

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<LinkedInUtilsDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddInfrastructuralServices();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<LinkedInUtilsDbContext>();
    var seedService = scope.ServiceProvider.GetRequiredService<IPromptSeedService>();

    await dbContext.Database.MigrateAsync();
    await seedService.SeedAsync();
}

// Fail fast when OPENAI_API_KEY is missing.
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<CommentService>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRequestLogging();

app.UseCors("AllowAll");

app.MapControllers();

app.Run();
