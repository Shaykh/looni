namespace Pnmt.SharedKernel.Messaging;

/// <summary>Commande de traitement du catalogue (§6), publiée sur <c>pnmt.commands</c> vers sa file.</summary>
/// <param name="name">Nom de la commande, terminé par <c>.vN</c>.</param>
/// <param name="queue">File de destination, qui est aussi la clé de routage.</param>
/// <param name="classification">Classification la plus élevée du payload.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class IntegrationCommandAttribute(string name, string queue, DataClassification classification) : Attribute
{
    public string Name { get; } = name;

    public string Queue { get; } = queue;

    public DataClassification Classification { get; } = classification;
}
