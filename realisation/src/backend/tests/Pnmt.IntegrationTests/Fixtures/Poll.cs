namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>Attente sur condition, bornée dans le temps.</summary>
public static class Poll
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static async Task<T> UntilNotNullAsync<T>(Func<Task<T?>> probe)
        where T : class
    {
        using var deadline = new CancellationTokenSource(Timeout);
        while (true)
        {
            var value = await probe();
            if (value is not null)
            {
                return value;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), deadline.Token);
        }
    }
}
