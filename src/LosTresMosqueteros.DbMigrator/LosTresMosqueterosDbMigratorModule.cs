using LosTresMosqueteros.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;

namespace LosTresMosqueteros.DbMigrator;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(LosTresMosqueterosEntityFrameworkCoreModule),
    typeof(LosTresMosqueterosApplicationContractsModule)
)]
public class LosTresMosqueterosDbMigratorModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddTransient<IdentityDataSeedContributor>(
            services => ActivatorUtilities.CreateInstance<InitialAdminSeedContributor>(services));
    }
}
