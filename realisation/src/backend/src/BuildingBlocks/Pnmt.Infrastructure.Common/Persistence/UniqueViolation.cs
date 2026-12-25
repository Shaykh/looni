using Npgsql;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Persistence;

/// <summary>
/// Traduit une violation d'unicité PostgreSQL en <see cref="Result"/> 409, d'après le nom de la contrainte.
/// </summary>
/// <remarks>
/// À placer <b>autour</b> de l'appel du bus (<c>IMessageBus.InvokeAsync</c>), pas dans le handler : l'exception
/// doit traverser la transaction Wolverine, qui annule alors les écritures et les messages en attente. Une
/// transaction PostgreSQL en échec ne peut plus être validée.
/// </remarks>
public static class UniqueViolation
{
    /// <param name="command">Appel du bus.</param>
    /// <param name="errorsByConstraint">Erreur de catégorie <c>Conflict</c> par nom de contrainte ou d'index unique.</param>
    public static async Task<Result<T>> GuardAsync<T>(
        Func<Task<Result<T>>> command, IReadOnlyDictionary<string, Error> errorsByConstraint)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(errorsByConstraint);

        try
        {
            return await command().ConfigureAwait(false);
        }
        catch (Exception exception) when (Find(exception, errorsByConstraint) is not null)
        {
            return Find(exception, errorsByConstraint)!;
        }
    }

    /// <inheritdoc cref="GuardAsync{T}"/>
    public static async Task<Result> GuardAsync(
        Func<Task<Result>> command, IReadOnlyDictionary<string, Error> errorsByConstraint)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(errorsByConstraint);

        try
        {
            return await command().ConfigureAwait(false);
        }
        catch (Exception exception) when (Find(exception, errorsByConstraint) is not null)
        {
            return Find(exception, errorsByConstraint)!;
        }
    }

    /// <summary>Erreur associée à la contrainte violée ; <c>null</c> si l'exception est d'une autre nature.</summary>
    public static Error? Find(Exception exception, IReadOnlyDictionary<string, Error> errorsByConstraint)
    {
        ArgumentNullException.ThrowIfNull(errorsByConstraint);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } name })
            {
                return errorsByConstraint.GetValueOrDefault(name);
            }
        }

        return null;
    }
}
