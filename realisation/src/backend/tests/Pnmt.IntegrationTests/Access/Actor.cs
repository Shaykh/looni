namespace Pnmt.IntegrationTests.Access;

/// <summary>Acteur d'un test : son jeton et son profil.</summary>
public sealed record Actor(Guid UserId, string Subject, HttpClient Client) : IDisposable
{
    public void Dispose() => Client.Dispose();
}
