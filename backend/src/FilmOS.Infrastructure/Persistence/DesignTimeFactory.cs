using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FilmOS.Infrastructure.Persistence;

/// <summary>Used by `dotnet ef` only.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<FilmOsDbContext>
{
    public FilmOsDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("FILMOS_DB")
                 ?? "Host=localhost;Port=5432;Database=filmos;Username=filmos;Password=filmos";
        var options = new DbContextOptionsBuilder<FilmOsDbContext>()
            .UseNpgsql(cs, npg => npg.MigrationsHistoryTable("__ef_migrations"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new FilmOsDbContext(options, new SystemClock());
    }
}
