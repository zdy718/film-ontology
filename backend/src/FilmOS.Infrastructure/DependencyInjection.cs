using FilmOS.Infrastructure.Outbox;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmOS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFilmOsInfrastructure(
        this IServiceCollection services,
        string connectionString,
        Action<OutboxOptions>? outbox = null,
        Action<ArtifactStorageOptions>? storage = null)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddDbContext<FilmOsDbContext>(o => o
            .UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__ef_migrations"))
            .UseSnakeCaseNamingConvention());

        var storageOpts = new ArtifactStorageOptions();
        storage?.Invoke(storageOpts);
        services.AddSingleton(storageOpts);
        if (string.Equals(storageOpts.Provider, "FileSystem", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IArtifactStore, FileSystemArtifactStore>();
        else
            services.AddScoped<IArtifactStore, PostgresArtifactStore>();

        var options = new OutboxOptions();
        outbox?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton<OutboxDispatcher>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxDispatcher>());
        services.AddScoped<IDomainEventHandler, LoggingEventHandler>();
        return services;
    }
}
