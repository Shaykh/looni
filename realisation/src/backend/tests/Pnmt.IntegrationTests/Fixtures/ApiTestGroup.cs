namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// Conteneurs partagés par les classes qui utilisent <see cref="ApiFixture"/>, exécutées l'une après l'autre.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<PlatformContainersFixture>
{
    public const string Name = "api";
}
