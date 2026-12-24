# Iteration 00 - Groupe 2 (taches 4 a 6) - Revue 1

- **Base** : `f61312c` (commit du groupe 1) ; travail non commité de la branche `iteration-00/socle-technique` (`git diff f61312c` + fichiers non suivis sous `realisation/src/backend/`, hors `bin/` et `obj/`).
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge). Revue produite avec l'aide de l'IA ; les constats sont à vérifier par l'orchestrateur avant arbitrage.
- **Verdict** : **Corrections requises**

## Synthese

Le groupe 2 est solide et fidèle au plan. La solution compte 32 projets et leurs références suivent le tableau de la Task 4 Step 2 ; aucun module ne référence un autre module. Les 35 `Policies` correspondent exactement aux `x-policy` du contrat et les 8 `Role` aux rôles du client `pnmt-api` du realm. Les 29 `ErrorCodes` reprennent le tableau A7 complété de `server.error`. L'enveloppe d'événement porte exactement les champs du catalogue §3. Le schéma Outbox est `wolverine`, et les exchanges et les reprises sont conformes au plan.

Commandes rejouées par le relecteur :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | Réussi, 0 avertissement, 0 erreur |
| `dotnet test realisation/src/backend/Pnmt.sln --filter "Category!=Integration"` | 5 réussis, 0 échec (`ResultTests`) |
| `dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes` | Code de sortie 0 |
| `dotnet sln … list` | 32 projets |

Tests d'intégration non exécutés (D8). Ce que prouveraient les tests écrits, une fois exécutés :

- `OutboxAtomicityTests` : **probants**. Le handler en échec appelle `SaveChangesAsync` avant de lever l'exception. La disparition de la ligne prouve donc un vrai rollback, et non une simple absence d'écriture. L'absence de message est vérifiée sur une file liée à la clé de routage, et le cas « commit » contrôle à la fois le message et la ligne. Si le publisher n'était pas inscrit dans la transaction, le cas « rollback » échouerait. Le test n'est pas affaibli.
- `EnvelopeTests` : **probants** sur le corps brut reçu de RabbitMQ (camelCase, `eventVersion = 1`, `topic`, `dataClassification = "internal"`, `correlationId`, champs optionnels omis). Le caractère UUID v7 n'est pas vérifié (REV-00-106).
- `HealthAndErrorsTests` : probants pour `/health/live` et pour le cas 500 `server.error` avec `traceId` (route ajoutée par un `IStartupFilter` de la factory seulement, absence de fuite du message vérifiée). Le cas `/health/ready` **ne peut pas passer en l'état** : aucun identifiant S3 n'est transmis au conteneur et des clés aléatoires sont envoyées à l'API (REV-00-102). Cette limite est déjà signalée dans la note, mais l'échec qu'elle produirait ne serait pas explicite.

Un point Majeur est à arbitrer avant l'itération 01 : l'attribut `[IntegrationEvent]` est placé là où les projets `Contracts` ne peuvent pas l'utiliser (REV-00-101).

Décompte : 0 Bloquant, 1 Majeur, 7 Mineurs.

## Points

### REV-00-101 - L'attribut d'événement est inaccessible aux projets `Contracts`

- **Gravite** : Majeur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Messaging/IntegrationEventAttribute.cs:5`, `…/Messaging/DataClassification.cs:7` ; `planning/iteration-00-socle-technique.md:252` et `:352`, `:423-426` ; `WolverineIntegrationEventPublisher.cs:58-66`
- **Reference** : plan Task 4 Step 2 (`Pnmt.<Module>.Contracts` → SharedKernel seulement), Task 7 Step 2 (« Un projet `Contracts` ne dépend que de `SharedKernel` et de la BCL » ; « les événements d'intégration (attribut) […] sont dans un projet `Contracts` »), DAT §4.2 (`Contracts` : « événements d'intégration »), Guide A9.
- **Constat** : `IntegrationEventAttribute` et `DataClassification` sont dans `Pnmt.Infrastructure.Common`, comme le demande la liste des fichiers de la Task 6. Or les événements d'intégration doivent être déclarés dans les projets `Contracts`, qui ne référencent que `SharedKernel`. Le calcul de `producer` suppose d'ailleurs un événement porté par `Pnmt.<Module>.Contracts`. Le premier événement métier (itération 01) imposera donc soit une référence `Contracts` → `Infrastructure.Common`, soit un événement déclaré hors `Contracts`. Les deux options violent la règle d'architecture que la Task 7 va tester. L'incohérence vient du plan, que l'implémentation a suivi à la lettre ; elle n'est pas consignée.
- **Correction attendue** : déplacer `IntegrationEventAttribute` et `DataClassification` dans `Pnmt.SharedKernel` (par exemple dans l'espace de noms `Pnmt.SharedKernel.Events`). Le publisher et l'enveloppe restent dans `Infrastructure.Common`. Corriger la liste des fichiers de la Task 6 dans le plan (contrat d'abord) et consigner l'écart dans la note. Si l'arbitrage est inverse (`Contracts` → `Infrastructure.Common`), modifier la Task 4 Step 2 et la Task 7 Step 2 et le consigner.
- **Verification** : `dotnet build -c Release` à 0 avertissement ; `grep -r "class IntegrationEventAttribute" realisation/src/backend/src` ne trouve que `Pnmt.SharedKernel` ; `Pnmt.*.Contracts.csproj` inchangés (référence à SharedKernel seule).
- **Decision** : A corriger — arbitrage : déplacer `IntegrationEventAttribute` et `DataClassification` dans `Pnmt.SharedKernel` (espace de noms `Pnmt.SharedKernel.Messaging`) ; liste des fichiers de la Task 6 amendée dans le plan

### REV-00-102 - Identifiants S3 de test aléatoires : `/health/ready` échouerait sans message explicite

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Fixtures/PlatformContainersFixture.cs:24-25` et `:39-42`
- **Reference** : plan Task 5 Step 7 (`/health/ready` → 200 avec les conteneurs) ; arbitrage imposé : échec explicite sans `PNMT_TEST_S3_IMAGE` ; tableau D8 de la note (ligne `PNMT_TEST_S3_IMAGE`).
- **Constat** : sans `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY`, la fixture envoie à l'API des GUID aléatoires que le conteneur ne connaît pas, puisqu'aucune variable ne lui est transmise. `S3HealthCheck` recevrait alors un 403, `/health/ready` répondrait 503, et le test échouerait sur un code HTTP sans indication de cause. Le tableau D8 présente ces clés comme facultatives (« si l'image l'exige »).
- **Correction attendue** : échouer explicitement, comme pour l'image, si les clés de test ne sont pas définies. Préparer leur transmission au conteneur, par exemple avec une variable `PNMT_TEST_S3_ENV` de paires `NOM=valeur` à injecter par `WithEnvironment`, ou laisser cette transmission en attente de l'essai ADR-002. Aligner la ligne correspondante du tableau D8 (« obligatoires »).
- **Verification** : relecture de la fixture ; sans les variables, l'exécution échoue avec un message qui les nomme.
- **Decision** : A corriger — arbitrage : `PNMT_TEST_S3_IMAGE`, `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY` tous obligatoires (échec explicite) et transmis à l'API ; leur injection dans le conteneur (noms de variables propres à l'image) sera câblée après l'essai ADR-002 (ligne D8)

### REV-00-103 - `traceId` nul possible hors `Activity`

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Http/ProblemDetailsMapping.cs:50`
- **Reference** : Guide A7 (« problem+json avec `code` stable et `traceId` ») ; plan Task 5 Step 2.
- **Constat** : `traceId = Activity.Current?.Id`. En l'absence d'`Activity` (traçage désactivé, appel hors pipeline instrumenté), la clé est présente avec la valeur `null`. Le `ProblemDetailsService` ne la remplace pas, car la clé existe déjà. Aujourd'hui l'instrumentation OpenTelemetry est toujours active : le risque est faible, mais la garantie repose sur la configuration.
- **Correction attendue** : se replier sur `HttpContext.TraceIdentifier`, ce qui suppose de passer le contexte HTTP à `Create`/`ToProblemDetails`. Autre option : ne pas renseigner la clé et laisser `ProblemDetailsService` appliquer son défaut (`Activity.Current?.Id ?? TraceIdentifier`).
- **Verification** : relecture ; `HealthAndErrorsTests` inchangé.
- **Decision** : A corriger

### REV-00-104 - CA1716 désactivée sur toute la solution

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/.editorconfig:22-23`
- **Reference** : consigne de revue (« règles d'analyseurs abaissées justifiées ») ; note, tableau « Règles d'analyseurs abaissées ».
- **Constat** : la justification ne vaut que pour `Error` (type et propriété `Result.Error`). La désactivation globale masquera pourtant tout futur identifiant réservé, dans tous les modules.
- **Correction attendue** : restreindre la règle à `[src/BuildingBlocks/Pnmt.SharedKernel/**.cs]` (ou aux fichiers concernés), puis mettre à jour la note.
- **Verification** : `dotnet build -c Release` à 0 avertissement.
- **Decision** : A corriger

### REV-00-105 - Hôte Workers : `WebApplication` au lieu de l'hôte générique, écart non consigné

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/src/Pnmt.Workers/Program.cs:21`
- **Reference** : plan Task 6 Step 2 (« `Pnmt.Workers` : hôte générique […] health check HTTP minimal sur le port 8080 ») ; CLAUDE.md (tout écart est consigné).
- **Constat** : l'hôte est construit par `WebApplication.CreateSlimBuilder`. Ce choix est raisonnable pour exposer `/health/live`, mais il s'écarte du libellé du plan et n'est pas mentionné dans la note (Task 6, « Précisions »).
- **Correction attendue** : consigner l'écart et sa justification dans la note (section Task 6).
- **Verification** : relecture de la note.
- **Decision** : Ecarte comme défaut, accepté comme écart : un hôte web minimal est nécessaire pour exposer `/health/live` sur 8080 (exigence du même step) ; écart consigné dans la note par l'implémenteur

### REV-00-106 - UUID v7 de `eventId` non vérifié

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Messaging/EnvelopeTests.cs:21`
- **Reference** : plan Task 6 Step 1 (`eventId` UUID v7).
- **Constat** : le test vérifie seulement que `eventId` n'est pas vide. Un retour à `Guid.NewGuid()` passerait inaperçu.
- **Correction attendue** : ajouter `GetGuid().Version.ShouldBe(7)`.
- **Verification** : compilation ; exécution avec les tests d'intégration (D8).
- **Decision** : A corriger

### REV-00-107 - Logique pure sans test unitaire alors que les tests d'intégration sont différés

- **Gravite** : Mineur
- **Emplacement** : `Http/ProblemDetailsMapping.cs:13-26`, `Http/ETag.cs:14-38`, `Messaging/WolverineIntegrationEventPublisher.cs:49-56`, `Messaging/IntegrationEventEnvelope.cs`, `src/Pnmt.Workers/WorkerProfiles.cs:10-26`
- **Reference** : plan Task 5 Step 2 (mappage HTTP), Task 6 Step 1 (camelCase, `eventVersion` déduit), Task 6 Step 2 (profil inconnu → erreur explicite) ; D8 (aucune validation réputée passée sans exécution).
- **Constat** : ces comportements ne dépendent d'aucun conteneur, mais ne sont prouvés que par des tests d'intégration non exécutés ou par une sonde jetable hors dépôt. Le plan ne demande pas de tests unitaires pour eux : il s'agit d'une recommandation pour disposer dès maintenant d'une preuve rejouable.
- **Correction attendue** : tests unitaires (projet `Pnmt.SharedKernel.UnitTests` ou nouveau projet, à consigner) couvrant :
  - les 10 catégories → statuts HTTP ;
  - `ETag.ParseRequired` (absent → 428, illisible → 412, valide) ;
  - la sérialisation STJ d'une enveloppe (camelCase, `"internal"`, optionnels omis) ;
  - `ParseVersion` sur un nom sans `.vN` ;
  - `WorkerProfiles.Parse` (vide, inconnu, liste valide).

  À défaut, consigner le choix de s'en tenir au plan.
- **Verification** : `dotnet test … --filter "Category!=Integration"`.
- **Decision** : A corriger — retenu : tests unitaires sans Docker pour mappage HTTP, `ETag`, sérialisation de l'enveloppe, `ParseVersion`, `WorkerProfiles`

### REV-00-108 - Divergence avec l'exemple du Guide A6 et placement d'une section de la note

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Http/ETag.cs:14` vs `PNMT-CI-Guide-Conception-Technique.md:199-202` ; `realisation/docs/implementation-notes/iteration-00.md:267`
- **Reference** : CLAUDE.md (précédence contrat > guide > code ; « Divergence → corriger d'abord le contrat ») ; canevas de la note (une section par tâche).
- **Constat** : (1) `ETag.ParseRequired` renvoie `Result<uint>`, alors que l'exemple du Guide l'utilise comme un `uint` et appelle `WithETag`, qui n'existe pas. La note dit « à aligner » sans désigner de responsable ni d'échéance. (2) La section « Arbitrages de l'orchestrateur sur le groupe 2 » est placée sous « Avancement Task 10 » (titre `###`), ce qui la rattache à tort à la Task 10.
- **Correction attendue** : (1) corriger l'exemple du Guide A6 (contrôle `IsFailure` → `ToHttpResult`) ou ouvrir une entrée datée dans la note avec l'itération de traitement ; (2) déplacer la section après « Avancement Task 6 », ou la placer au niveau `##`.
- **Verification** : relecture du Guide et de la note.
- **Decision** : A corriger — le Guide A6 est aligné sur le code (choix du plan validé : `Result<uint>`) ; section d'arbitrage déplacée

## Points verifies sans remarque

- **Task 4** :
  - `global.json` (10.0.100, `latestFeature`) ; `Directory.Build.props` identique au plan ;
  - `Directory.Packages.props` centralisé, avec épinglage transitif justifié (NU1903) ;
  - 32 projets ; références conformes au tableau Step 2 ; 12 modules aux noms exacts, avec `Domain/`, `Application/`, `Infrastructure/`, `Endpoints/` (`.gitkeep`) et la classe `<Module>Module` du gabarit ;
  - aucun module ne référence un autre module ;
  - outil local `nuget-license` ; inventaire des licences consigné (aucune licence commerciale, ni MediatR, ni MassTransit, ni FluentAssertions).
- **Écarts déjà arbitrés** (Wolverine 6.68.4, `WolverineFx.RuntimeCompilation`, `xunit.v3.mtp-off`, instrumentation EF Core absente, `Microsoft.OpenApi.YamlReader`) : arguments cohérents avec le code, non re-signalés.
- **SharedKernel** : `Error`, les 10 `ErrorCategory`, `Result`/`Result<T>` (conversions implicites), `Entity`, `AggregateRoot` (événements de domaine), `ValueObject` ; 29 `ErrorCodes` identiques au tableau A7 (valeurs exactes).
- **HTTP** :
  - mappage des catégories : 422, 404, 403, 401, 409, 410, 412, 428, 413, 415 ;
  - `type` = `https://pnmt.ci/errors/{code}`, avec `code`, `title` et `errors` pour Validation ;
  - `GlobalExceptionHandler` : 500 `server.error` sans détail, log avec `traceId` ;
  - `ETag` au format `W/"<uint>"` ; absent → `concurrency.precondition-required`.
- **Sécurité** :
  - JWT Bearer (autorité et audience depuis `Pnmt:Auth`, `MapInboundClaims = false`) ;
  - `FallbackPolicy` = utilisateur authentifié ;
  - 35 politiques avec `NotImplementedPolicyRequirement`, sans gestionnaire, donc toujours refusées ;
  - rôles recopiés depuis `resource_access.pnmt-api.roles` ;
  - `ICurrentUser` (`sub`, `email`, `roles`, `acr = mfa`) conforme à Sécurité §8 ;
  - `actorUserId` = `sub` : limite consignée pour l'itération 01.
- **Observabilité** : Serilog JSON, sink OTLP conditionnel, traces ASP.NET Core, HttpClient, `Npgsql`, `Wolverine`, métriques ASP.NET Core et `System.Runtime`, attribut `service.name`.
- **Stockage** :
  - SHA-256 calculé en flux (`IncrementalHash`) et vérifié avant toute écriture (justifié par le WORM) ; fichier temporaire supprimé à la fermeture (Guide A10) ;
  - les 10 buckets ; `ValidateOnStart` sur l'endpoint et les clés ; API S3 standard (`AWSSDK.S3`).
- **Hôte API** : observabilité, problem details, gestionnaire global, auth, `TimeProvider`, enregistrement et mappage des 12 modules, `/health/live` et `/health/ready` (PostgreSQL, RabbitMQ, S3), OpenAPI en Development et Test, `public partial class Program`.
- **Enveloppe** :
  - champs exacts du catalogue §3, en camelCase ; classification sérialisée en minuscules ; optionnels omis s'ils sont nuls ;
  - `eventId` en `Guid.CreateVersion7()` ; `eventVersion` déduit de `.vN`, avec refus si le suffixe est absent ;
  - `producer` = `<module>@<version>` ; `occurredAt` lu sur `TimeProvider` ;
  - refus des types sans attribut ;
  - publication par `IMessageBus` dans le contexte du handler, donc dans l'Outbox de la transaction.
- **Wolverine** :
  - `PersistMessagesWithPostgresql(…, "wolverine")`, `UseEntityFrameworkCoreTransactions`, `AutoApplyTransactions`, `UseDurableOutboxOnAllSendingEndpoints` ;
  - vhost `pnmt` ; exchanges `pnmt.events` (topic, durable) et `pnmt.commands` (direct, durable) ; routage sur `pnmt.events` avec la clé = `eventName` (catalogue §2) ;
  - reprises 1 s, 10 s, 1 min, 5 min, 5 min puis file de rejet ; aucun consommateur métier.
- **Workers** : profils lus depuis `WORKER_PROFILE` (5 valeurs) ; profil absent ou inconnu → exception au message explicite ; `/health/live` sur 8080.
- **Documents** : DAT §6 dit « à prouver » (D1/D8, arbitrage imposé) ; ligne `server.error` ajoutée au Guide A7 ; plan modifié seulement par les cases cochées ; Task 5 Step 8 et Task 6 Step 5 restent ouverts, ce qui est cohérent avec D8 ; tableau D8 complété pour les Tasks 5 et 6.
- **Secrets et données personnelles** :
  - aucun secret dans `appsettings*.json` ; mots de passe RabbitMQ et S3 par variables d'environnement ou user-secrets (`UserSecretsId`) ; mots de passe de test générés aléatoirement ;
  - aucune donnée personnelle journalisée par le code livré ;
  - payload de test sans donnée personnelle.
- **Analyseurs** : MA0004 (`Program.cs`, tests) et CA1707 (tests) sont justifiés ; restriction de CA1716 traitée en REV-00-104.
