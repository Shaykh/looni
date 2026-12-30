// Les commandes d'essai de cette classe sont regroupées avec elle. Leurs handlers, volontairement invalides, n'ont pas
// le suffixe « Handler » : les hôtes de test qui découvrent cet assembly par convention refuseraient de démarrer.
#pragma warning disable MA0048
using Microsoft.Extensions.Hosting;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;
using Shouldly;
using Wolverine;
using Wolverine.Attributes;

namespace Pnmt.IntegrationTests.Unit;

/// <summary>Commandes que l'annulation sur échec ne saurait pas couvrir : refusées au démarrage de l'hôte.</summary>
public sealed class ResultRollbackPolicyTests
{
    [Fact]
    public async Task Command_with_two_handlers_returning_a_result_is_refused_at_startup()
    {
        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => StartAsync(typeof(FirstDuplicate), typeof(SecondDuplicate)));

        exception.Message.ShouldContain(typeof(DuplicatedCommand).FullName!);
        exception.Message.ShouldContain("exactly one handler");
    }

    [Fact]
    public async Task Transactional_command_returning_a_result_is_refused_at_startup()
    {
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(typeof(TransactionalAttempt)));

        exception.Message.ShouldContain(typeof(TransactionalCommand).FullName!);
        exception.Message.ShouldContain("[Transactional] is not supported");
    }

    [Fact]
    public async Task Command_with_one_handler_is_accepted() =>
        await Should.NotThrowAsync(() => StartAsync(typeof(FirstDuplicate)));

    private static async Task StartAsync(params Type[] handlers)
    {
        using var host = Host.CreateDefaultBuilder()
            .UseWolverine(options =>
            {
                options.Discovery.DisableConventionalDiscovery();
                foreach (var handler in handlers)
                {
                    options.Discovery.IncludeType(handler);
                }

                options.Policies.Add<ResultRollbackPolicy>();
            })
            .Build();

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}

public sealed record DuplicatedCommand(Guid Id);

public static class FirstDuplicate
{
    public static Result Handle(DuplicatedCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Result.Success();
    }
}

public static class SecondDuplicate
{
    public static Result<Guid> Handle(DuplicatedCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Id;
    }
}

public sealed record TransactionalCommand(Guid Id);

public static class TransactionalAttempt
{
    [Transactional]
    public static Result Handle(TransactionalCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Result.Success();
    }
}
