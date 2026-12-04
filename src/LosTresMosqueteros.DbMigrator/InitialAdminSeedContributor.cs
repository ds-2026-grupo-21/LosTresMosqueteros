using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace LosTresMosqueteros.DbMigrator;

[DisableConventionalRegistration]
public class InitialAdminSeedContributor(
    IIdentityDataSeeder identitySeeder,
    IdentityUserManager users,
    IConfiguration configuration) : IdentityDataSeedContributor(identitySeeder)
{
    private const string AdminRoleName = "admin";

    public override async Task SeedAsync(DataSeedContext context)
    {
        var name = context[AdminUserNamePropertyName] as string ?? AdminUserNameDefaultValue;
        if (await users.FindByNameAsync(name) != null || (await users.GetUsersInRoleAsync(AdminRoleName)).Count > 0)
        {
            return;
        }

        var password = configuration["InitialAdmin:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Para crear la cuenta administradora, configurá InitialAdmin__Password en el entorno de DbMigrator.");
        }

        await base.SeedAsync(context.WithProperty(AdminPasswordPropertyName, password));
    }
}
