using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Volo.Abp.Users;

namespace LosTresMosqueteros.Preferences;

/// <summary>
/// Preferencias guardadas en memoria con un repositorio simulado y un usuario de sesión que se puede cambiar.
/// Lo usan las pruebas unitarias del servicio de preferencias, del evaluador real y de RF-12.
/// </summary>
internal sealed class PreferenceTestContext : IDisposable
{
    public static readonly DateTime NowUtc = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

    private readonly ServiceProvider _provider;

    public PreferenceTestContext()
    {
        CurrentUser.Id.Returns(_ => SessionUserId);
        CurrentUser.IsAuthenticated.Returns(true);

        var clock = Substitute.For<IClock>();
        clock.Now.Returns(NowUtc);

        _provider = new ServiceCollection()
            .AddSingleton(CurrentUser)
            .AddSingleton(clock)
            .AddSingleton<IGuidGenerator>(SimpleGuidGenerator.Instance)
            .AddSingleton<IAsyncQueryableExecuter, AsyncQueryableExecuter>()
            .BuildServiceProvider();

        Repository.WithDetailsAsync(Arg.Any<Expression<Func<UserPreference, object>>[]>())
            .Returns(_ => Stored.AsQueryable());
        Repository.InsertAsync(Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var preference = call.Arg<UserPreference>();
                Stored.Add(preference);
                return preference;
            });
        Repository.UpdateAsync(Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<UserPreference>());
    }

    public List<UserPreference> Stored { get; } = new();

    public IRepository<UserPreference, Guid> Repository { get; } = Substitute.For<IRepository<UserPreference, Guid>>();

    public ICurrentUser CurrentUser { get; } = Substitute.For<ICurrentUser>();

    /// <summary>Usuario de la sesión. Cambiarlo equivale a iniciar sesión con otra cuenta.</summary>
    public Guid SessionUserId { get; set; } = Guid.NewGuid();

    public IAbpLazyServiceProvider LazyServiceProvider => new AbpLazyServiceProvider(_provider);

    public FoodWarningEvaluator CreateEvaluator() =>
        new(Repository, _provider.GetRequiredService<IAsyncQueryableExecuter>(), CurrentUser);

    /// <summary>Guarda directamente una preferencia, como si ya existiera en la base.</summary>
    public UserPreference Seed(Guid userId, bool showAlerts, params string[] watchedItems)
    {
        var preference = new UserPreference(Guid.NewGuid(), userId);
        preference.Update(showAlerts, watchedItems, SimpleGuidGenerator.Instance);
        Stored.Add(preference);
        return preference;
    }

    public void Dispose() => _provider.Dispose();
}
