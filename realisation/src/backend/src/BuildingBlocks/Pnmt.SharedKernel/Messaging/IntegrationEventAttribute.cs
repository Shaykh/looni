namespace Pnmt.SharedKernel.Messaging;

/// <summary>Marque un événement d'intégration inscrit au catalogue (<c>&lt;domaine&gt;.&lt;evenement&gt;.vN</c>).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class IntegrationEventAttribute(string name, DataClassification classification) : Attribute
{
    public string Name { get; } = name;

    public DataClassification Classification { get; } = classification;
}
