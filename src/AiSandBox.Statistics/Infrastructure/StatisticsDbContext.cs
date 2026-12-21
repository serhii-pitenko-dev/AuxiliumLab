using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Statistics.Infrastructure;

internal sealed class StatisticsDbContext(DbContextOptions<StatisticsDbContext> options) : DbContext(options)
{
    internal const string Schema = "statistics";

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}
