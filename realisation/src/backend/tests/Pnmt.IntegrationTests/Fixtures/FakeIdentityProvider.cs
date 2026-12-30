using System.Collections.Concurrent;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>Fournisseur d'identité en mémoire, avec des pannes provoquées à la demande.</summary>
public sealed class FakeIdentityProvider : IIdentityProvider
{
    private static readonly Error Unavailable = new(
        ErrorCodes.IdentityUnavailable, "Indisponible.", ErrorCategory.Unavailable);

    private static readonly Error Duplicate = new(
        ErrorCodes.UserDuplicateEmail, "Courriel déjà utilisé.", ErrorCategory.Conflict);

    private int _createCalls;
    private int _setRolesFailures;

    public sealed class Account
    {
        public required string Email { get; init; }

        public bool Enabled { get; set; }

        public IReadOnlyList<string> Roles { get; set; } = [];

        public ConcurrentQueue<IdentityAction[]> Emails { get; } = new();

        public int SessionsEnded { get; set; }
    }

    public ConcurrentDictionary<string, Account> Accounts { get; } = new(StringComparer.Ordinal);

    public int CreateCalls => _createCalls;

    public bool Unreachable { get; set; }

    public bool RefuseDeletion { get; set; }

    /// <summary>Appelé après la création, avant la réponse à l'appelant.</summary>
    public Func<Task>? Created { get; set; }

    public void FailSetRoles(int times) => _setRolesFailures = times;

    public string Seed(string email)
    {
        var id = Guid.NewGuid().ToString();
        Accounts[id] = new Account { Email = email };
        return id;
    }

    public Account? ByEmail(string email) =>
        Accounts.Values.SingleOrDefault(a => string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase));

    public async Task<Result<string>> CreateUserAsync(NewIdentity identity, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _createCalls);
        if (Unreachable)
        {
            return Unavailable;
        }

        if (ByEmail(identity.Email) is not null)
        {
            return Duplicate;
        }

        var id = Seed(identity.Email);
        if (Created is { } hook)
        {
            await hook();
        }

        return id;
    }

    public Task<Result> DeleteUserAsync(string externalId, CancellationToken ct = default)
    {
        if (RefuseDeletion)
        {
            return Task.FromResult<Result>(Unavailable);
        }

        Accounts.TryRemove(externalId, out _);
        return Task.FromResult(Result.Success());
    }

    public Task<Result> SetEnabledAsync(string externalId, bool enabled, CancellationToken ct = default) =>
        Apply(externalId, account => account.Enabled = enabled);

    public Task<Result> SetRolesAsync(
        string externalId, IReadOnlyCollection<string> roles, CancellationToken ct = default)
    {
        if (Interlocked.Decrement(ref _setRolesFailures) >= 0)
        {
            return Task.FromResult<Result>(Unavailable);
        }

        return Apply(externalId, account => account.Roles = [.. roles.Order(StringComparer.Ordinal)]);
    }

    public Task<Result> SendActionsEmailAsync(
        string externalId, IReadOnlyCollection<IdentityAction> actions, CancellationToken ct = default) =>
        Apply(externalId, account => account.Emails.Enqueue([.. actions]));

    public Task<Result> EndSessionsAsync(string externalId, CancellationToken ct = default) =>
        Apply(externalId, account => account.SessionsEnded++);

    // Un compte semé en base seulement n'existe pas ici : il est ajouté à la première recopie.
    private Task<Result> Apply(string externalId, Action<Account> change)
    {
        if (Unreachable)
        {
            return Task.FromResult<Result>(Unavailable);
        }

        change(Accounts.GetOrAdd(externalId, id => new Account { Email = id }));
        return Task.FromResult(Result.Success());
    }
}
