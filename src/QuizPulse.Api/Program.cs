using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.Data;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Extensions;
using QuizPulse.Api.Hubs;
using QuizPulse.Api.Middleware;
using QuizPulse.Api.OpenApi;
using QuizPulse.Api.Options;
using QuizPulse.Api.Services.Auth;
using QuizPulse.Api.Services.Questions;
using QuizPulse.Api.Services.Quizzes;
using QuizPulse.Api.Services.Tags;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
if (builder.Environment.IsDevelopment())
{
    builder.Logging.AddSimpleConsole(options =>
    {
        options.IncludeScopes = true;
        options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
        options.UseUtcTimestamp = true;
    });
}
else
{
    builder.Logging.AddJsonConsole(options =>
    {
        options.IncludeScopes = true;
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        options.UseUtcTimestamp = true;
    });
}

builder.Services
    .AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateDataAnnotations();

builder.Services
    .AddOptions<DatabaseOptions>()
    .BindConfiguration(DatabaseOptions.SectionName)
    .ValidateDataAnnotations();

builder.Services
    .AddOptions<SeedOptions>()
    .BindConfiguration(SeedOptions.SectionName);

builder.Services
    .AddOptions<DeploymentOptions>()
    .BindConfiguration(DeploymentOptions.SectionName);

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    options.UseNpgsql(connectionString);
});

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IQuizListCache, QuizListCache>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITagService, TagService>();
builder.Services.AddScoped<IQuizService, QuizService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<DbSeeder>();
builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(nameof(UserRole.Admin)))
    .AddPolicy(AuthorizationPolicies.CreatorOrAdmin, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(nameof(UserRole.Creator), nameof(UserRole.Admin)))
    .AddPolicy(AuthorizationPolicies.AdminOrOwner, policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new OwnerOrAdminRequirement()));

builder.Services.AddSingleton<IAuthorizationHandler, AdminOrOwnerAuthorizationHandler>();

// Also scans and registers all FluentValidation validators in the QuizPulse.Api assembly.
builder.Services.AddGameSessionServices();
builder.Services.AddLeaderboardServices();
builder.Services.AddRealtimeServices();
builder.Services.AddQuizPulseRateLimiting(builder.Configuration);
builder.Services.AddQuizPulseCors(builder.Configuration, builder.Environment);
builder.Services.AddQuizPulseProxyAndTransportSecurity();
builder.Services.AddQuizPulseHealthChecks();

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??= context.HttpContext.Request.Path.Value;
        context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier);
    };
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddControllers();
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddOperationTransformer<BearerSecuritySchemeTransformer>();
});

var app = builder.Build();

var deploymentOptions = app.Configuration
    .GetSection(DeploymentOptions.SectionName)
    .Get<DeploymentOptions>() ?? new DeploymentOptions();

if (deploymentOptions.AutoMigrate)
{
    using var migrateScope = app.Services.CreateScope();
    var dbContext = migrateScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

var seedOnStartup = app.Configuration.GetValue<bool>($"{SeedOptions.SectionName}:{nameof(SeedOptions.Enabled)}");
var runSeedCommand = args.Contains("--seed", StringComparer.OrdinalIgnoreCase);
if (seedOnStartup || runSeedCommand)
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<DbSeeder>();
    await seeder.SeedAsync();

    if (runSeedCommand)
    {
        return;
    }
}

app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment() || deploymentOptions.OpenApiEnabled)
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("QuizPulse API Reference")
            .WithTheme(ScalarTheme.BluePlanet)
            .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient)
            .AddPreferredSecuritySchemes([BearerSecuritySchemeTransformer.SchemeName])
            .AddHttpAuthentication(BearerSecuritySchemeTransformer.SchemeName, bearer =>
            {
                bearer.Token = string.Empty;
            });
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors(CorsOptions.PolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapQuizPulseHealthEndpoints();
app.MapControllers();
app.MapHub<QuizHub>(HubRoutes.QuizHubPath);

app.Run();
