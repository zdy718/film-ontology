using FilmOS.Infrastructure.Outbox;
using FilmOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmOS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFilmOsInfrastructure(this IServiceCollection services, string connectionString, Action<OutboxOptions>? outbox = null)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddDbContext<FilmOsDbContext>(o => o
            .UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__ef_migrations"))
            .UseSnakeCaseNamingConvention());

        var options = new OutboxOptions();
        outbox?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton<OutboxDispatcher>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxDispatcher>());
        services.AddScoped<IDomainEventHandler, LoggingEventHandler>();
        return services;
    }
}
