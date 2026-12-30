using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Pnmt.Access;
using Pnmt.Audit;
using Pnmt.Catalog;
using Pnmt.Digitization;
using Pnmt.Discovery;
using Pnmt.Ingestion;
using Pnmt.Notification;
using Pnmt.Organization;
using Pnmt.Preservation;
using Pnmt.Reporting;
using Pnmt.Rights;
using Pnmt.Workflow;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Observability;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Infrastructure.Common.Storage;
using Pnmt.Api.Commands;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;

const string ReadyTag = "ready";
const string CorsOriginsKey = "Pnmt:Cors:Origins";

// Les commandes sont retirées avant la configuration : sans valeur, elles absorberaient l'argument suivant.
var migrate = args.Contains(MigrationRunner.Argument, StringComparer.Ordinal);
var bootstrap = args.Contains(BootstrapAdminCommand.Argument, StringComparer.Ordinal);
var seed = args.Contains(SeedDemoCommand.Argument, StringComparer.Ordinal);
string[] commands = [MigrationRunner.Argument, BootstrapAdminCommand.Argument, SeedDemoCommand.Argument];
var builder = WebApplication.CreateBuilder(
    [.. args.Where(argument => !commands.Contains(argument, StringComparer.Ordinal))]);

builder.AddPnmtObservability("pnmt-api");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// Une requête illisible passe par ce gestionnaire, au lieu d'un 400 ou d'un 415 sans corps (Guide A7).
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddPnmtAuthorization(builder.Configuration);
builder.Services.AddPnmtStorage();
builder.Services.AddOpenApi();

// Aucune origine configurée : aucun appel inter-origine n'est autorisé. Jetons Bearer, donc sans cookies.
var corsOrigins = builder.Configuration.GetSection(CorsOriginsKey).Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(corsOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders(HeaderNames.ETag, HeaderNames.Location)));

builder.Services.AddOrganizationModule(builder.Configuration);
builder.Services.AddAccessModule(builder.Configuration);
builder.Services.AddCatalogModule(builder.Configuration);
builder.Services.AddWorkflowModule(builder.Configuration);
builder.Services.AddRightsModule(builder.Configuration);
builder.Services.AddIngestionModule(builder.Configuration);
builder.Services.AddDigitizationModule(builder.Configuration);
builder.Services.AddDiscoveryModule(builder.Configuration);
builder.Services.AddReportingModule(builder.Configuration);
builder.Services.AddPreservationModule(builder.Configuration);
builder.Services.AddNotificationModule(builder.Configuration);
builder.Services.AddAuditModule(builder.Configuration);

// Les modules sont inscrits, et avec eux leurs DbContext ; ni hôte, ni bus, ni serveur HTTP ne sont construits.
if (migrate)
{
    return await MigrationRunner.RunAsync(builder.Services);
}

builder.Host.UsePnmtMessaging(
    builder.Configuration,
    [
        typeof(OrganizationModule).Assembly,
        typeof(AccessModule).Assembly,
        typeof(CatalogModule).Assembly,
        typeof(WorkflowModule).Assembly,
        typeof(RightsModule).Assembly,
        typeof(IngestionModule).Assembly,
        typeof(DigitizationModule).Assembly,
        typeof(DiscoveryModule).Assembly,
        typeof(ReportingModule).Assembly,
        typeof(PreservationModule).Assembly,
        typeof(NotificationModule).Assembly,
        typeof(AuditModule).Assembly,
    ]);

builder.Services.AddOptions<MessagingOptions>().BindConfiguration(MessagingOptions.SectionName);
builder.Services.AddSingleton<RabbitMqHealthConnection>();
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString(MessagingSetup.DatabaseConnectionName)!, name: "postgresql", tags: [ReadyTag])
    .AddRabbitMQ(provider => provider.GetRequiredService<RabbitMqHealthConnection>().GetAsync(), name: "rabbitmq", tags: [ReadyTag])
    .AddCheck<S3HealthCheck>("s3", tags: [ReadyTag]);

// Commandes d'installation : le bus démarre, aucun serveur HTTP.
if (bootstrap || seed)
{
    builder.Services.AddSingleton<IServer, NoServer>();
}
else
{
    // Servir l'API exige la clé des numéros d'étudiant (D8) ; les commandes d'installation n'en ont pas l'usage.
    builder.Services.RequireStudentNumberKey();
}

if (seed)
{
    // Aucune requête dans ce processus : les commandes sont passées au nom de l'installation.
    builder.Services.Replace(ServiceDescriptor.Scoped<ICurrentUser, SeedActor>());
    builder.Services.Replace(ServiceDescriptor.Scoped<IScopeGuard, SeedActor>());
}

// Qui sert l'API recopie des comptes, et --bootstrap-admin ou --seed-demo en créent ; seul --migrate s'en passe (sorti plus haut).
builder.Services.RequireIdentityProvider();

var app = builder.Build();

if (bootstrap)
{
    return await BootstrapAdminCommand.RunAsync(app);
}

if (seed)
{
    return await SeedDemoCommand.RunAsync(app);
}

app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UsePnmtSubject();
app.UseAuthorization();
app.UsePnmtInputGuard();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }).AllowAnonymous();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Test"))
{
    app.MapOpenApi("/openapi/v1.json").AllowAnonymous();
}

app.MapOrganizationEndpoints();
app.MapAccessEndpoints();
app.MapCatalogEndpoints();
app.MapWorkflowEndpoints();
app.MapRightsEndpoints();
app.MapIngestionEndpoints();
app.MapDigitizationEndpoints();
app.MapDiscoveryEndpoints();
app.MapReportingEndpoints();
app.MapPreservationEndpoints();
app.MapNotificationEndpoints();
app.MapAuditEndpoints();

await app.RunAsync();
return 0;

/// <summary>Point d'entrée exposé aux tests (<c>WebApplicationFactory</c>).</summary>
public partial class Program;
