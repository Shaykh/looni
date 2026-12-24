namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Section <c>Pnmt:Messaging</c> (RabbitMQ). Le mot de passe est un secret hors dépôt.</summary>
public sealed class MessagingOptions
{
    public const string SectionName = "Pnmt:Messaging";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "pnmt";

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
