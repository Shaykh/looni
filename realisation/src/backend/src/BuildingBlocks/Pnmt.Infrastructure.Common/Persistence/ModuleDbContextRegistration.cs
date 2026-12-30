namespace Pnmt.Infrastructure.Common.Persistence;

/// <summary>Inscription d'un <c>DbContext</c> de module, lue par <see cref="MigrationRunner"/>.</summary>
public sealed record ModuleDbContextRegistration(string Schema, Type ContextType);
