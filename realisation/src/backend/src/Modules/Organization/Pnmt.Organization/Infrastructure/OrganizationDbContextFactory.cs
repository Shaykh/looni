using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.Organization.Infrastructure;

/// <summary>Fabrique de <c>dotnet ef</c>.</summary>
public sealed class OrganizationDbContextFactory()
    : ModuleDesignTimeDbContextFactory<OrganizationDbContext>(OrganizationModule.Name);
