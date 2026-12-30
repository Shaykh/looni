namespace Pnmt.IntegrationTests.Platform;

/// <param name="Host">Hôte qui a traité le message.</param>
/// <param name="Id">Identifiant porté par le message.</param>
/// <param name="Transport">Schéma de la destination : <c>local</c> ou <c>rabbitmq</c>.</param>
public sealed record Delivery(string Host, Guid Id, string Transport);
