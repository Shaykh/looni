namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Marque une commande à tracer au journal d'audit (Sécurité §10). Se pose sur la commande, non sur son handler.
/// </summary>
/// <param name="action">Nom stable de l'action, par exemple <c>organization.create-institution</c>.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AuditedAttribute(string action) : Attribute
{
    public string Action { get; } = action;
}
