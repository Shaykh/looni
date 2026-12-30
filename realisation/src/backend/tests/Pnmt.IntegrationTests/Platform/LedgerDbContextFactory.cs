using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.IntegrationTests.Platform;

public sealed class LedgerDbContextFactory() : ModuleDesignTimeDbContextFactory<LedgerDbContext>(LedgerDbContext.Schema);
