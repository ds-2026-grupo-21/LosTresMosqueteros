using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;

namespace LosTresMosqueteros.Data;

public class LosTresMosqueterosDbMigrationService(
    IEnumerable<ILosTresMosqueterosDbSchemaMigrator> migrators,
    IDataSeeder dataSeeder,
    ILogger<LosTresMosqueterosDbMigrationService> logger) : ITransientDependency
{
    public async Task MigrateAsync()
    {
        foreach (var migrator in migrators)
        {
            await migrator.MigrateAsync();
        }

        await dataSeeder.SeedAsync(new DataSeedContext());
        logger.LogInformation("Migraciones y datos iniciales aplicados.");
    }
}
