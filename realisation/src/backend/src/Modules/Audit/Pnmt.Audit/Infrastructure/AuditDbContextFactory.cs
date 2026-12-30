using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.Audit.Infrastructure;

public sealed class AuditDbContextFactory() : ModuleDesignTimeDbContextFactory<AuditDbContext>(AuditModule.Name);
