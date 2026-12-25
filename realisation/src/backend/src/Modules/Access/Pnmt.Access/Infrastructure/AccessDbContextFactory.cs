using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.Access.Infrastructure;

/// <summary>Fabrique de <c>dotnet ef</c>.</summary>
public sealed class AccessDbContextFactory()
    : ModuleDesignTimeDbContextFactory<AccessDbContext>(AccessModule.Name);
