using Pnmt.Organization.Domain.Settings;

namespace Pnmt.Organization.Application.Settings;

public interface IInstitutionSettingsStore
{
    /// <summary>Paramétrage et domaines de courriel, suivis par le contexte ; <c>null</c> s'il n'existe pas.</summary>
    Task<InstitutionSettings?> FindAsync(Guid institutionId, CancellationToken ct = default);

    void Add(InstitutionSettings settings);

    /// <summary>Enregistre dans la transaction de l'appelant, pour que la nouvelle version soit lisible.</summary>
    Task SaveAsync(CancellationToken ct = default);
}
