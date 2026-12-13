using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Raspisanie.Api.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Raspisanie.Api.Application;
using Raspisanie.Api.Domain;
using Raspisanie.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
if (args.Contains("--init-accounts"))
{
    string Required(string name) => builder.Configuration[name] ?? throw new InvalidOperationException($"Задайте {name}.");
    AccountSetup.Apply(Required("ConnectionStrings:Schedule"), Required("LabAccounts:StudentPassword"),
        Required("LabAccounts:EditorPassword"), Required("LabAccounts:Owner"));
    Console.WriteLine("Учётные записи и личный журнал готовы.");
    return;
}

builder.Services.AddSingleton<JwtSettings>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtSettings>((options, jwt) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = JwtSettings.Issuer,
            ValidAudience = JwtSettings.Audience,
            IssuerSigningKey = jwt.Key,
            ValidateIssuerSigningKey = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization(options =>
{
    // Новый маршрут по умолчанию требует входа. У метода входа есть AllowAnonymous.
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy("EditSchedule", policy => policy.RequireRole("editor"));
});
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context => new BadRequestObjectResult(
        new ValidationProblemDetails(context.ModelState) { Title = "Проверьте заполнение полей." });
});
builder.Services.AddDbContext<ScheduleDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Schedule")
        ?? throw new InvalidOperationException("Задайте ConnectionStrings__Schedule.")));
builder.Services.AddScoped<ILessonRepository, EfLessonRepository>();
builder.Services.AddScoped<IAttendanceRepository, SqlAttendanceRepository>();
builder.Services.AddScoped<LessonService>();
builder.Services.AddSingleton<ScheduleParser>();
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 2_000_000);

var app = builder.Build();
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var error = context.Features.Get<IExceptionHandlerFeature>()!.Error;
    var (status, message) = error switch
    {
        ArgumentException => (400, error.Message),
        KeyNotFoundException => (404, error.Message),
        _ => (500, "Не удалось обработать запрос.")
    };
    context.Response.StatusCode = status;
    await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = message });
}));
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

// Точка входа для интеграционных тестов с WebApplicationFactory.
public partial class Program;
