# PNMT-CI — Guide de conception technique

> Version 0.2 · 2026-12-25 · Statut : **à valider (Gate 2)**, corrigé en itération 01 (A4, A6, A7, A8)
> Conventions de code applicables à `realisation/`. En cas de doute : le contrat (`docs/`) prime, puis ce guide, puis les conventions déjà présentes dans le code.

## Table des matières

- **Partie A — Backend (.NET)** : [A1 Organisation](#a1-organisation) · [A2 Nommage](#a2-nommage) · [A3 Domaine](#a3-domaine) · [A4 Cas d'usage](#a4-cas-dusage) · [A5 Persistance](#a5-persistance) · [A6 API](#a6-api) · [A7 Erreurs](#a7-erreurs-et-codes-stables) · [A8 Autorisation](#a8-autorisation) · [A9 Événements](#a9-événements-et-outbox) · [A10 Fichiers](#a10-fichiers) · [A11 Résilience](#a11-résilience) · [A12 Observabilité](#a12-observabilité) · [A13 Configuration](#a13-configuration-et-secrets) · [A14 Tests](#a14-tests)
- **Partie B — Web** : [B1 Organisation](#b1-organisation) · [B2 Client API](#b2-client-api-et-état-serveur) · [B3 Authentification](#b3-authentification) · [B4 Composants et formulaires](#b4-composants-et-formulaires) · [B5 Portail public](#b5-portail-public) · [B6 Accessibilité et i18n](#b6-accessibilité-et-internationalisation) · [B7 Tests](#b7-tests)
- **Partie C — Transverse** : [C1 Langue](#c1-langue) · [C2 Git](#c2-git) · [C3 Contrats](#c3-contrats-et-précédence) · [C4 Dépendances](#c4-dépendances) · [C5 Checklist de pull request](#c5-checklist-de-pull-request)

---

# Partie A — Backend (.NET)

## A1. Organisation

- .NET 10, C# récent, `Nullable` activé, `TreatWarningsAsErrors`, analyseurs .NET + `Meziantou.Analyzer`, versions centralisées dans `Directory.Packages.props`.
- Structure : `PNMT-CI-Architecture-Technique.md` §4. Un projet par module, couches par dossiers (`Domain`, `Application`, `Infrastructure`, `Endpoints`), un projet `Contracts` par module.
- **Règles de dépendance** (DAT §4.3) vérifiées par `Pnmt.ArchitectureTests` (ArchUnitNET) :
  - `Domain` : liste blanche — `Pnmt.SharedKernel`, le `Domain` du même module et la BCL ; tout le reste est interdit, `Pnmt.Infrastructure.Common` compris.
  - `Application` : jamais l'`Infrastructure` ni les `Endpoints` de son module ; les abstractions transverses de `Pnmt.Infrastructure.Common` (`ICurrentUser`, `IIntegrationEventPublisher`, `IObjectStorage`, `Policies`) sont autorisées.
  - Un module ne référence un autre module que par son projet `Contracts`.

```csharp
[Theory]
[MemberData(nameof(ModuleNames))]
public void Domain_only_depends_on_shared_kernel_its_own_domain_and_bcl(string module)
{
    var domain = $@"Pnmt\.{module}\.Domain";
    IArchRule rule = Types().That().ResideInNamespaceMatching($@"^{domain}(\..*)?$")
        .Should().NotDependOnAny(Types(true).That().ResideInNamespaceMatching(
            $@"^(?!(Pnmt\.SharedKernel|{domain}|System|Microsoft\.CSharp)(\.|$)).+"))
        .WithoutRequiringPositiveResults();
    rule.Check(Architecture);
}

[Fact]
public void Modules_only_reference_other_modules_through_contracts()
{
    foreach (var module in Modules.All)
        Types().That().ResideInNamespace($"Pnmt.{module}", true)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(
                $@"Pnmt\.(?!{module}\b)(?!.*\.Contracts)[A-Za-z]+\.(Domain|Application|Infrastructure|Endpoints).*"))
            .Check(Architecture);
}
```

- Chaque module expose une méthode d'enregistrement et de mappage :

```csharp
public static class CatalogModule
{
    public const string Name = "catalog";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddCatalogModule(this IServiceCollection services, IConfiguration config)
    {
        // Socle : schéma, snake_case, historique __ef_migrations, Outbox et prise en compte par --migrate.
        services.AddModuleDbContext<CatalogDbContext>(Name);
        services.AddSingleton<ICatalogModule, CatalogModuleFacade>();   // ouvre sa propre portée (A4)
        return services;
    }

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        DocumentEndpoints.Map(app.MapGroup("/api/backoffice/v1/documents").WithTags("Documents"));
        return app;
    }
}
```

## A2. Nommage

| Élément | Convention | Exemple |
|---|---|---|
| Code, identifiants | Anglais, sans accent | `DocumentVersion`, `SubmitDocument` |
| Namespaces | `Pnmt.<Module>.<Couche>.<Sous-domaine>` | `Pnmt.Workflow.Application.Validation` |
| Cas d'usage | Verbe + nom = `operationId` en PascalCase | `operationId: submitDocument` → `SubmitDocument` |
| Commande / requête | `record` `<CasDUsage>Command` / `<CasDUsage>Query` | `SubmitDocumentCommand` |
| Handler | `<CasDUsage>Handler` (classe statique Wolverine) | `SubmitDocumentHandler` |
| Événement d'intégration | `<Fait>V<N>` | `DocumentPublishedV1` |
| Tables, colonnes | `snake_case` (convention EF automatique) | `document_version.academic_year` |
| Codes d'erreur | `<domaine>.<erreur>` en minuscules | `document.incomplete` |
| Tests | `Methode_condition_resultat` ou phrase en anglais | `Validator_who_is_author_is_refused` |

Messages utilisateurs et libellés : **français**, dans les ressources du front, qui affiche d'après le **code** d'erreur (`errors.fr.ts`). Le domaine peut porter un libellé français par défaut dans ses erreurs (`detail` du problem+json) ; aucun traitement ne s'appuie sur ce texte.

## A3. Domaine

- **Agrégats** : classes avec constructeur privé + fabrique statique, invariants protégés, collections exposées en `IReadOnlyCollection`. Pas d'annotations EF dans le domaine.
- **Value objects** : `record` immuables validés à la construction (`PnmtId`, `AcademicYear`, `Sha256`, `AccessLevel`).
- **Résultat** : les règles métier renvoient `Result` / `Result<T>` (pas d'exception pour un cas métier prévu) ; les exceptions sont réservées aux erreurs techniques.
- **Événements de domaine** : collectés dans l'agrégat, publiés après `SaveChanges` en événements d'intégration si nécessaire.
- **Horloge** : `TimeProvider` injecté (jamais `DateTime.Now`).

```csharp
public sealed record PnmtId
{
    private static readonly Regex Pattern = new(@"^PNMT-\d{4}-\d{6}$", RegexOptions.Compiled);
    public string Value { get; }
    private PnmtId(string value) => Value = value;

    public static Result<PnmtId> Parse(string value) =>
        Pattern.IsMatch(value) ? new PnmtId(value) : Errors.Document.InvalidPnmtId(value);

    public static PnmtId From(int year, long sequence) => new($"PNMT-{year:D4}-{sequence:D6}");
    public override string ToString() => Value;
}

public sealed class WorkflowInstance : AggregateRoot
{
    public WorkflowStatus Status { get; private set; }
    public int CurrentLevel { get; private set; }
    private readonly List<Decision> _decisions = [];
    public IReadOnlyCollection<Decision> Decisions => _decisions;

    public Result RequestCorrection(UserId validator, string reason, DocumentParticipants participants, DateTimeOffset now)
    {
        if (Status != WorkflowStatus.PendingValidation)
            return Errors.Workflow.InvalidTransition(Status, WorkflowStatus.InCorrection);
        if (participants.Includes(validator))
            return Errors.Workflow.SelfValidationForbidden();          // RG séparation des tâches
        if (string.IsNullOrWhiteSpace(reason) || reason.Length < 10)
            return Errors.Workflow.ReasonRequired();

        _decisions.Add(Decision.Create(DecisionKind.RequestCorrection, CurrentLevel, validator, reason, Status, WorkflowStatus.InCorrection, now));
        Status = WorkflowStatus.InCorrection;
        Raise(new CorrectionRequested(Id, validator));
        return Result.Success();
    }
}
```

## A4. Cas d'usage

- **CQRS léger** : une commande modifie, une requête lit. Les requêtes peuvent lire via EF en `AsNoTracking()` et projeter directement en DTO.
- **Un fichier par cas d'usage** : commande, validateur, handler.
- **Bus** : Wolverine (handlers statiques découverts par convention). Middlewares (équivalent décorateurs) appliqués dans cet ordre : journalisation/trace → transaction + Outbox (ouverte par Wolverine) → validation (FluentValidation ; rien n'est écrit si elle échoue) → audit (attribut `[Audited("workflow.request-correction")]`, posé sur la **commande**) → handler → enregistrement et commit.
- **Accès aux données** : le handler dépend d'une abstraction déclarée dans `Application` (ici `IWorkflowInstances`), implémentée dans `Infrastructure` avec le `DbContext` du module et enregistrée **par type** (Wolverine y reconnaît alors le `DbContext` de la transaction). Il n'injecte jamais le `DbContext` lui-même (règle A1).
- **Façade d'un autre module** (`I<Module>Module`) : singleton qui ouvre sa propre portée à chaque appel ; elle ne lit que les données validées.
- **Portée** : signature unique `await scope.CheckAsync(unitId, ct)`, qui renvoie un `Result` (`access.out-of-scope`).
- **Un `Result` en échec annule la commande** : le socle annule la transaction du `DbContext` (y compris les `SaveChanges` déjà faits) et abandonne les messages publiés ; seule l'entrée d'audit part, hors transaction. `[Transactional]` est refusé au démarrage sur une commande renvoyant un `Result` : la transaction est automatique. Une commande a un seul handler, contrôlé aussi au démarrage. **Limites** : un appel externe (Keycloak, S3) n'est pas annulé, il faut le compenser ; une commande appelée depuis un handler a sa propre transaction et n'est pas annulée avec l'appelante : partager plutôt un service d'`Application`.
- **Un handler ne modifie un agrégat qu'après son dernier contrôle** : la règle reste la norme, l'annulation est un filet de sécurité. Chaque module a un test « échec sans écriture ».

```csharp
[Audited("workflow.request-correction")]
public sealed record RequestDocumentCorrectionCommand(Guid DocumentId, string Reason, uint ExpectedVersion);

public sealed class RequestDocumentCorrectionValidator : AbstractValidator<RequestDocumentCorrectionCommand>
{
    public RequestDocumentCorrectionValidator() =>
        RuleFor(c => c.Reason).NotEmpty().MinimumLength(10).MaximumLength(4000);
}

public static class RequestDocumentCorrectionHandler
{
    public static async Task<Result<ManagedDocumentDto>> Handle(
        RequestDocumentCorrectionCommand cmd,
        IWorkflowInstances instances,
        ICurrentUser user,
        IScopeGuard scope,
        ICatalogModule catalog,
        IIntegrationEventPublisher events,
        TimeProvider clock,
        CancellationToken ct)
    {
        var instance = await instances.FindOpenByDocumentAsync(cmd.DocumentId, ct);
        if (instance is null) return Errors.Document.NotFound(cmd.DocumentId);

        var doc = await catalog.GetDocumentAccessViewAsync(cmd.DocumentId, ct);
        var inScope = await scope.CheckAsync(doc.OwnerUnitId, ct);     // POL-014 : portée
        if (inScope.IsFailure) return inScope.Error;
        instances.CheckConcurrency(instance, cmd.ExpectedVersion);            // ETag → 412

        var result = instance.RequestCorrection(user.Id, cmd.Reason, doc.Participants, clock.GetUtcNow());
        if (result.IsFailure) return result.Error;

        await events.PublishAsync(new CorrectionRequestedV1(doc.Id, instance.CurrentVersionId, instance.LastDecisionId, doc.CreatedBy), ct);
        return await catalog.GetManagedDocumentAsync(cmd.DocumentId, ct);
    }
}
```

## A5. Persistance

- Un `DbContext` par module, schéma = nom du module en minuscules ; configurations `IEntityTypeConfiguration<T>` dans `Infrastructure/Configurations`.
- `UseSnakeCaseNamingConvention()` ; identifiants `Guid` v7 générés par l'application (`Guid.CreateVersion7()`).
- Concurrence optimiste via `xmin` (`.IsRowVersion()` sur une propriété `uint Version`), exposée en ETag (`W/"<version>"`) ; `If-Match` obligatoire pour les modifications du back-office.
- Métadonnées spécifiques : `JsonDocument` mappé en `jsonb`, validé par le schéma JSON du type (`JsonSchema.Net`) avant écriture.
- Lectures volumineuses : `AsNoTracking()`, projection `Select`, pagination obligatoire (max 100).
- **Migrations** : `dotnet ef migrations add <Nom> -p src/Modules/<M>/Pnmt.<M> -s src/Pnmt.Api -c <M>DbContext` ; nom explicite (`AddEmbargoReason`) ; revue du SQL généré (`dotnet ef migrations script`) ; jamais de perte de données sans procédure expand/contract.
- Interdiction de `FromSqlRaw` avec concaténation ; SQL brut seulement via `FromSql($"...")` interpolé paramétré ou Dapper paramétré.

## A6. API

- **Minimal APIs**, groupées par ressource ; chaque endpoint porte **exactement** l'`operationId` du contrat (`.WithName("submitDocument")`) et sa politique.
- Routes, paramètres, codes de statut et schémas = contrat `openapi.yaml`. Un test compare le document OpenAPI généré au contrat (chemins, méthodes, `operationId`, codes de réponse).
- Pagination : `page`, `pageSize` (≤ 100), réponse `{ page, pageSize, totalItems, items }` ; partenaires : curseur opaque.
- Concurrence : `ETag` en réponse des lectures unitaires, `If-Match` sur `PATCH`/`PUT`/transitions ; absent → `428`, périmé → `412`. Exceptions : `updateDiscipline` et `updateAffiliation`, ressources sans lecture unitaire, donc sans `ETag`.
- Dates en ISO 8601 UTC ; montants et identifiants jamais en `float`.
- Upload : `multipart/form-data` en flux (pas de mise en mémoire du fichier), limites par endpoint (`RequestSizeLimit`).

```csharp
public static class ValidationEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapPost("/{documentId:guid}/request-correction", async (
                Guid documentId, ReasonInput body, [FromHeader(Name = "If-Match")] string? ifMatch,
                IMessageBus bus, CancellationToken ct) =>
            {
                var expected = ETag.ParseRequired(ifMatch);   // Result<uint>
                if (expected.IsFailure)
                {
                    return expected.ToHttpResult(_ => Results.Empty);   // 428 ou 412
                }

                var result = await bus.InvokeAsync<Result<ManagedDocumentDto>>(
                    new RequestDocumentCorrectionCommand(documentId, body.Reason, expected.Value), ct);
                return result.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithName("requestDocumentCorrection")
            .RequireAuthorization(Policies.Pol014)
            .Produces<ManagedDocumentDto>()
            .ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412)
            .ProducesValidationProblem(422);   // 400 par défaut
    }
}
```

## A7. Erreurs et codes stables

- Format : `application/problem+json` (RFC 9457) avec `code` stable et `traceId`.
- `Result.Error` → statut HTTP par catégorie : `Validation` 422, `NotFound` 404, `Forbidden` 403, `Conflict` 409, `Gone` 410, `PreconditionFailed` 412, `Unavailable` 503.
- Un gestionnaire global transforme les exceptions non gérées en `500` sans détail technique (détail dans les logs).

**Catalogue initial des codes** (à compléter à chaque itération ; un test vérifie que tout code émis est listé ici) :

| Code | HTTP | Signification |
|---|---|---|
| `request.invalid` | 400 | Paramètres invalides |
| `validation.failed` | 422 | Données invalides (détail dans `errors`, toujours présent avec ce code et facultatif avec les autres codes 422) |
| `auth.required` | 401 | Authentification requise |
| `auth.mfa-required` | 403 | Second facteur requis pour ce rôle |
| `access.denied` | 403 | Droits insuffisants |
| `access.out-of-scope` | 403 | Ressource hors de la portée de l'utilisateur |
| `access.login-required` | 401 | Contenu réservé aux utilisateurs authentifiés |
| `access.institution-only` | 403 | Contenu réservé aux membres de l'établissement |
| `access.guests-only` | 403 | Contenu réservé aux invités désignés |
| `document.not-found` | 404 | Document introuvable ou non visible |
| `document.embargoed` | 403 | Contenu sous embargo |
| `document.withdrawn` | 410 | Document retiré |
| `document.incomplete` | 422 | Dossier incomplet (détail dans `errors`) |
| `document.invalid-transition` | 409 | Transition d'état interdite |
| `document.self-validation-forbidden` | 403 | Validateur auteur ou déposant du document |
| `document.main-file-not-ready` | 409 | Fichier principal en cours de traitement ou rejeté |
| `document.invalid-specific-metadata` | 422 | Métadonnées spécifiques non conformes au schéma du type |
| `rights.authorization-required` | 422 | Élargissement de diffusion sans autorisation enregistrée |
| `rights.download-less-restrictive` | 422 | Niveau de téléchargement moins restrictif que la consultation |
| `file.too-large` | 413 | Fichier trop volumineux |
| `file.unsupported-type` | 415 | Format non accepté |
| `file.checksum-mismatch` | 422 | Empreinte déclarée différente |
| `concurrency.precondition-required` | 428 | `If-Match` manquant |
| `concurrency.stale` | 412 | Ressource modifiée entre-temps |
| `organization.invalid-parent-type` | 422 | Type d'unité incompatible avec le parent |
| `user.role-not-assignable` | 403 | Rôle non attribuable par l'acteur |
| `batch.not-assigned` | 403 | Lot non affecté au prestataire |
| `batch.closed` | 409 | Lot clos |
| `user.self-change-forbidden` | 403 | Action interdite sur son propre compte |
| `organization.not-found` | 404 | Unité introuvable ou non visible |
| `discipline.not-found` | 404 | Discipline introuvable |
| `user.not-found` | 404 | Compte introuvable ou non visible |
| `user.role-assignment-not-found` | 404 | Affectation de rôle introuvable |
| `affiliation.not-found` | 404 | Affiliation introuvable |
| `affiliation.request-not-found` | 404 | Demande d'affiliation introuvable |
| `organization.duplicate` | 409 | Nom ou sigle déjà utilisé par une unité active |
| `organization.has-active-children` | 409 | Désactivation refusée : sous-unités actives (RG-005) |
| `organization.email-domain-taken` | 409 | Domaine de courriel déjà déclaré par un autre établissement (RG-007) |
| `discipline.duplicate-code` | 409 | Code de discipline déjà utilisé |
| `user.duplicate-email` | 409 | Courriel déjà utilisé par un compte (RG-015) |
| `user.last-national-admins` | 409 | Il doit rester deux `national-admin` actifs et déjà connectés avec leur second facteur (RG-027) |
| `user.role-already-assigned` | 409 | Rôle déjà attribué sur cette portée |
| `affiliation.request-pending` | 409 | Demande déjà en attente pour cet établissement (RG-036) |
| `affiliation.request-already-decided` | 409 | Demande d'affiliation déjà traitée |
| `organization.invalid-move` | 422 | Déplacement impossible (établissement, unité elle-même ou descendant) |
| `identity.unavailable` | 503 | Fournisseur d'identité indisponible |
| `server.error` | 500 | Erreur interne (sans détail) |

## A8. Autorisation

- Registre unique `Policies` (constantes `Pol001`… = `"POL-001"`…) ; `FallbackPolicy` = utilisateur authentifié **et** refus si aucun `RequireAuthorization` n'est déclaré (test de couverture).
- Politique d'endpoint = rôles (`PNMT-CI-Securite.md` §6) ; condition contextuelle dans le handler via `IScopeGuard`, `IAccessDecisionService`.
- **Une seule exigence par politique** : `RequireUsableRole(rôles…)`, au moins un rôle utilisable parmi ceux admis (`PNMT-CI-Securite.md` §9). Elle choisit elle-même entre `auth.mfa-required` et `access.denied` ; la MFA n'est jamais une exigence séparée, qui bloquerait les rôles non sensibles admis par la même politique.
- Jamais de contrôle de droits dans le front comme seule protection : `allowedActions` sert à l'affichage, l'API décide.

```csharp
public static class AuthorizationSetup
{
    public static void AddPnmtPolicies(this AuthorizationOptions o)
    {
        o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        o.AddPolicy(Policies.Pol014, p => p.RequireUsableRole(Role.Validator));
        o.AddPolicy(Policies.Pol031, p => p.RequireAssertion(_ => true)); // anonyme ; décision dans le handler
        // ... une ligne par POL, tests de couverture dans Pnmt.ContractTests
    }
}
```

## A9. Événements et Outbox

- Tout événement publié figure au catalogue (`docs/events/catalogue-evenements.md`) ; le type .NET porte un attribut `[IntegrationEvent("workflow.document-published.v1", Classification.Internal)]`.
- Publication **uniquement** via `IIntegrationEventPublisher` dans un handler de commande (transaction automatique, A4 ; Outbox Wolverine + EF Core) — jamais d'envoi direct à RabbitMQ.
- Consommateurs idempotents (Inbox Wolverine) et tolérants à l'ordre (comparer `versionNumber`).
- Les payloads ne contiennent ni nom, ni courriel, ni motif : des identifiants (classification `internal`).
- Test de contrat : sérialisation de chaque événement comparée à un exemple validé (`Verify`) et champs attendus du catalogue.

## A10. Fichiers

- Accès S3 via `IObjectStorage` (Infrastructure.Common) : `PutAsync(bucket, key, stream, sha256)`, `GetPresignedUrlAsync(bucket, key, ttl)`, `OpenReadAsync`.
- Jamais de fichier temporaire hors du répertoire de travail du pod (`/tmp` monté en `emptyDir` avec limite) ; nettoyage systématique (`await using`).
- Calcul d'empreinte en flux pendant l'upload (`IncrementalHash`).
- Outils externes (OCRmyPDF, veraPDF, ClamAV) appelés via `IProcessRunner` avec délai maximal, limite mémoire et capture de la sortie ; codes de retour interprétés explicitement.

## A11. Résilience

- Appels HTTP sortants (Keycloak admin) : `AddStandardResilienceHandler()` (retry exponentiel, circuit breaker, timeout).
- Relais SMTP : délai maximal par envoi (15 s), reprises par la messagerie puis DLQ ; seul un refus définitif de l'**adresse**, attesté par un code étendu désignant la boîte (`5.1.1`, `5.1.2`, `5.1.3`, `5.1.6`, `5.1.10`, `5.2.1`), n'est pas retenté. Tout autre refus, dont un `550` sans code étendu ou en `5.7.x` (relais, politique), est retenté puis placé en DLQ. Hors `Development` et `Test`, seuls `StartTls` et `SslOnConnect` sont acceptés au démarrage ; un identifiant SMTP avec `None` est refusé partout.
- Messagerie : politique de reprise Wolverine (§6 DAT) ; DLQ supervisée.
- Recherche indisponible : le portail affiche un message dégradé et la navigation par référentiel reste servie par PostgreSQL.
- Démarrage : sondes `/health/live` (processus) et `/health/ready` (PG, RabbitMQ, OpenSearch, S3 accessibles).

## A12. Observabilité

- OpenTelemetry : traces (ASP.NET Core, HttpClient, EF Core, Wolverine), métriques (runtime, HTTP, métier), logs Serilog structurés vers OTLP.
- Logs : JSON, niveau `Information` en production, **jamais** de données personnelles en clair (courriel masqué, pas de nom, pas de contenu de fichier), `correlationId` systématique.
- Métriques métier : `pnmt_documents_submitted_total`, `pnmt_ingestion_pages_processed_total`, `pnmt_ingestion_duration_seconds`, `pnmt_ocr_confidence`, `pnmt_access_denied_total{reason}`, `pnmt_integrity_failures_total`.

## A13. Configuration et secrets

- `appsettings.json` (valeurs non sensibles) + variables d'environnement (`Pnmt__Storage__Endpoint`) ; options typées validées au démarrage (`ValidateOnStart`).
- Secrets : jamais dans le dépôt ni les images ; local = `dotnet user-secrets` ou `.env` non suivi (`.env.example` fourni) ; environnements = Vault + External Secrets.
- Feature flags simples via configuration (`Pnmt:Features:SelfRegistration`).

## A14. Tests

| Niveau | Outil | Couvre | Emplacement |
|---|---|---|---|
| Unitaire | xUnit v3, Shouldly, NSubstitute | Domaine (transitions, invariants), décision d'accès (table de vérité), validateurs | `tests/Pnmt.<Module>.UnitTests` |
| Architecture | ArchUnitNET | Règles de dépendance, conventions de nommage | `tests/Pnmt.ArchitectureTests` |
| Intégration | Testcontainers (PG, RabbitMQ, S3 de développement ADR-002, OpenSearch, Keycloak) + `WebApplicationFactory` | Endpoints de bout en bout, Outbox, consommateurs, migrations | `tests/Pnmt.IntegrationTests` |
| Contrat | Tests dédiés | OpenAPI ↔ endpoints, `x-policy` ↔ politiques, événements ↔ catalogue, codes d'erreur ↔ catalogue | `tests/Pnmt.ContractTests` |
| Sécurité | Intégration | Pour chaque POL : cas autorisé + refus par rôle + refus par portée ; non-fuite de la recherche | `tests/Pnmt.IntegrationTests/Security` |

- Nommer les tests d'après les critères d'acceptation quand ils les prouvent (`US012_validator_requests_correction_with_reason`) : le cahier de recette y renvoie.
- Données : générateurs `Bogus`, aucune donnée réelle.
- Un test qui échoue n'est jamais désactivé pour faire passer la CI sans décision écrite dans la note de réalisation.

---

# Partie B — Web

## B1. Organisation

Monorepo **pnpm** dans `realisation/src/web` :

```
realisation/src/web/
├── package.json  pnpm-workspace.yaml  tsconfig.base.json  eslint.config.js
├── apps/
│   ├── portal/          # Next.js (App Router), rendu serveur, public
│   └── backoffice/      # React + Vite (SPA), authentifié
└── packages/
    ├── api-client/      # types générés depuis openapi.yaml + client openapi-fetch
    ├── ui/              # composants partagés (Mantine + thème PNMT), accessibles
    └── config/          # ESLint, Prettier, tsconfig partagés
```

- TypeScript strict, ESLint (`typescript-eslint`, `jsx-a11y`), Prettier.
- Bibliothèque de composants : **Mantine** (MIT), thème unique dans `packages/ui`.
- Organisation des apps par fonctionnalité (`features/documents`, `features/validation`…), pas par type technique.

## B2. Client API et état serveur

- Types générés : `openapi-typescript ../../../../../docs/api-reference/openapi.yaml -o src/schema.d.ts` (exécuté dans `packages/api-client`) (script `pnpm gen:api`, vérifié en CI : aucun écart non commité).
- Client : `openapi-fetch` typé, intercepteur qui ajoute le jeton, le `If-Match` et transforme les `problem+json` en `ApiError { code, status, errors }`.
- Back-office : **TanStack Query** (clés par ressource, invalidation après mutation, `staleTime` 30 s) ; aucune donnée serveur dupliquée dans un état global.
- Portail : appels côté serveur (React Server Components) pour les pages publiques, cache Next.js `revalidate` 60 s pour les réponses anonymes uniquement.
- Messages d'erreur : mappés depuis `code` vers des libellés français (`packages/ui/src/errors.fr.ts`).

```ts
export const api = createClient<paths>({ baseUrl: env.API_BASE_URL });
api.use(authMiddleware(getAccessToken), problemMiddleware());

export function useRequestCorrection(documentId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ reason, etag }: { reason: string; etag: string }) => {
      const { data, error } = await api.POST('/api/backoffice/v1/documents/{documentId}/request-correction', {
        params: { path: { documentId }, header: { 'If-Match': etag } },
        body: { reason },
      });
      if (error) throw error;
      return data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['documents', documentId] }),
  });
}
```

## B3. Authentification

- OIDC **Authorization Code + PKCE** sur Keycloak ; back-office : `oidc-client-ts` (jetons en mémoire, refresh silencieux, pas de `localStorage`) ; portail : session serveur (`next-auth`/Auth.js avec fournisseur Keycloak, cookie `HttpOnly`, `Secure`, `SameSite=Lax`), le jeton n'est jamais exposé au navigateur : ni dans le HTML, ni dans `/api/auth/session`, ni dans une réponse ; il n'existe côté navigateur que dans le cookie de session chiffré par le serveur. Version retenue : `next-auth` 4 (stable) ; la version 5 est en bêta.
- L'interface s'appuie sur `GET /me` (rôles, portées) et sur `allowedActions` des ressources pour afficher les actions ; elle ne décide jamais seule.
- Déconnexion : fin de session Keycloak, sans jeton dans une URL (l'`id_token` porte le nom et le courriel). Portail : fermeture de serveur à serveur avec le jeton de rafraîchissement. Back-office : RP-initiated logout avec `client_id` et `post_logout_redirect_uri`, précédé de la même fermeture par le jeton de rafraîchissement ; si elle échoue, Keycloak demande confirmation à l'utilisateur.
- Appels du serveur du portail à l'API pour un utilisateur : relayer en `X-Forwarded-For` la seule adresse ajoutée par le proxy de confiance (dernière valeur reçue), pour que l'audit porte l'adresse du navigateur et non celle du portail.

## B4. Composants et formulaires

- Formulaires : **React Hook Form** + **Zod** ; schémas Zod dérivés des types générés quand c'est possible ; les erreurs `422` de l'API sont replacées sur les champs (`errors` du problème).
- Métadonnées spécifiques par type : formulaire **généré** à partir du schéma JSON du type (`GET /document-types`) avec un rendu contrôlé par une table de widgets (pas de bibliothèque de formulaires JSON lourde sans décision).
- Tableaux : tri, filtres et pagination côté serveur ; états vides et erreurs explicites.
- Upload : fichiers volumineux en flux, barre de progression, calcul SHA-256 dans un Web Worker avant envoi, reprise manuelle en cas d'échec.
- Statuts documentaires : composant unique `DocumentStatusBadge` (libellés et couleurs définis une fois).

## B5. Portail public

- Pages en rendu serveur : accueil, recherche, fiche (`/d/[pnmtId]`), navigation par établissement et discipline, à propos, mentions légales.
- **Référencement** (VALS-007) : balises `<title>`, `description`, Open Graph, **Highwire Press / Google Scholar** (`citation_title`, `citation_author`, `citation_publication_date`, `citation_pdf_url` si public), données structurées schema.org `ScholarlyArticle`/`Thesis`, `sitemap.xml` paginé, `robots.txt`.
- Visionneuse : PDF.js dans un composant client, chargé à la demande, URL obtenue via `viewDocumentContent`.
- Performance : objectif LCP < 2,5 s en 3G rapide ; images WebP, polices auto-hébergées, aucun traceur tiers.

## B6. Accessibilité et internationalisation

- Cible **RGAA / WCAG 2.1 AA** : navigation clavier, contrastes, libellés, focus visibles, annonces ARIA des erreurs de formulaire ; tests `axe` automatisés.
- Interface en **français** (QUA-006) ; textes dans des fichiers de messages (`next-intl` portail, `i18next` back-office) dès la V1 pour permettre l'anglais plus tard (VALS-009).
- Responsive (QUA-001) : mise en page mobile d'abord pour le portail ; back-office utilisable sur tablette.

## B7. Tests

| Niveau | Outil | Couvre |
|---|---|---|
| Unitaire / composant | Vitest + Testing Library | Composants, hooks, mapping d'erreurs, formulaires |
| Bout en bout | Playwright | Parcours de recette (dépôt, validation, recherche, consultation selon droits), avec Keycloak réel en environnement d'intégration |
| Accessibilité | `@axe-core/playwright` | Pages principales |
| Contrat | `pnpm gen:api` + `tsc` en CI | Le front compile contre le contrat courant |

---

# Partie C — Transverse

## C1. Langue

Documents et messages utilisateurs en français (avec accents) ; code, identifiants, commits techniques et noms de fichiers de code en anglais sans accent ; contrats (`openapi.yaml`) : identifiants en anglais, descriptions en français sans accent (compatibilité outillage).

## C2. Git

- Dépôt **GitHub** ; branche principale `main` protégée (règles de protection : pull request obligatoire, statuts `ci` requis, relecture approuvée, historique linéaire) ; branches `iteration-NN/<sujet>` ou `feature/<sujet>` ; pull requests avec CI GitHub Actions verte et relecture.
- Commits : `Iteration NN : <sujet> (taches x a y)` pour les lots d'itération ; sinon `<type>: <sujet>` (`fix`, `docs`, `chore`).
- Aucun commit sans relecture explicite (voir `CLAUDE.md`).
- Tags : `vX.Y.Z` (production), `vX.Y.Z-rc.N` (recette).
- `.gitattributes` : fins de ligne LF (sauf `.sln`, `.ps1`), binaires déclarés.

## C3. Contrats et précédence

1. **Les documents de la racine et les contrats de `docs/` font foi.** Le code s'y conforme.
2. En cas de divergence découverte en développement : **on corrige d'abord le contrat** (pull request dédiée ou même pull request, contrat en premier commit), avec validation, puis le code.
3. Aucune route sans `operationId` au contrat ; aucun événement sans entrée au catalogue ; aucune politique sans entrée dans `PNMT-CI-Securite.md`.
4. Le client web est généré depuis le contrat ; la CI échoue si le code généré diffère.
5. Toute évolution incompatible d'un contrat public (`/api/public`, `/api/partners`, événements) passe par une nouvelle version.

## C4. Dépendances

- Licences autorisées sans décision : MIT, Apache 2.0, BSD, ISC, MPL 2.0, PostgreSQL. Également admises pour des **dépendances transitives d'outillage** (build, lint, tests) : BlueOak-1.0.0, Python-2.0, CC0-1.0 et CC-BY-4.0 (données, ex. `caniuse-lite` ; mention d'attribution conservée dans le paquet) — décision du 2026-12-24, itération 00. LGPL : au cas par cas (liaison dynamique). GPL/AGPL : uniquement pour des outils exécutés en processus séparé (Tesseract Apache, Ghostscript AGPL : **à valider** — exécuté comme outil externe non modifié) ; licences commerciales ou « source-available » : décision documentée.
- Inventaire automatique des licences en CI : `nuget-license` (outil local .NET) et `pnpm licenses list` + `.github/licenses/check-npm-licenses.mjs`, avec les listes blanches de `.github/licenses/`. « BSD » couvre toute la famille BSD, dont `0BSD`.
- Mises à jour : Dependabot (hebdomadaire, NuGet, npm, Docker, GitHub Actions), correctifs de sécurité sous 7 jours pour une criticité haute ; actions tierces épinglées par SHA de commit.

## C5. Checklist de pull request

Reprise dans le modèle `.github/pull_request_template.md`.

- [ ] Le changement est relié à une tâche de plan d'itération (ou à un point de revue `REV-xxx`).
- [ ] Contrats mis à jour **avant** le code si nécessaire (OpenAPI, catalogue d'événements, sécurité).
- [ ] Chaque nouvel endpoint : `operationId` du contrat, politique `POL-xxx`, contrôle de portée dans le handler, tests autorisé/refusé.
- [ ] Chaque nouvel événement : entrée au catalogue, publication via Outbox, consommateur idempotent, test de contrat.
- [ ] Migrations : nommées, réversibles ou procédure documentée, testées sur base vide et sur base peuplée.
- [ ] Aucune donnée personnelle dans les logs ni les événements ; aucun secret commité.
- [ ] Tests ajoutés pour chaque critère d'acceptation traité ; CI verte ; aucun test désactivé sans décision écrite.
- [ ] Codes d'erreur nouveaux ajoutés au catalogue (A7).
- [ ] Accessibilité vérifiée pour toute nouvelle page (axe sans violation).
- [ ] Note de réalisation de l'itération mise à jour (livré, écarts, décisions).
