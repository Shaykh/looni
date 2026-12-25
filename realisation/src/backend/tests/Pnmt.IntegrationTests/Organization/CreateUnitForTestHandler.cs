using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Organization;

/// <summary>Handler écrit comme ceux du référentiel : la transaction est celle de Wolverine.</summary>
public static class CreateUnitForTestHandler
{
    public static async Task<Result> Handle(CreateUnitForTest command, IUnitTree tree, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(tree);

        var result = await tree.CreateChildAsync(command.ParentId, new NewUnit(command.Type, command.Name), ct);
        return result.IsSuccess ? Result.Success() : result.Error;
    }
}
