using FluentValidation;
using FluentValidation.Results;
using Wolverine.FluentValidation;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>
/// Remplace l'action par défaut de Wolverine, dont l'exception reprend le <c>ToString()</c> de la commande, donc
/// ses valeurs (aucune donnée personnelle dans les logs ni dans les traces).
/// </summary>
public sealed class RedactedFailureAction<T> : IFailureAction<T>
{
    public void Throw(T message, IReadOnlyList<ValidationFailure> failures) =>
        throw new ValidationException($"Validation failed for {typeof(T).Name}.", failures, appendDefaultMessage: false);
}
