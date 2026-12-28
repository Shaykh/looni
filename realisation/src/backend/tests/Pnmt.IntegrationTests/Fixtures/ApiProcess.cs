using System.Diagnostics;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>Exécution de <c>Pnmt.Api</c> dans un processus à part, comme en exploitation.</summary>
public static class ApiProcess
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    /// <summary><c>Pnmt.Api --migrate</c> avec la seule configuration donnée.</summary>
    public static Task<(int ExitCode, string Output)> MigrateAsync(string connectionString, CancellationToken ct) =>
        RunAsync(
            "--migrate",
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:Pnmt"] = connectionString },
            ct);

    /// <summary><c>Pnmt.Api</c> avec cet argument et la seule configuration donnée.</summary>
    public static async Task<(int ExitCode, string Output)> RunAsync(
        string argument, IReadOnlyDictionary<string, string?> settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Pnmt.Api.dll"));
        start.ArgumentList.Add(argument);
        start.Environment["DOTNET_ENVIRONMENT"] = "Test";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Test";
        foreach (var (key, value) in settings)
        {
            start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        }

        using var process = Process.Start(start)!;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(Timeout);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var errors = process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            return (process.ExitCode, await output + await errors);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }
}
