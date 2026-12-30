using Microsoft.AspNetCore.Builder;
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
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Observability;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Infrastructure.Common.Storage;
using Pnmt.Workers;

var builder = WebApplication.CreateSlimBuilder(args);

var profiles = WorkerProfiles.Parse(builder.Configuration[WorkerProfiles.EnvironmentVariable]);

builder.AddPnmtObservability("pnmt-workers");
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
    ],
    profiles);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddPnmtCurrentUser();
builder.Services.AddPnmtStorage();
builder.Services.AddHealthChecks();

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
builder.Services.RequireIdentityProvider();
if (profiles.Contains(MessagingSetup.ConsumerProfile, StringComparer.Ordinal))
{
    builder.Services.RequireNotificationDelivery();
    builder.Services.AddAccessDailyJobs().AddAuditDailyJobs().AddNotificationDailyJobs();
}

var app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

await app.RunAsync();
