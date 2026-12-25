using Microsoft.EntityFrameworkCore;

namespace Pnmt.Infrastructure.Common.Persistence;

public static class UnitDescendantMapping
{
    public const string Schema = "organization";
    public const string View = "v_unit_descendants";

    /// <summary>Rend la vue lisible par un <c>DbContext</c> de module, sans la faire entrer dans ses migrations.</summary>
    /// <remarks>
    /// Déclarée comme table exclue des migrations plutôt que par <c>ToView</c> : avec un schéma par défaut,
    /// l'instantané généré pour <c>ToView</c> ne se charge pas (<c>ToTable(null, …)</c>).
    /// </remarks>
    public static ModelBuilder MapUnitDescendants(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<UnitDescendant>(entity =>
        {
            entity.HasNoKey();
            entity.ToTable(View, Schema, table => table.ExcludeFromMigrations());
            entity.Property(row => row.AncestorId).HasColumnName("ancestor_id");
            entity.Property(row => row.DescendantId).HasColumnName("descendant_id");
        });

        return modelBuilder;
    }
}
