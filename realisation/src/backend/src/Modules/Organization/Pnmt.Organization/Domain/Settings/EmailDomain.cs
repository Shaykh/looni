namespace Pnmt.Organization.Domain.Settings;

/// <summary>Domaine de courriel déclaré par un établissement, unique au niveau national (RG-007, D6).</summary>
public sealed class EmailDomain
{
    private EmailDomain()
    {
    }

    /// <summary>En minuscules, sans <c>@</c>.</summary>
    public string Domain { get; private set; } = string.Empty;

    public Guid InstitutionId { get; private set; }

    internal static EmailDomain Create(string domain, Guid institutionId) =>
        new() { Domain = domain, InstitutionId = institutionId };
}
