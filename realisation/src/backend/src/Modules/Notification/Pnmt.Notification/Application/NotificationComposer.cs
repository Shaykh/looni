using System.Globalization;
using Microsoft.Extensions.Options;
using Pnmt.Access.Contracts;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Templates;
using Pnmt.Organization.Contracts;

namespace Pnmt.Notification.Application;

/// <summary>Rédige un courriel à l'envoi : les noms et le motif sont relus, jamais transportés.</summary>
public sealed class NotificationComposer(
    IAccessModule access, IOrganizationModule organization, IOptions<NotificationLinkOptions> links)
{
    public async Task<EmailContent> ComposeAsync(SendNotificationV1 command, Guid? scopeUnitId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var variables = command.Variables;

        switch (command.TemplateCode)
        {
            case TemplateCodes.RoleChanged:
                return await RoleChangedAsync(variables, scopeUnitId, ct).ConfigureAwait(false);

            case TemplateCodes.AffiliationRequested:
                return EmailTemplates.AffiliationRequested(
                    await InstitutionNameAsync(variables, ct).ConfigureAwait(false),
                    variables[TemplateVariables.AffiliationStatus],
                    links.Value.AffiliationRequests);

            case TemplateCodes.AffiliationDecided:
                return await DecidedAsync(variables, ct).ConfigureAwait(false);

            case TemplateCodes.AffiliationExpiring:
                return EmailTemplates.AffiliationExpiring(
                    await InstitutionNameAsync(variables, ct).ConfigureAwait(false),
                    Date(variables[TemplateVariables.EndDate]),
                    links.Value.MyAccount);

            case TemplateCodes.ProviderAccountExpiring:
                return EmailTemplates.ProviderAccountExpiring(
                    Date(variables[TemplateVariables.EndDate]), links.Value.MyAccount);

            default:
                throw new InvalidOperationException($"Unknown notification template '{command.TemplateCode}'.");
        }
    }

    private async Task<EmailContent> RoleChangedAsync(
        IReadOnlyDictionary<string, string> variables, Guid? scopeUnitId, CancellationToken ct)
    {
        var role = variables[TemplateVariables.Role];
        var unit = variables.TryGetValue(TemplateVariables.ScopeUnitId, out var id) ? Guid.Parse(id) : scopeUnitId;
        var unitName = unit is { } known ? await UnitNameAsync(known, ct).ConfigureAwait(false) : null;

        DateOnly? endDate = variables.TryGetValue(TemplateVariables.EndDate, out var end) ? Date(end) : null;

        return string.Equals(variables[TemplateVariables.Change], TemplateVariables.Revoked, StringComparison.Ordinal)
            ? EmailTemplates.RoleRevoked(
                role, unitName, variables[TemplateVariables.RevocationReason], endDate, links.Value.MyAccount)
            : EmailTemplates.RoleAssigned(role, unitName, endDate, links.Value.MyAccount);
    }

    private async Task<EmailContent> DecidedAsync(IReadOnlyDictionary<string, string> variables, CancellationToken ct)
    {
        var institution = await InstitutionNameAsync(variables, ct).ConfigureAwait(false);
        if (!string.Equals(variables[TemplateVariables.Decision], TemplateVariables.Rejected, StringComparison.Ordinal))
        {
            return EmailTemplates.AffiliationApproved(institution, links.Value.MyAccount);
        }

        var requestId = Guid.Parse(variables[TemplateVariables.RequestId]);
        var decision = await access.GetAffiliationDecisionAsync(requestId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Affiliation request {requestId} has no decision.");
        return EmailTemplates.AffiliationRejected(institution, decision.Reason, links.Value.MyAccount);
    }

    private Task<string?> InstitutionNameAsync(IReadOnlyDictionary<string, string> variables, CancellationToken ct) =>
        UnitNameAsync(Guid.Parse(variables[TemplateVariables.InstitutionId]), ct);

    private async Task<string?> UnitNameAsync(Guid unitId, CancellationToken ct) =>
        (await organization.GetUnitNamesAsync([unitId], ct).ConfigureAwait(false)).GetValueOrDefault(unitId);

    private static DateOnly Date(string value) =>
        DateOnly.ParseExact(value, TemplateVariables.DateFormat, CultureInfo.InvariantCulture);
}
