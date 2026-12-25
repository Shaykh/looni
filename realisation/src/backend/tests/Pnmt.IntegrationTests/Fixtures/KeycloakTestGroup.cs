namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>Un seul Keycloak pour tous les tests d'identité.</summary>
[CollectionDefinition(Name)]
public sealed class KeycloakTestGroup : ICollectionFixture<KeycloakFixture>
{
    public const string Name = "Keycloak";
}
