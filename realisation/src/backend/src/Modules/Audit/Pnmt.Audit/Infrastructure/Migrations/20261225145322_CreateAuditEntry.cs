using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Audit.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CreateAuditEntry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            // Écrit à la main : EF Core ne produit ni PARTITION BY ni déclencheur.
            migrationBuilder.Sql(
                """
                CREATE TABLE audit.audit_entry (
                    id uuid NOT NULL,
                    occurred_at timestamp with time zone NOT NULL,
                    actor_user_id uuid,
                    actor_roles text[] NOT NULL,
                    action text NOT NULL,
                    resource_type text,
                    resource_id uuid,
                    scope_unit_id uuid,
                    ip inet,
                    user_agent text,
                    correlation_id text NOT NULL,
                    before jsonb,
                    after jsonb,
                    outcome text NOT NULL,
                    CONSTRAINT pk_audit_entry PRIMARY KEY (id, occurred_at),
                    CONSTRAINT ck_audit_entry_outcome CHECK (outcome IN ('success', 'denied', 'failed'))
                ) PARTITION BY RANGE (occurred_at);

                CREATE FUNCTION audit.refuse_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'audit.audit_entry is append-only: % refused', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END
                $$;

                -- Le déclencheur de ligne est recopié sur chaque partition. ALWAYS : il reste actif avec
                -- session_replication_role = replica.
                CREATE TRIGGER tr_audit_entry_append_only BEFORE UPDATE OR DELETE ON audit.audit_entry
                    FOR EACH ROW EXECUTE FUNCTION audit.refuse_change();

                -- TRUNCATE ne déclenche aucun déclencheur de ligne, et un déclencheur d'instruction n'est pas
                -- recopié : il en faut un sur la table et un sur chaque partition.
                CREATE FUNCTION audit.protect_table(target regclass) RETURNS void LANGUAGE plpgsql AS $$
                BEGIN
                    EXECUTE format('CREATE TRIGGER tr_audit_entry_no_truncate BEFORE TRUNCATE ON %s '
                        'FOR EACH STATEMENT EXECUTE FUNCTION audit.refuse_change()', target);
                    EXECUTE format('ALTER TABLE %s ENABLE ALWAYS TRIGGER tr_audit_entry_no_truncate', target);
                    EXECUTE format('ALTER TABLE %s ENABLE ALWAYS TRIGGER tr_audit_entry_append_only', target);
                END
                $$;

                SELECT audit.protect_table('audit.audit_entry');

                CREATE TABLE audit.audit_entry_default PARTITION OF audit.audit_entry DEFAULT;
                SELECT audit.protect_table('audit.audit_entry_default');

                -- Partition d'un mois civil (UTC), protégée ; sans effet si elle existe.
                CREATE FUNCTION audit.create_monthly_partition(month date) RETURNS void LANGUAGE plpgsql AS $$
                DECLARE
                    first_day timestamp := date_trunc('month', month::timestamp);
                    partition_name text := 'audit_entry_' || to_char(first_day, 'YYYY_MM');
                BEGIN
                    IF to_regclass('audit.' || partition_name) IS NOT NULL THEN
                        RETURN;
                    END IF;

                    EXECUTE format('CREATE TABLE audit.%I PARTITION OF audit.audit_entry FOR VALUES FROM (%L) TO (%L)',
                        partition_name,
                        first_day AT TIME ZONE 'UTC',
                        (first_day + interval '1 month') AT TIME ZONE 'UTC');
                    PERFORM audit.protect_table(format('audit.%I', partition_name)::regclass);
                END
                $$;

                -- Mois de l'application de la migration et les douze suivants.
                SELECT audit.create_monthly_partition(
                    (date_trunc('month', now() AT TIME ZONE 'UTC') + make_interval(months => offset_months))::date)
                FROM generate_series(0, 12) AS offset_months;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Supprime le journal et ses partitions : à n'exécuter qu'après archivage.
            migrationBuilder.Sql(
                """
                DROP TABLE audit.audit_entry;
                DROP FUNCTION audit.create_monthly_partition(date);
                DROP FUNCTION audit.protect_table(regclass);
                DROP FUNCTION audit.refuse_change();
                """);
        }
    }
}
