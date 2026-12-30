using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Wolverine;

namespace Pnmt.ContractTests;

/// <summary>
/// API démarrée sans aucune dépendance externe : health checks « ready » retirés, Wolverine en mode solo sans
/// transport externe ni persistance durable. Les valeurs de configuration sont factices et jamais utilisées.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Test");
        builder.UseSetting("ConnectionStrings:Pnmt", "Host=unused.invalid;Database=unused");
        builder.UseSetting("Pnmt:Messaging:Host", "unused.invalid");
        builder.UseSetting("Pnmt:Messaging:UserName", "unused");
        builder.UseSetting("Pnmt:Messaging:Password", "unused");
        builder.UseSetting("Pnmt:Storage:Endpoint", "http://unused.invalid");
        builder.UseSetting("Pnmt:Storage:AccessKey", "unused");
        builder.UseSetting("Pnmt:Storage:SecretKey", "unused");
        // Exigée au démarrage de l'API ; tirée à chaque exécution.
        builder.UseSetting("Pnmt:StudentNumber:Keys:1", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        // Exigée de même ; aucun fournisseur d'identité n'est appelé.
        builder.UseSetting("Pnmt:Identity:BaseUrl", "http://unused.invalid");
        builder.UseSetting("Pnmt:Identity:AdminClientSecret", Guid.NewGuid().ToString("N"));

        builder.ConfigureTestServices(services =>
        {
            services.DisableAllExternalWolverineTransports();
            services.DisableAllWolverineMessagePersistence();
            services.RunWolverineInSoloMode();
            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                foreach (var check in options.Registrations.Where(check => check.Tags.Contains("ready")).ToArray())
                {
                    options.Registrations.Remove(check);
                }
            });
        });
    }
}
