using System.Text.Json.Serialization;
using FilmOS.Api;
using FilmOS.Application;
using FilmOS.Infrastructure;
using FilmOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("FilmOS")
    ?? throw new InvalidOperationException("Connection string 'FilmOS' is missing.");

builder.Services.AddFilmOsInfrastructure(connectionString, o =>
{
    o.Enabled = builder.Configuration.GetValue("Outbox:Enabled", true);
});
builder.Services.AddFilmOsApplication();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:3000", "http://localhost:3001"])
    .AllowAnyHeader().AllowAnyMethod()
    .WithExposedHeaders("X-Correlation-Id")));
builder.Services.AddHealthChecks().AddDbContextCheck<FilmOsDbContext>("database");

var app = builder.Build();

if (app.Configuration.GetValue("Database:AutoMigrate", app.Environment.IsDevelopment()))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<FilmOsDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseCors();
app.UseMiddleware<RequestContextMiddleware>();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "Film OS ontology engine", openapi = "/openapi/v1.json", health = "/health" }));
app.MapFilmOsEndpoints();

app.Run();

public partial class Program;
