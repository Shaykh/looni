# Iteration 00 - Socle technique

**Goal:** Disposer d'un dépôt `realisation/` compilable, testé et outillé (solution .NET modulaire, monorepo web, infrastructure locale, harnais de tests, CI) sur lequel chaque itération suivante ajoute du métier sans retoucher les fondations.
**Architecture:** Met en place la structure du monolithe modulaire et des workers (`PNMT-CI-Architecture-Technique.md` §2, §4, §5, §6), les building blocks transverses (Outbox, erreurs, autorisation, observabilité, stockage objet) et les deux frontaux (`PNMT-CI-Guide-Conception-Technique.md` partie B), sans aucune fonctionnalité métier.
**Tech Stack:** .NET 10, ASP.NET Core Minimal APIs, EF Core + Npgsql, Wolverine (+ RabbitMQ, PostgreSQL), OpenTelemetry, Serilog, xUnit v3, Shouldly, ArchUnitNET, Testcontainers ; Node 24 LTS, pnpm, Next.js, React + Vite, Mantine, openapi-typescript, openapi-fetch, Vitest ; Docker Compose ; GitHub Actions.
**Reference executable:** `realisation/` ; contrats : `docs/api-reference/openapi.yaml` (v0.2), `docs/events/catalogue-evenements.md` (v0.2), `docs/keycloak/realm-pnmt-dev.json`, `PNMT-CI-Architecture-Technique.md`, `PNMT-CI-Guide-Conception-Technique.md`, `PNMT-CI-Securite.md`.

## Analyse de l'iteration precedente

Aucune itération de réalisation n'a précédé. Les phases 0 à 4 ont produit les documents de référence (commit `f1df48a`). Points de départ :
- 12 modules identifiés (Organization, Access, Catalog, Workflow, Rights, Ingestion, Digitization, Discovery, Reporting, Preservation, Notification, Audit) ;
- 90 opérations au contrat OpenAPI, 35 politiques, 29 événements et 9 commandes au catalogue ;
- aucune ligne de code, aucune CI ; dépôt hébergé sur **GitHub**, CI **GitHub Actions** (décision du 2026-12-24, remplace GitLab).

## Objectif

Livrer un socle exécutable localement et en CI qui garantit, par des tests automatisés, les règles structurantes : dépendances entre modules, conformité au contrat OpenAPI (couverture progressive par itération), politiques déclarées, événements catalogués, codes d'erreur catalogués, Outbox atomique.

## Perimetre

**Inclus**
- Arborescence `realisation/` complète (src, tests, infra, deploy, docs).
- Solution .NET : hôtes `Pnmt.Api` et `Pnmt.Workers` (profils), `Pnmt.SharedKernel`, `Pnmt.Infrastructure.Common`, 12 modules + 12 projets `Contracts` **vides de métier**.
- Building blocks : `Result`/`Error`, traduction problem+json, catalogue des codes d'erreur, registre des 35 politiques (refus par défaut), `ICurrentUser` (lecture des claims), `IIntegrationEventPublisher` + enveloppe du catalogue, Wolverine (bus, RabbitMQ, Outbox PostgreSQL), `IObjectStorage` (API S3 standard via `AWSSDK.S3`, ADR-002), OpenTelemetry + Serilog, health checks, `TimeProvider`.
- Monorepo web : `apps/portal` (Next.js), `apps/backoffice` (Vite), `packages/api-client` (généré), `packages/ui` (thème Mantine), `packages/config`.
- Infra locale Docker Compose : PostgreSQL, RabbitMQ, stockage S3 de développement (ADR-002, + buckets), OpenSearch (+ Dashboards), Redis, Keycloak (import du realm), ClamAV, MailHog, SFTP.
- Harnais de tests : unitaires, architecture, intégration (Testcontainers), contrat (OpenAPI, politiques, événements, codes d'erreur).
- Dockerfiles API, workers, portail, back-office ; CI GitHub Actions (lint, build, test, intégration, sécurité, images, CodeQL), Dependabot, modèle de pull request.
- Sous-agents `implementeur` et `relecteur` ; `realisation/README.md` ; documentation d'onboarding.

**Exclus**
- Toute table métier, tout endpoint métier, toute page fonctionnelle (itérations 01+).
- Authentification réelle dans les frontaux (itération 01) ; outils OCR/PDF dans l'image worker (itération 02).
- Déploiement sur un environnement (D-1, itération 01) ; Kubernetes/Helm (itération 09).

### Choix de cadrage

| # | Décision | Justification |
|---|---|---|
| D1 | **Tables d'Outbox/Inbox Wolverine dans un schéma commun `wolverine`** de la même base PostgreSQL, au lieu d'un jeu de tables par schéma de module (écart au DAT §6) | Wolverine gère un stockage durable par base ; l'atomicité reste garantie car la transaction EF Core du module et l'écriture de l'enveloppe partagent la même connexion. Prouvé par un test d'intégration (Task 6). Le DAT §6 est mis à jour dans la Task 6 |
| D2 | **CI GitHub Actions** : workflows `ci.yml`, `images.yml`, `codeql.yml` dans `.github/workflows/`, un job d'agrégation `ci` comme seul statut requis sur `main`, actions tierces épinglées par SHA, permissions minimales, images publiées sur GHCR | Conforme au DAT §16 (mis à jour) ; le job d'agrégation évite de reconfigurer la protection de branche à chaque ajout de job |
| D3 | **Couverture du contrat progressive** : fichier `realisation/contract-coverage.json` qui associe chaque `operationId` à son itération prévue ; le test exige que tout endpoint implémenté soit au contrat (méthode, chemin, `x-policy`) et que toute opération d'une itération ≤ itération courante soit implémentée | Permet une CI verte dès l'itération 00 tout en rendant visible et bloquante toute dette de contrat |
| D4 | **Versions épinglées** : majeures fixées dans ce plan ; versions exactes (tags d'images, paquets) épinglées au moment de l'implémentation et consignées dans la note de réalisation | Reproductibilité ; l'implémenteur ne choisit pas de technologie, seulement la version stable courante de la majeure indiquée |
| D5 | **Image worker minimale** en 00 (runtime .NET seul) ; OCRmyPDF, Tesseract, Ghostscript, qpdf, poppler, veraPDF ajoutés en 02 | Pas d'outil installé sans usage ni test |
| D6 | **Bibliothèques sous licence libre** conformes au Guide C4 ; Wolverine (MIT), Shouldly (BSD) ; MediatR, MassTransit ≥ 9 et FluentAssertions ≥ 8 interdits. Vérification des licences en Task 4 | Règle de réalisation n° 8 |
| D7 | **Stockage objet : ADR-002** (décision du 2026-12-24) — Ceph RGW en production ; en local et en tests d'intégration, implémentation S3 légère avec Object Lock retenue après un court essai ; code limité à l'API S3 standard (`AWSSDK.S3`) | MinIO n'est plus distribué (images introuvables, dépôts archivés, constat de la Task 3) |
| D8 | **Validations Docker différées** (décision du 2026-12-24) — l'environnement Docker du poste (WSL) est occupé par une autre charge : les tâches et étapes qui exigent Docker (Task 3 Steps 1 et 4, essai ADR-002, tests d'intégration Testcontainers des Tasks 5 et 6, construction des images et `actionlint` en Task 9) sont réalisées sans leur validation Docker, qui est rejouée dès que WSL est libéré ; chaque point d'arrêt liste les validations restant à jouer | Avancer sur le code et les contrats sans bloquer l'itération ; aucune validation n'est réputée passée sans avoir été exécutée |

## Livrables

| Livrable | Chemin cible | Resultat attendu |
|---|---|---|
| Note de réalisation | `realisation/docs/implementation-notes/iteration-00.md` | Décisions, versions, avancement par tâche, état constaté |
| Règles de réalisation | `realisation/README.md` | Objectif, structure, références, 8 règles, statut |
| Sous-agents | `.claude/agents/implementeur.md`, `.claude/agents/relecteur.md` | Délégation possible dès le groupe 2 |
| Infra locale | `realisation/infra/local-dev/` | `docker compose up -d` → tous les services sains |
| Solution .NET | `realisation/src/backend/` | `dotnet build` et `dotnet test` verts |
| Building blocks | `realisation/src/backend/src/BuildingBlocks/` | Outbox, erreurs, politiques, événements, stockage, observabilité |
| Tests transverses | `realisation/src/backend/tests/` | Architecture, intégration, contrat |
| Monorepo web | `realisation/src/web/` | `pnpm build` et `pnpm test` verts, client API généré à jour |
| Images | `realisation/deploy/docker/` | 4 Dockerfiles construits en CI |
| CI | `.github/workflows/`, `.github/dependabot.yml`, `.github/pull_request_template.md` | Statut `ci` vert sur la pull request de l'itération |
| Onboarding | `realisation/docs/development/local-onboarding.md` | Un nouveau développeur lance le socle en moins d'une heure |
| Conception « tel que réalisé » | `realisation/docs/conception-technique-solution.md` | Première version : structure et limites |

## Taches principales

### Task 1: Initialiser la trace de realisation de l'iteration 00

**Files:**
- Create: `realisation/docs/implementation-notes/iteration-00.md`
- Create: `realisation/README.md`
- Create: `realisation/docs/implementation-notes/corrections-transverses.md`

- [x] **Step 1: Créer la branche et la note de réalisation**

Créer la branche `iteration-00/socle-technique`. Créer `iteration-00.md` selon le canevas de la note de réalisation (sections : Décisions initiales — reprendre D1 à D6 ; Validations attendues — reprendre « Tests et validations » ; une section « Avancement Task N » par tâche ; Etat constate ; Limites restantes ; Decision de sortie). Consigner la référence de base : sortie de `git rev-parse HEAD`.

- [x] **Step 2: Créer `realisation/README.md`**

Contenu :
1. Objectif de `realisation/` (arborescence exécutable canonique).
2. Structure cible (arborescence du DAT §4.2 + `src/web`, `infra/local-dev`, `deploy/docker`, `docs/{implementation-notes,recette,revues,development,deployment,operations,observability}`).
3. Références obligatoires (liste des documents racine et contrats).
4. **Règles de réalisation** :
   1. aucune route exposée sans `operationId` au contrat OpenAPI (mise à jour préalable du contrat) ;
   2. aucun événement publié sans entrée au catalogue ;
   3. toute migration reproductible, versionnée, testable en local ;
   4. aucun secret commité (variables d'environnement, `.env` non suivi, coffre de secrets) ;
   5. rôles et claims alignés avec Keycloak et `PNMT-CI-Securite.md` ;
   6. tests de contrat pour chaque endpoint et événement critique ;
   7. suivre les conventions existantes avant d'introduire une nouvelle abstraction ;
   8. dépendances sans licence payante ou contraignante, sauf décision documentée.
5. Section « Iteration 00 - Socle technique » : contrats auxquels l'implémentation reste alignée (`openapi.yaml` v0.2, catalogue v0.2, realm dev, DAT §2/§4/§6/§16, Guide A1-A14, B1-B7).
6. Statut : tableau itération / état (00 : en cours).

- [x] **Step 3: Créer `corrections-transverses.md`**

Titre et rappel du format **constat → correction → limite** ; aucune entrée.

- [x] **Step 4: Vérifier**

Run:
```
git status --short
```
Expected: les trois fichiers apparaissent, sur la branche `iteration-00/socle-technique`.

### Task 2: Creer les sous-agents de realisation

**Files:**
- Create: `.claude/agents/implementeur.md`
- Create: `.claude/agents/relecteur.md`

- [x] **Step 1: Créer `implementeur.md`**

```markdown
---
name: implementeur
description: Implemente des taches d'un plan d'iteration PNMT-CI (planning/iteration-NN-*.md) ou les points d'un document de revue (realisation/docs/revues/*.md), de facon litterale, avec tests et trace de realisation. A utiliser pour toute execution de taches planifiees.
model: sonnet
---
Tu implementes exactement ce que decrit le document qu'on te confie (taches d'un plan ou points REV d'une revue), dans le depot courant.

Regles :
- Lis d'abord CLAUDE.md, puis realisation/README.md, puis le document confie et les contrats qu'il cite (docs/api-reference/openapi.yaml, docs/events/catalogue-evenements.md, PNMT-CI-Securite.md, PNMT-CI-Guide-Conception-Technique.md). Ils font foi.
- Execute les etapes dans l'ordre, coche `- [x]` dans le plan a chaque etape terminee.
- N'invente rien qui ne soit pas dans le document : pas de nouvelle route, d'evenement, de politique, de dependance ou de choix d'architecture. Si une etape est ambigue, impossible ou contredit un contrat, ARRETE-TOI et explique le blocage dans ton compte rendu.
- Pour une version de dependance non precisee, prends la derniere version stable de la majeure indiquee et consigne-la dans la note de realisation.
- Execute les commandes de validation demandees et corrige jusqu'a ce qu'elles passent, sans desactiver ni affaiblir un test.
- Consigne dans realisation/docs/implementation-notes/iteration-NN.md, section de la tache, ce qui est livre et tout ecart.
- Conserve l'encodage UTF-8 et les fins de ligne LF des fichiers modifies.
- Ne committe jamais, ne pousse jamais.

Compte rendu final : taches ou points traites ; fichiers crees/modifies ; commandes executees et resultat (extraits de sortie) ; ecarts au document ; blocages eventuels.
```

- [x] **Step 2: Créer `relecteur.md`**

```markdown
---
name: relecteur
description: Revoit en contexte vierge l'implementation d'un groupe de taches d'iteration PNMT-CI par rapport au plan, aux contrats et au guide de conception, et redige un document de revue REV-xxx. Ne modifie pas le code.
model: opus
tools: Read, Grep, Glob, Bash, Write
---
Tu es relecteur. Tu n'as pas participe a la conception ni a l'implementation : juge sur pieces.

Methode :
1. Lis CLAUDE.md, realisation/README.md, le plan (taches indiquees), les contrats cites (openapi.yaml, catalogue d'evenements, PNMT-CI-Securite.md, specifications fonctionnelles concernees) et PNMT-CI-Guide-Conception-Technique.md.
2. Examine le diff depuis la reference de base (`git diff <base>` et `git status --short` pour les fichiers non suivis).
3. Verifie : chaque etape du plan est realisee ; routes, evenements, politiques et payloads conformes aux contrats ; regles du guide de conception ; tests presents pour chaque critere d'acceptation et cas de droits ; commandes de validation passantes (execute-les) ; note de realisation a jour ; aucun secret ni donnee personnelle.
4. Redige le document de revue au chemin indique, au format suivant : titre "Iteration NN - Groupe G (taches x a y) - Revue R", Base, Relecteur, Verdict (Conforme | Corrections requises) ; Synthese ; Points REV-NN-xxx (Gravite Bloquant|Majeur|Mineur, Emplacement fichier:ligne, Reference, Constat, Correction attendue, Verification, Decision "A corriger") ; Points verifies sans remarque.

Gravites : Bloquant = contrat ou securite viole, test en echec, perte de donnees ; Majeur = ecart au plan ou au guide, test manquant pour un critere ; Mineur = lisibilite, nommage, duplication sans risque.

Tu n'ecris QUE le document de revue. Ne modifie aucun autre fichier, ne committe pas. Pour une contre-revue, verifie chaque point de la revue precedente et ne liste que les points restants ou nouveaux.
```

- [x] **Step 3: Vérifier**

Run:
```
ls .claude/agents
```
Expected: `implementeur.md  relecteur.md`.

### Task 3: Mettre en place l'infrastructure locale

**Files:**
- Create: `realisation/infra/local-dev/docker-compose.yml`
- Create: `realisation/infra/local-dev/.env.example`
- Create: `realisation/infra/local-dev/s3/init-buckets.sh`
- Create: `realisation/infra/local-dev/postgres/init.sql`
- Create: `realisation/infra/local-dev/README.md`
- Modify: `.gitignore` (ajouter `realisation/infra/local-dev/.env`)

- [ ] **Step 1: Écrire `docker-compose.yml`**

Projet Compose `pnmt`. Services, avec **healthcheck** pour chacun, volumes nommés, ports liés à `127.0.0.1` uniquement, valeurs sensibles lues depuis `.env` :

| Service | Image (majeure) | Ports hôte | Particularités |
|---|---|---|---|
| `postgres` | `postgres:17` | 5432 | Bases `pnmt` et `keycloak` créées par `postgres/init.sql` ; extensions `pg_trgm`, `citext`, `pgcrypto` dans `pnmt` |
| `rabbitmq` | `rabbitmq:4-management` | 5672, 15672 | Vhost `pnmt` |
| `s3` | Implémentation S3 de développement retenue par l'essai de l'ADR-002 (DAT §9.1), tag épinglé | 9000 (API S3) | Service `s3-init` (`amazon/aws-cli`, ou client de l'implémentation si l'AWS CLI ne suffit pas) exécutant `init-buckets.sh` : buckets `quarantine`, `deliveries`, `masters-staging`, `masters` et `masters-tiff` (avec Object Lock : `--object-lock-enabled-for-bucket`, rétention par défaut **COMPLIANCE de 1 jour en local** pour que les objets de test restent supprimables ; les 100 ans du DAT §9 ne s'appliquent qu'aux environnements Ceph RGW), `access`, `text`, `thumbs`, `supporting`, `exports` |
| `opensearch` | `opensearchproject/opensearch:2` (dernière 2.x) | 9200 | Nœud unique, `plugins.security.disabled=true` **en local uniquement**, heap 1 Go |
| `opensearch-dashboards` | `opensearchproject/opensearch-dashboards:2` | 5601 | Sécurité désactivée en local |
| `redis` | `valkey/valkey:8` | 6379 | — |
| `keycloak` | `quay.io/keycloak/keycloak:26` | 8081 | `start-dev --import-realm`, base `keycloak` sur `postgres`, montage en lecture seule de `../../../docs/keycloak/realm-pnmt-dev.json` dans `/opt/keycloak/data/import/` |
| `clamav` | `clamav/clamav:1` | 3310 | — |
| `mailhog` | `mailhog/mailhog` | 1025, 8025 | — |
| `sftp` | `atmoz/sftp` | 2222 | Utilisateur de dev `provider-dev` (mot de passe depuis `.env`), répertoire `/home/provider-dev/deliveries` |

- [ ] **Step 2: Écrire `.env.example`**

Toutes les variables utilisées par Compose avec des valeurs factices explicites (`change-me-local`) : `POSTGRES_PASSWORD`, `KEYCLOAK_DB_PASSWORD`, `KEYCLOAK_ADMIN`, `KEYCLOAK_ADMIN_PASSWORD`, `RABBITMQ_DEFAULT_USER`, `RABBITMQ_DEFAULT_PASS`, `S3_ACCESS_KEY`, `S3_SECRET_KEY`, `SFTP_DEV_PASSWORD`. Ajouter `realisation/infra/local-dev/.env` à `.gitignore`.

- [ ] **Step 3: Écrire le README de l'infra locale**

Démarrage (`cp .env.example .env`, `docker compose up -d`), URL de chaque console, arrêt, remise à zéro (`docker compose down -v`), dépannage (mémoire Docker ≥ 8 Go pour OpenSearch, `vm.max_map_count` sous WSL2).

- [ ] **Step 4: Vérifier**

Run:
```
cd realisation/infra/local-dev && cp -n .env.example .env && docker compose up -d && docker compose ps --format "table {{.Service}}\t{{.Status}}"
```
Expected: tous les services `healthy` (ou `exited (0)` pour `s3-init`) en moins de 3 minutes ; `curl -s http://127.0.0.1:8081/realms/pnmt/.well-known/openid-configuration` renvoie un JSON contenant `"issuer"` ; `docker compose run --rm --entrypoint aws s3-init --endpoint-url http://s3:9000 s3api list-buckets` liste les 10 buckets et `docker compose run --rm --entrypoint aws s3-init --endpoint-url http://s3:9000 s3api get-object-lock-configuration --bucket masters` (et `masters-tiff`) renvoie `ObjectLockEnabled: Enabled` avec une règle par défaut `Mode: COMPLIANCE`, `Days: 1`.

> **Point d'arrêt — groupe 1 (tâches 1 à 3)**

### Task 4: Creer la solution .NET et les projets

**Files:**
- Create: `realisation/src/backend/Pnmt.sln`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`
- Create: `realisation/src/backend/src/Pnmt.Api/`, `src/Pnmt.Workers/`
- Create: `realisation/src/backend/src/BuildingBlocks/Pnmt.SharedKernel/`, `src/BuildingBlocks/Pnmt.Infrastructure.Common/`
- Create: `realisation/src/backend/src/Modules/<Module>/Pnmt.<Module>/` et `Pnmt.<Module>.Contracts/` pour les 12 modules
- Create: `realisation/src/backend/tests/Pnmt.ArchitectureTests/`, `tests/Pnmt.SharedKernel.UnitTests/`, `tests/Pnmt.IntegrationTests/`, `tests/Pnmt.ContractTests/`

- [x] **Step 1: Fichiers de solution**

`global.json` : SDK .NET 10 (`rollForward: latestFeature`). `Directory.Build.props` :

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <InvariantGlobalization>false</InvariantGlobalization>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Meziantou.Analyzer" PrivateAssets="all" />
  </ItemGroup>
</Project>
```

`Directory.Packages.props` : versions centralisées de tous les paquets du DAT §19 utilisés en 00 (ASP.NET Core OpenAPI, JwtBearer, EF Core, Npgsql EF Core, EFCore.NamingConventions, WolverineFx, WolverineFx.EntityFrameworkCore, WolverineFx.Postgresql, WolverineFx.RabbitMQ, FluentValidation, AWSSDK.S3, OpenTelemetry.Extensions.Hosting, OpenTelemetry.Instrumentation.AspNetCore/Http/EntityFrameworkCore, OpenTelemetry.Exporter.OpenTelemetryProtocol, Serilog.AspNetCore, Serilog.Sinks.OpenTelemetry, AspNetCore.HealthChecks.NpgSql/Rabbitmq, Microsoft.OpenApi.Readers, YamlDotNet, xunit.v3, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk, Shouldly, NSubstitute, TngTech.ArchUnitNET.xUnitV3 (ou équivalent xUnit v3), Testcontainers.PostgreSql, Testcontainers.RabbitMq, Testcontainers (conteneur générique pour le S3 de développement, ADR-002), Microsoft.AspNetCore.Mvc.Testing, Meziantou.Analyzer).

- [x] **Step 2: Projets**

| Projet | Type | Références |
|---|---|---|
| `Pnmt.SharedKernel` | classlib | aucune |
| `Pnmt.Infrastructure.Common` | classlib | SharedKernel ; paquets EF Core, Wolverine, AWSSDK.S3, OpenTelemetry, Serilog |
| `Pnmt.<Module>.Contracts` (×12) | classlib | SharedKernel |
| `Pnmt.<Module>` (×12) | classlib (`Microsoft.AspNetCore.App` en FrameworkReference) | SharedKernel, Infrastructure.Common, son propre `Contracts` |
| `Pnmt.Api` | web | Infrastructure.Common, les 12 modules |
| `Pnmt.Workers` | worker | Infrastructure.Common, les 12 modules |
| `Pnmt.SharedKernel.UnitTests` | xUnit v3 | SharedKernel |
| `Pnmt.ArchitectureTests` | xUnit v3 | Api, Workers (donc tous les modules) |
| `Pnmt.IntegrationTests` | xUnit v3 | Api, Infrastructure.Common |
| `Pnmt.ContractTests` | xUnit v3 | Api, tous les `Contracts` |

Modules (noms exacts) : `Organization`, `Access`, `Catalog`, `Workflow`, `Rights`, `Ingestion`, `Digitization`, `Discovery`, `Reporting`, `Preservation`, `Notification`, `Audit`.

Chaque projet de module contient les dossiers vides `Domain/`, `Application/`, `Infrastructure/`, `Endpoints/` (avec un fichier `.gitkeep`) et une classe `<Module>Module` :

```csharp
namespace Pnmt.Organization;

public static class OrganizationModule
{
    public const string Name = "organization";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddOrganizationModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
        => app;
}
```

- [x] **Step 3: Vérifier les licences**

Lister les licences des paquets NuGet (outil `dotnet-project-licenses` ou `nuget-license`, installé comme outil local `.config/dotnet-tools.json`) ; consigner la liste dans la note de réalisation ; aucune licence commerciale ou « source-available ».

- [x] **Step 4: Vérifier**

Run:
```
dotnet build realisation/src/backend/Pnmt.sln -c Release
```
Expected: `Build succeeded`, 0 avertissement, 0 erreur ; 32 projets (2 hôtes, 2 building blocks, 24 projets de modules, 4 projets de tests).

### Task 5: Implementer le SharedKernel et les building blocks de base

**Files:**
- Create: `Pnmt.SharedKernel/` : `Entity.cs`, `AggregateRoot.cs`, `ValueObject.cs`, `Result.cs`, `Error.cs`, `ErrorCategory.cs`, `ErrorCodes.cs`, `IDomainEvent.cs`
- Create: `Pnmt.Infrastructure.Common/Http/` : `ProblemDetailsMapping.cs`, `ResultHttpExtensions.cs`, `ETag.cs`, `GlobalExceptionHandler.cs`
- Create: `Pnmt.Infrastructure.Common/Security/` : `Policies.cs`, `Role.cs`, `ICurrentUser.cs`, `ClaimsCurrentUser.cs`, `AuthorizationSetup.cs`
- Create: `Pnmt.Infrastructure.Common/Observability/ObservabilitySetup.cs`
- Create: `Pnmt.Infrastructure.Common/Storage/` : `IObjectStorage.cs`, `S3ObjectStorage.cs`, `StorageOptions.cs`, `Buckets.cs`
- Create: `Pnmt.Api/Program.cs`, `appsettings.json`, `appsettings.Development.json`
- Test: `tests/Pnmt.SharedKernel.UnitTests/ResultTests.cs`, `tests/Pnmt.IntegrationTests/Api/HealthAndErrorsTests.cs`

- [x] **Step 1: SharedKernel**

- `Error(string Code, string Message, ErrorCategory Category, IReadOnlyDictionary<string, string[]>? Details = null)` ; `ErrorCategory` : `Validation`, `NotFound`, `Forbidden`, `Unauthorized`, `Conflict`, `Gone`, `PreconditionFailed`, `PreconditionRequired`, `PayloadTooLarge`, `UnsupportedMediaType`.
- `Result` / `Result<T>` : `IsSuccess`, `IsFailure`, `Error`, `Value`, conversions implicites depuis `Error` et `T`.
- `ErrorCodes` : une constante par code du catalogue du Guide A7 (les 28 codes du tableau A7 plus `server.error` ajouté en Step 6, soit 29 ; valeurs exactes, ex. `public const string DocumentIncomplete = "document.incomplete";`).
- `Entity<TId>`, `AggregateRoot<TId>` (collecte d'événements de domaine `IDomainEvent`), `ValueObject` (record de base).

- [x] **Step 2: HTTP**

- `ResultHttpExtensions.ToHttpResult(...)` : succès → résultat fourni ; échec → `problem+json` avec `type` = `https://pnmt.ci/errors/{code}`, `title`, `status` (correspondance A7 : Validation 422, NotFound 404, Forbidden 403, Unauthorized 401, Conflict 409, Gone 410, PreconditionFailed 412, PreconditionRequired 428, PayloadTooLarge 413, UnsupportedMediaType 415), `code`, `traceId` (Activity courante), `errors` pour Validation.
- `GlobalExceptionHandler` (`IExceptionHandler`) : exception non gérée → `500` problem+json, `code = "server.error"` (à ajouter au catalogue A7 en Step 6), sans détail technique ; log de l'exception avec `traceId`.
- `ETag` : format `W/"<uint>"`, `ParseRequired` (absent → erreur `concurrency.precondition-required`).

- [x] **Step 3: Sécurité**

- `Role` : constantes des 8 rôles techniques (`PNMT-CI-Securite.md` §2).
- `Policies` : une constante par politique du contrat (`Pol001 = "POL-001"` … `Pol071 = "POL-071"`, 35 constantes) et `IReadOnlyList<string> All`.
- `AuthorizationSetup.AddPnmtAuthorization(services, configuration)` : JWT Bearer (autorité et audience `pnmt-api` depuis la configuration `Pnmt:Auth`), `FallbackPolicy` = utilisateur authentifié ; **chaque politique enregistrée avec une exigence `NotImplementedPolicyRequirement` qui refuse toujours** (les itérations remplaceront la définition par politique) ; mappage des rôles depuis `resource_access.pnmt-api.roles`.
- `ICurrentUser` : `IsAuthenticated`, `Subject`, `Email`, `Roles`, `HasMfa` (claim `acr` = `mfa`) ; implémentation `ClaimsCurrentUser` sur `IHttpContextAccessor`.

- [x] **Step 4: Observabilité et stockage**

- `ObservabilitySetup.AddPnmtObservability(builder, serviceName)` : Serilog (JSON console + OTLP si `OTEL_EXPORTER_OTLP_ENDPOINT` défini), OpenTelemetry traces (ASP.NET Core, HttpClient, EF Core, source `Wolverine`) et métriques (runtime, ASP.NET Core), ressource `service.name`.
- `IObjectStorage` : `PutAsync(bucket, key, Stream, string? expectedSha256, CancellationToken)` (calcule le SHA-256 en flux, échoue si différent, renvoie l'empreinte), `OpenReadAsync`, `ExistsAsync`, `GetPresignedGetUrlAsync(bucket, key, TimeSpan ttl)`, `DeleteAsync` ; `Buckets` : constantes des 10 buckets ; options validées au démarrage (`ValidateOnStart`).

- [x] **Step 5: Hôte API**

`Program.cs` : observabilité, problem details, `GlobalExceptionHandler`, authentification/autorisation, `TimeProvider.System`, enregistrement des 12 modules (`AddXModule`), health checks `/health/live` (processus) et `/health/ready` (PostgreSQL, RabbitMQ, S3), document OpenAPI généré (`MapOpenApi` sur `/openapi/v1.json` en Development et Test), mappage des 12 modules (`MapXEndpoints`). `appsettings.Development.json` pointant sur l'infra locale (sans secret : mots de passe par variables d'environnement ou `dotnet user-secrets`). Exposer `public partial class Program;` pour les tests.

- [x] **Step 6: Ajouter le code `server.error` au catalogue**

Modify `PNMT-CI-Guide-Conception-Technique.md` §A7 : ajouter la ligne `| server.error | 500 | Erreur interne (sans détail) |`.

- [x] **Step 7: Tests**

- `ResultTests` : succès/échec, conversions implicites.
- `HealthAndErrorsTests` (intégration via `WebApplicationFactory` + Testcontainers PostgreSQL, RabbitMQ, S3 de développement) : `/health/live` → 200 ; `/health/ready` → 200 avec les conteneurs ; une route de test enregistrée **uniquement dans la factory de test** et levant une exception renvoie `500` `application/problem+json` avec `code = server.error` et un `traceId`.

- [ ] **Step 8: Vérifier**

Run:
```
dotnet test realisation/src/backend/Pnmt.sln --filter "FullyQualifiedName~ResultTests|FullyQualifiedName~HealthAndErrorsTests"
```
Expected: tous les tests passent (Docker requis).

### Task 6: Mettre en place la messagerie, l'Outbox et l'enveloppe d'evenements

**Files:**
- Create: `Pnmt.SharedKernel/Messaging/` : `IntegrationEventAttribute.cs`, `DataClassification.cs` (référencés par les projets `Contracts`, REV-00-101)
- Create: `Pnmt.Infrastructure.Common/Messaging/` : `IntegrationEventEnvelope.cs`, `IIntegrationEventPublisher.cs`, `WolverineIntegrationEventPublisher.cs`, `MessagingSetup.cs`, `MessagingOptions.cs`
- Create: `Pnmt.Workers/Program.cs`, `Pnmt.Workers/WorkerProfiles.cs`, `appsettings.json`
- Modify: `Pnmt.Api/Program.cs`
- Modify: `PNMT-CI-Architecture-Technique.md` §6 (décision D1)
- Test: `tests/Pnmt.IntegrationTests/Messaging/OutboxAtomicityTests.cs`, `tests/Pnmt.IntegrationTests/Messaging/EnvelopeTests.cs`

- [x] **Step 1: Enveloppe et publication**

- `[IntegrationEvent(string name, DataClassification classification)]` où `name` est le nom complet du catalogue (`<domaine>.<evenement>.vN`) ; `DataClassification` : `Public`, `Internal`, `Personal`, `Restricted`.
- `IntegrationEventEnvelope<T>` : champs exacts de l'enveloppe commune (catalogue §3) : `eventId`, `eventType`, `eventName`, `eventVersion`, `topic`, `producer`, `occurredAt`, `correlationId`, `causationId`, `actorUserId`, `scopeUnitId`, `dataClassification`, `payload`. Sérialisation System.Text.Json en camelCase.
- `IIntegrationEventPublisher.PublishAsync<T>(T payload, Guid? scopeUnitId = null, CancellationToken ct = default)` : construit l'enveloppe (`eventId` UUID v7, `eventVersion` déduit du suffixe `.vN`, `producer` = `<module>@<version assembly>`, `correlationId` = Activity courante, `actorUserId` depuis `ICurrentUser` si disponible, `occurredAt` depuis `TimeProvider`) et l'envoie via le **bus Wolverine dans la transaction courante** (Outbox). Refus si le type n'a pas l'attribut.

- [x] **Step 2: Configuration Wolverine**

`MessagingSetup.UsePnmtMessaging(this IHostBuilder host, IConfiguration configuration, params string[] activeProfiles)` :
- stockage durable PostgreSQL, **schéma `wolverine`** (D1), intégration EF Core (`UseEntityFrameworkCoreTransactions`), politiques `AutoApplyTransactions` et Outbox durable sur tous les envois ;
- transport RabbitMQ (vhost `pnmt`) ; déclaration des exchanges `pnmt.events` (topic, durable) et `pnmt.commands` (direct, durable) ;
- routage : tout message portant `[IntegrationEvent]` publié sur `pnmt.events` avec la clé de routage = `eventName` ;
- reprises : 5 tentatives (1 s, 10 s, 1 min, 5 min, 5 min) puis file de rejet ;
- aucun consommateur métier en 00.

`Pnmt.Workers` : hôte générique, profils lus depuis `WORKER_PROFILE` (liste séparée par des virgules parmi `ingestion`, `ocr`, `indexing`, `background`, `ai-extraction`) ; profil inconnu → arrêt avec erreur explicite ; observabilité ; health check HTTP minimal sur le port 8080 (`/health/live`).

- [x] **Step 3: Tests d'intégration de l'Outbox**

Dans le projet de tests uniquement : un `TestDbContext` (schéma `testmodule`, table `sample(id uuid, label text)`), un événement de test `[IntegrationEvent("test.sample-created.v1", DataClassification.Internal)] record SampleCreatedV1(Guid Id)`, et deux handlers Wolverine de test :
- `CreateSample` : insère une ligne + publie `SampleCreatedV1` → **le message arrive** dans une file RabbitMQ de test liée à `test.sample-created.v1` et la ligne existe ;
- `CreateSampleThenFail` : insère une ligne + publie, puis lève une exception → **aucune ligne** et **aucun message** reçu après 5 s.

`EnvelopeTests` : le message reçu contient tous les champs obligatoires de l'enveloppe avec `eventVersion = 1`, `topic = "pnmt.events"`, `dataClassification = "internal"`, un `correlationId` non vide.

- [x] **Step 4: Mettre à jour le DAT**

Modify `PNMT-CI-Architecture-Technique.md` §6, puce « Une table d'enveloppes Outbox/Inbox par module… » → « Tables d'enveloppes Outbox/Inbox Wolverine dans un schéma commun `wolverine` de la base PNMT ; l'atomicité avec les écritures des modules est garantie par le partage de la connexion et de la transaction EF Core (décision D1 de l'itération 00, prouvée par `OutboxAtomicityTests`). »

- [ ] **Step 5: Vérifier**

Run:
```
dotnet test realisation/src/backend/Pnmt.sln --filter "FullyQualifiedName~Messaging"
```
Expected: `OutboxAtomicityTests` (2 cas) et `EnvelopeTests` passent.

> **Point d'arrêt — groupe 2 (tâches 4 à 6)**

### Task 7: Ecrire les tests d'architecture et de contrat

**Files:**
- Create: `realisation/contract-coverage.json`
- Create: `tests/Pnmt.ArchitectureTests/ArchitectureFixture.cs`, `ModuleDependencyTests.cs`, `LayerDependencyTests.cs`, `NamingTests.cs`
- Create: `tests/Pnmt.ContractTests/OpenApiContract.cs`, `OpenApiCoverageTests.cs`, `PolicyRegistryTests.cs`, `EventCatalogueTests.cs`, `ErrorCodeCatalogueTests.cs`

- [x] **Step 1: `contract-coverage.json`** (réalisé par l'orchestrateur, voir la note)

```json
{
  "currentIteration": 0,
  "operations": {
    "createInstitution": 1,
    "searchDocuments": 4
  },
  "exceptions": []
}
```

Une entrée **par `operationId` du contrat (90)**, valeur = itération prévue selon `planning/README.md` §4 et les US qui citent l'opération (voir la section « Contrats » de chaque US des spécifications) : 01 pour les opérations de référentiel, utilisateurs, affiliations, profil, disciplines, audit (lecture en 06), etc. `exceptions` : liste d'objets `{ "operationId", "reason" }` pour des écarts motivés (vide en 00). En cas de doute sur l'itération d'une opération, **arrêter et signaler** (ne pas deviner).

- [x] **Step 2: Tests d'architecture** (ArchUnitNET, assemblies chargées depuis `Pnmt.Api` et `Pnmt.Workers`)

- `Domain` d'un module ne dépend ni d'`Infrastructure`, ni d'ASP.NET Core, ni d'EF Core, ni de Wolverine.
- `Application` ne dépend pas d'`Infrastructure` ni d'`Endpoints`.
- Un module ne dépend d'aucun autre module **sauf** de son projet `Contracts` (vérifié pour les 12 × 11 couples).
- Un projet `Contracts` ne dépend que de `SharedKernel` et de la BCL.
- `SharedKernel` ne dépend d'aucun projet PNMT.
- Nommage : les classes de `Endpoints` se terminent par `Endpoints` ; les événements d'intégration (attribut) se terminent par `V<N>` et sont dans un projet `Contracts`.
Les règles doivent **réellement échouer** si on les viole : ajouter un test de non-régression des règles elles-mêmes en vérifiant, par réflexion, que les 12 modules et 12 contrats sont bien trouvés (sinon une règle sur un ensemble vide passerait toujours).

- [x] **Step 3: Couverture du contrat OpenAPI**

`OpenApiContract` lit `docs/api-reference/openapi.yaml` (chemin résolu en remontant jusqu'au dossier contenant `docs/`) avec `Microsoft.OpenApi` 2.x et `Microsoft.OpenApi.YamlReader` (`Microsoft.OpenApi.Readers` n'est plus compatible, voir la note). `OpenApiCoverageTests` démarre l'API via `WebApplicationFactory` (environnement `Test`, sans dépendance externe : health checks prêts désactivés, Wolverine en mode solo sans transport) et lit les endpoints depuis `EndpointDataSource` :
1. Chaque endpoint sous `/api/` a un nom (`WithName`) égal à un `operationId` du contrat, avec même méthode et même gabarit de route (paramètres normalisés `{x}`).
2. Chaque endpoint sous `/api/` porte une politique égale au `x-policy` de l'opération (métadonnée `IAuthorizeData.Policy`) ou, pour les opérations anonymes, `AllowAnonymous` **et** une métadonnée de politique publique égale au `x-policy`.
3. Toute opération dont l'itération prévue ≤ `currentIteration` est implémentée, sauf si elle figure dans `exceptions`.
4. Toute opération du contrat figure dans `contract-coverage.json` et inversement.
Message d'échec listant précisément les écarts.

- [x] **Step 4: Politiques, événements, codes d'erreur**

- `PolicyRegistryTests` : l'ensemble `Policies.All` est égal à l'ensemble des `x-policy` du contrat ; chaque politique est enregistrée dans `AuthorizationOptions`.
- `EventCatalogueTests` : chaque type marqué `[IntegrationEvent]` dans les assemblies `Contracts` a un nom présent dans `docs/events/catalogue-evenements.md` (extraction des noms entre accents graves de la forme `<domaine>.<evenement>.vN`) ; en 00 il n'y en a aucun : le test vérifie aussi que l'extraction du catalogue trouve ≥ 29 événements (garde contre un parseur cassé).
- `ErrorCodeCatalogueTests` : les constantes de `ErrorCodes` sont exactement les codes du tableau A7 du Guide (extraction des lignes `| \`code\` |`).

- [x] **Step 5: Vérifier**

Run:
```
dotnet test realisation/src/backend/Pnmt.sln --filter "FullyQualifiedName~ArchitectureTests|FullyQualifiedName~ContractTests"
```
Expected: tous les tests passent ; en ajoutant temporairement une référence de `Pnmt.Catalog` vers `Pnmt.Workflow`, `ModuleDependencyTests` échoue (vérification manuelle, référence retirée ensuite, consignée dans la note).

### Task 8: Creer le monorepo web

**Files:**
- Create: `realisation/src/web/package.json`, `pnpm-workspace.yaml`, `.npmrc`, `.nvmrc`, `tsconfig.base.json`, `eslint.config.js`, `.prettierrc`
- Create: `realisation/src/web/packages/config/`, `packages/api-client/`, `packages/ui/`
- Create: `realisation/src/web/apps/portal/`, `apps/backoffice/`

- [x] **Step 1: Racine du monorepo**

Node 24 (`.nvmrc`), pnpm 10 (`packageManager`), scripts racine : `build`, `test`, `lint`, `format:check`, `gen:api`, `typecheck` (exécution récursive). TypeScript strict. ESLint (typescript-eslint, react, jsx-a11y), Prettier.

- [x] **Step 2: `packages/api-client`**

Script `gen:api` : `openapi-typescript ../../../../../docs/api-reference/openapi.yaml -o src/schema.d.ts` (chemin corrigé : 5 niveaux depuis `packages/api-client`). Fichier `src/client.ts` : `createPnmtClient({ baseUrl, getAccessToken })` basé sur `openapi-fetch`, avec un middleware qui ajoute `Authorization` si un jeton est fourni et un middleware qui transforme les réponses `application/problem+json` en `ApiError { status, code, title, errors?, traceId? }`. Test Vitest du middleware d'erreur (réponse 422 simulée → `ApiError` avec `code` et `errors`).

- [x] **Step 3: `packages/ui`**

Thème Mantine PNMT (couleur primaire, typographie système, rayon), composant `AppShellLayout` (en-tête, contenu, pied), fichier `errors.fr.ts` : libellé français pour chaque code du catalogue A7 (mêmes 29 codes après Task 5 Step 6). Test Vitest : chaque code d'erreur a un libellé non vide.

- [x] **Step 4: `apps/portal` (Next.js, App Router, TypeScript)**

Page d'accueil statique en français : titre « Plateforme nationale des mémoires et thèses de Côte d'Ivoire », champ de recherche désactivé (« bientôt disponible »), pied de page avec liens « À propos » et « Mentions légales » (pages vides). `lang="fr"`, métadonnées de base, `robots.txt` interdisant l'indexation **tant que** la variable `PNMT_INDEXING_ENABLED` n'est pas `true`. Route `/api/health` → `{"status":"ok"}`. Test Vitest + Testing Library de la page d'accueil (titre présent).

- [x] **Step 5: `apps/backoffice` (React + Vite, TypeScript)**

Écran unique « Back-office PNMT-CI » avec `AppShellLayout`, routeur (`react-router`) avec une route `/` et une route 404, TanStack Query configuré (`QueryClientProvider`), **aucune authentification** (itération 01). Test Vitest de la route 404.

- [x] **Step 6: Vérifier**

Run:
```
pnpm -C realisation/src/web install --frozen-lockfile=false && pnpm -C realisation/src/web gen:api && pnpm -C realisation/src/web lint && pnpm -C realisation/src/web typecheck && pnpm -C realisation/src/web test && pnpm -C realisation/src/web build
```
Expected: toutes les commandes réussissent ; `git status` après `gen:api` ne montre aucune différence sur `schema.d.ts` une fois commité (le fichier généré est versionné).

> **Point d'arrêt — groupe 3 (tâches 7 et 8)**

### Task 9: Construire les images et la CI GitHub Actions

**Files:**
- Create: `realisation/deploy/docker/api.Dockerfile`, `workers.Dockerfile`, `portal.Dockerfile`, `backoffice.Dockerfile`, `backoffice.nginx.conf`
- Create: `.dockerignore` (racine)
- Create: `.github/workflows/ci.yml`, `.github/workflows/images.yml`, `.github/workflows/codeql.yml`
- Create: `.github/dependabot.yml`, `.github/pull_request_template.md`

- [x] **Step 1: Dockerfiles** (multi-étapes, utilisateur non root, `HEALTHCHECK`)

- `api` : build SDK .NET 10 → runtime `mcr.microsoft.com/dotnet/aspnet:10.0` (variante *chiseled*), port 8080.
- `workers` : runtime `mcr.microsoft.com/dotnet/aspnet:10.0` (non chiseled, pour accueillir les outils en 02), `WORKER_PROFILE` obligatoire.
- `portal` : build Node 24 → sortie `standalone` de Next.js (ajouter `output: 'standalone'` à `apps/portal/next.config.ts`), `NEXT_TELEMETRY_DISABLED=1`, runtime `node:24-slim`, port 3000.
- `backoffice` : build Node 24 → fichiers statiques servis par `nginxinc/nginx-unprivileged`, repli SPA sur `index.html`, en-têtes de sécurité (CSP, `X-Content-Type-Options`, `Referrer-Policy`).

- [x] **Step 2: Workflow `ci.yml`**

Déclencheurs : `pull_request` (toutes branches) et `push` sur `main`. `permissions: contents: read` au niveau du workflow (moindre privilège). `concurrency` par branche avec annulation des exécutions précédentes. Runners `ubuntu-latest`. **Toutes les actions tierces épinglées par SHA de commit** (commentaire avec la version). Caches NuGet (`actions/setup-dotnet` + `actions/cache`) et pnpm (`pnpm/action-setup` avec `package_json_file: realisation/src/web/package.json` pour lire la version épinglée, + `actions/setup-node` avec `node-version-file: realisation/src/web/.nvmrc` et `cache: pnpm`). `NEXT_TELEMETRY_DISABLED=1` au niveau du workflow.

| Job | Dépend de | Commande / contenu |
|---|---|---|
| `contracts-lint` | — | `npx @redocly/cli@<version épinglée> lint docs/api-reference/openapi.yaml` |
| `backend` | — | `dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes` ; `dotnet build -c Release` ; tests unitaires, architecture et contrat (`--filter "Category!=Integration"` : filtre par trait, pas par nom de projet, car `Pnmt.IntegrationTests/Unit/` contient des tests unitaires, REV-00-107) avec rapport TRX publié en artefact |
| `backend-integration` | `backend` | Tests d'intégration (`--filter "Category=Integration"`, Testcontainers ; Docker disponible nativement sur les runners hébergés) ; rapport TRX en artefact |
| `web` | — | `pnpm install --frozen-lockfile` ; `pnpm gen:api && git diff --exit-code realisation/src/web/packages/api-client/src/schema.d.ts` ; `pnpm lint && pnpm format:check && pnpm typecheck && pnpm test && pnpm build` |
| `security` | — | gitleaks (action officielle épinglée, historique complet `fetch-depth: 0`) ; `dotnet list package --vulnerable --include-transitive` (échec si `High`/`Critical`) ; `pnpm audit --audit-level high` ; inventaire des licences NuGet et npm, échec sur licence non autorisée (Guide C4) |
| `ci` | tous les précédents | Job d'agrégation (`if: always()`, échoue si un job requis a échoué) : **seul statut à exiger** dans la protection de `main` |

- [x] **Step 3: Workflow `images.yml`**

Déclencheurs : `push` sur `main` et tags `v*` ; `workflow_dispatch`. Construit les 4 images avec `docker/build-push-action` (cache GitHub Actions) ; sur `main` et tags uniquement : push vers **GHCR** `ghcr.io/<propriétaire du dépôt>/pnmt-{api,workers,portal,backoffice}` avec les tags `sha-<court>` et, pour un tag Git, la version. Permissions minimales du job : `contents: read`, `packages: write`. Sur pull request (via `ci.yml`), les images ne sont pas construites en 00 (coût) — elles le sont dans `images.yml` après fusion.

- [x] **Step 4: Workflow `codeql.yml`**

Analyse CodeQL `csharp` (build manuel `dotnet build`) et `javascript-typescript` sur `pull_request` et `push` sur `main`, plus une exécution hebdomadaire ; permissions `security-events: write`, `contents: read`. **Si le dépôt est privé sans GitHub Advanced Security**, le workflow est conservé mais désactivé (`if: false` commenté avec la raison) et la limite est consignée dans la note de réalisation (décision attendue, voir Dépendances).

- [x] **Step 5: Dependabot et modèle de pull request**

`.github/dependabot.yml` : écosystèmes `nuget` (`/realisation/src/backend`), `npm` (`/realisation/src/web`), `docker` (`/realisation/deploy/docker`), `github-actions` (`/`) ; fréquence hebdomadaire ; regroupement des mises à jour mineures et correctives par écosystème. `.github/pull_request_template.md` : reprise exacte de la checklist du Guide C5 + champs « Itération / tâches » et « Note de réalisation mise à jour ».

- [ ] **Step 6: Vérifier**

Run:
```
docker build -f realisation/deploy/docker/api.Dockerfile -t pnmt-api:local . && docker build -f realisation/deploy/docker/portal.Dockerfile -t pnmt-portal:local . && docker build -f realisation/deploy/docker/backoffice.Dockerfile -t pnmt-backoffice:local . && docker build -f realisation/deploy/docker/workers.Dockerfile -t pnmt-workers:local .
```
Expected: 4 images construites ; `docker run --rm -e WORKER_PROFILE=unknown pnmt-workers:local` s'arrête avec un message d'erreur explicite et un code de sortie non nul.

Run (syntaxe des workflows, outil `actionlint` exécuté via son image Docker officielle) :
```
docker run --rm -v "$(pwd):/repo" -w /repo rhysd/actionlint:latest -color
```
Expected: aucune erreur.

Puis, **si le dépôt GitHub est disponible** : pousser la branche `iteration-00/socle-technique`, ouvrir une pull request et constater le statut `ci` vert (lien consigné dans la note). Sinon : consigner la limite (pipeline non encore prouvé).

### Task 10: Documenter le socle et cloturer l'iteration

**Files:**
- Create: `realisation/docs/development/local-onboarding.md`
- Create: `realisation/docs/conception-technique-solution.md`
- Modify: `CLAUDE.md` (commandes réelles)
- Modify: `realisation/README.md` (statut)
- Modify: `planning/README.md` (statut)
- Modify: `realisation/docs/implementation-notes/iteration-00.md`

- [x] **Step 1: Onboarding**

Prérequis (Docker Desktop ou équivalent avec 8 Go, .NET SDK 10, Node 24, pnpm 10, Git), cloner, infra locale, `dotnet user-secrets` pour l'API, build et tests backend, web (`install`, `gen:api`, `dev`), URL locales (API 8080, portail 3000, back-office 5173, Keycloak 8081, S3 9000, RabbitMQ 15672, OpenSearch Dashboards 5601, MailHog 8025), ajout d'un module ou d'un endpoint (renvoi au Guide), dépannage (WSL2, ports occupés, Testcontainers et Docker).

- [x] **Step 2: Conception « tel que réalisé »**

Première version : vue de la solution (projets, hôtes, profils), building blocks disponibles, conventions effectives, CI, décisions D1 à D6, **limites connues** (aucun métier, politiques toutes refusées par défaut, frontaux sans authentification, pas d'environnement déployé, outils OCR absents de l'image worker, pipeline prouvé ou non selon Task 9).

- [x] **Step 3: Mettre à jour `CLAUDE.md` et les statuts**

Remplacer la section « Commandes (disponibles à partir de l'itération 00) » par les commandes réellement vérifiées. `realisation/README.md` et `planning/README.md` : itération 00 « Terminée » (ou « Terminée avec réserves » si le pipeline n'a pas pu être exécuté), date.

- [x] **Step 4: Compléter la note de réalisation**

Sections « Etat constate », « Limites restantes », « Decision de sortie » (conditions remplies ; ce sur quoi l'itération 01 peut s'appuyer).

- [ ] **Step 5: Vérifier**

Run:
```
dotnet test realisation/src/backend/Pnmt.sln && pnpm -C realisation/src/web test && npx @redocly/cli lint docs/api-reference/openapi.yaml
```
Expected: tout passe ; aucun fichier `.env` ni secret suivi (`git ls-files | grep -E "\.env$"` vide).

> **Point d'arrêt — groupe 4 (tâches 9 et 10) et fin d'itération**

### Task 11: Essai ADR-002 en CI (choix du S3 de developpement)

Tâche ajoutée le 2026-12-24 (décision de l'utilisateur) : les runners GitHub disposent de Docker (constat du premier passage de la CI), l'essai prévu par l'ADR-002 (DAT §9.1) y est mené sans attendre WSL (D8). L'essai **mesure** ; le **choix** du candidat revient à l'utilisateur sur la base du rapport.

**Files:**
- Create: `.github/workflows/s3-trial.yml`
- Create: `realisation/tools/s3-trial/S3Trial.csproj`, `Program.cs` (application console hors solution, comme la sonde `realisation/deploy/docker/healthcheck/`)
- Create: `realisation/tools/s3-trial/candidates.md` (fiche par candidat : image, licence, dépôt, commande de démarrage, sources)

- [x] **Step 1: Candidats**

Quatre implémentations S3 légères sous licence libre permissive, à démarrer en conteneur unique : **SeaweedFS** (Apache-2.0), **RustFS** (Apache-2.0), **Versity S3 Gateway** (Apache-2.0, back-end POSIX), **Zenko CloudServer** (Apache-2.0). Garage est exclu (pas d'Object Lock, ADR-002). Pour chaque candidat : dernière version stable publiée, tag épinglé, licence vérifiée sur le dépôt source (lecture seule), commande et variables de démarrage documentées par l'éditeur (identifiants factices de test), activation de l'Object Lock si elle demande une option.

- [x] **Step 2: Programme d'essai `S3Trial`**

Console .NET 10, paquet `AWSSDK.S3` **même version que `realisation/src/backend/Directory.Packages.props`**, client configuré comme `StorageSetup` (`ServiceURL`, `ForcePathStyle = true`). Arguments : endpoint, clés, nom du candidat, chemin du rapport JSON. Contrôles, chacun `PASS` / `FAIL` / `ERROR` avec le message d'erreur S3 :
1. création d'un bucket standard ;
2. téléversement par `TransferUtility` (comme `S3ObjectStorage.PutAsync`), lecture `GetObject` avec comparaison SHA-256, `GetObjectMetadata` (existe / n'existe pas → 404), URL présignée GET (`GetPreSignedURL`) récupérée en HTTP, `DeleteObject` ;
3. création d'un bucket avec `ObjectLockEnabledForBucket = true` ;
4. `PutObjectLockConfiguration` : règle par défaut `COMPLIANCE`, 1 jour ; relecture `GetObjectLockConfiguration` identique ;
5. preuve WORM : téléverser un objet dans le bucket verrouillé, vérifier sa rétention (`GetObjectRetention` : `COMPLIANCE`), puis tenter `DeleteObject` **de la version** (`VersionId`) → doit être refusé ; tenter de raccourcir la rétention (`PutObjectRetention`) → doit être refusé ; tenter `BypassGovernanceRetention` → doit rester refusé en compliance.
Code de sortie 0 même si des contrôles échouent (le rapport fait foi) ; code non nul seulement si le candidat est injoignable.

- [x] **Step 3: Workflow `s3-trial.yml`**

Déclencheurs `workflow_dispatch` et `pull_request` limité aux chemins de l'essai (`workflow_dispatch` n'est proposé qu'une fois le fichier sur la branche par défaut ; amendement de l'orchestrateur) — workflow distinct, sans effet sur le statut `ci` ; `permissions: contents: read` ; matrice des 4 candidats, `fail-fast: false` ; actions épinglées par les mêmes SHA que `ci.yml`, `persist-credentials: false`. Par candidat : démarrage du conteneur (`docker run -d`, port lié à 127.0.0.1, identifiants factices non secrets), attente de disponibilité bornée (60 s), exécution de `S3Trial`, mesure mémoire (`docker stats --no-stream`) et temps de démarrage, journaux du conteneur en cas d'échec, rapport JSON en artefact et tableau Markdown dans `$GITHUB_STEP_SUMMARY`. Un job final agrège les 4 rapports en un tableau comparatif (candidat, version, licence, contrôles 1 à 5, mémoire, démarrage).

- [x] **Step 4: Vérifier localement (sans Docker)**

`dotnet build realisation/tools/s3-trial -c Release` sans avertissement ; validation YAML du workflow ; exécution de `S3Trial` contre un endpoint injoignable → message clair et code non nul. L'exécution réelle du workflow est lancée par l'utilisateur sur GitHub (onglet Actions) ; son rapport est versé dans la note et l'ADR-002.

### Task 12: Adopter RustFS, résultat de l'essai ADR-002

**Résultat de l'essai (workflow `s3-trial`, 2026-12-24)** :

| Candidat | 1 | 2 | 3 | 4 | 5 WORM | Mémoire | Démarrage |
|---|---|---|---|---|---|---|---|
| SeaweedFS 4.59 | PASS | PASS | PASS | PASS | PASS | 358,8 Mio | 10 739 ms |
| RustFS 1.1.0 | PASS | PASS | PASS | PASS | PASS | 84,7 Mio | 5 398 ms |
| Versity S3 Gateway v1.12.0 | injoignable | injoignable | injoignable | injoignable | injoignable | n/d | n/d |
| Zenko CloudServer 9.7.2 | PASS | FAIL | PASS | PASS | FAIL | 695,2 Mio | 10 120 ms |

**Décision de l'utilisateur (2026-12-24)** : **RustFS 1.1.0** (`rustfs/rustfs:1.1.0`, Apache-2.0) pour le développement, les tests et la recette transitoire D-1 ; **SeaweedFS 4.59** est le repli documenté. La production et la préproduction restent sur Ceph RGW (ADR-002 inchangé sur ce point). Versity et CloudServer ne sont pas diagnostiqués plus avant (deux candidats conformes).

**Files:**
- Modify: `realisation/src/backend/tests/Pnmt.IntegrationTests/Fixtures/PlatformContainersFixture.cs`
- Modify: `realisation/infra/local-dev/docker-compose.yml`, `realisation/infra/local-dev/.env.example`, `realisation/infra/local-dev/README.md`
- Create: `realisation/infra/local-dev/s3/init-buckets.sh` ; Delete: `realisation/infra/local-dev/minio/init-buckets.sh`
- Modify (si elles visent MinIO) : `realisation/src/backend/src/Pnmt.Api/appsettings.Development.json`, `realisation/src/backend/src/Pnmt.Workers/appsettings.Development.json`
- Modify: `PNMT-CI-Architecture-Technique.md` (§9.1 ADR-002, risque R12), `realisation/docs/conception-technique-solution.md`, `realisation/docs/development/local-onboarding.md`, `realisation/docs/implementation-notes/iteration-00.md`, `CLAUDE.md` (ligne `Category=Integration`)

- [x] **Step 1: Fixture d'intégration sur RustFS**

- Image : constante `rustfs/rustfs:1.1.0`, surchargeable par `PNMT_TEST_S3_IMAGE` (facultative désormais).
- Identifiants : générés à chaque exécution (valeurs aléatoires, jamais commitées), injectés dans le conteneur par `WithEnvironment("RUSTFS_ACCESS_KEY", …)` / `WithEnvironment("RUSTFS_SECRET_KEY", …)` et transmis à l'API (`Pnmt:Storage:AccessKey`/`SecretKey`). `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY` sont supprimées : plus aucune variable n'est requise, `ci.yml` reste inchangé.
- Attente : réponse HTTP sur le port 9000 (tout code de statut, une requête non signée recevant un refus une fois le serveur prêt), et non la simple ouverture du port TCP.
- Si `S3HealthCheck` exige des buckets, la fixture les crée avant de démarrer l'API ; sinon rien.
- Commentaire XML de la classe mis à jour (ADR-002 tranché).

- [x] **Step 2: Compose local**

- Services `minio` et `minio-init` remplacés par `s3` (image `${S3_IMAGE:-rustfs/rustfs:1.1.0}`, `RUSTFS_ACCESS_KEY`/`RUSTFS_SECRET_KEY` lus dans `.env` via `${S3_ACCESS_KEY:?}`/`${S3_SECRET_KEY:?}`, volume nommé `s3-data` monté sur `/data`, port 9000 lié à `127.0.0.1`) et `s3-init`.
- `s3-init` : image `amazon/aws-cli` épinglée sur un tag de version (Apache-2.0 ; épinglage par digest différé avec les autres images, D8), script `s3/init-buckets.sh` idempotent : attente d'un `aws s3api list-buckets` réussi (boucle bornée), création des buckets standard du DAT §9 (`quarantine deliveries masters-staging access text thumbs supporting exports`), création de `masters` et `masters-tiff` avec `--object-lock-enabled-for-bucket` puis rétention par défaut `COMPLIANCE` d'un jour (`put-object-lock-configuration`), contrôle par `get-object-lock-configuration` (échec si un bucket préexistant n'est pas verrouillé).
- `.env.example` : `MINIO_*` remplacées par `S3_ACCESS_KEY`/`S3_SECRET_KEY` (valeurs factices) ; endpoints de dev des `appsettings.Development.json` alignés sur `http://localhost:9000` si nécessaire.
- Le montage `/data` et le comportement de l'image sans commande explicite sont des hypothèses (l'essai a lancé l'image sans volume) : à valider avec l'infra locale (D8), à consigner.

- [x] **Step 3: Documentation**

ADR-002 (DAT §9.1) : résultat de l'essai (tableau ci-dessus), choix RustFS, repli SeaweedFS, risque R12 mis à jour (projet jeune : repli SeaweedFS ; le workflow `s3-trial` permet de rejouer l'essai à chaque montée de version). Note de réalisation (sections Task 11 résultat et Task 12), `conception-technique-solution.md` (limites : `ci` rouge levé sous réserve du passage CI), onboarding §5 (plus de variable requise), `infra/local-dev/README.md`, `CLAUDE.md` (variables `PNMT_TEST_S3_*` retirées de la ligne d'intégration, qui reste « non exécutée localement (D8) »).

- [x] **Step 4: Vérifier**

Run:
```
dotnet build  realisation/src/backend/Pnmt.sln -c Release
dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes
dotnet test   realisation/src/backend/Pnmt.sln --filter "Category!=Integration"
```
Expected: 0 avertissement, tests verts. `docker compose config` si Docker disponible, sinon lecture YAML ; `bash -n` / `sh -n` sur `init-buckets.sh`. Les tests d'intégration et le compose sont prouvés par la CI (`backend-integration`) et, pour le compose, à l'infra locale (D8).

## Dependances

| Dépendance | Nécessaire pour | Statut |
|---|---|---|
| Phases 0 à 4 validées, commit `f1df48a` | Toutes | Levée |
| Poste avec Docker (8 Go), .NET SDK 10, Node 24, pnpm 10 | Tâches 3 à 10 | À vérifier au démarrage |
| Dépôt GitHub créé (organisation, visibilité privée ou publique), GitHub Actions et GHCR autorisés, `main` protégée avec le statut `ci` requis | Task 9 (preuve du pipeline) | À fournir par l'utilisateur |
| GitHub Advanced Security si le dépôt est privé (CodeQL, *secret scanning*) | Task 9 Step 4 | **Levée le 2026-12-24** : dépôt public, CodeQL activé |
| Accord du client sur l'usage de l'IA dans la réalisation (D-7) | Démarrage | À confirmer |

## Criteres d'acceptation

1. `docker compose up -d` dans `realisation/infra/local-dev` démarre les 10 services, tous sains ; le realm `pnmt` est importé ; les 10 buckets existent (dont `masters` et `masters-tiff` verrouillables).
2. `dotnet build` : 32 projets, 0 avertissement ; `dotnet test` : tous les tests passent.
3. Les tests d'architecture échouent si un module référence le code interne d'un autre module (preuve consignée).
4. Le test d'Outbox prouve qu'un rollback n'émet aucun message et qu'un commit émet un message à l'enveloppe conforme au catalogue.
5. Les tests de contrat vérifient : 90 opérations présentes dans `contract-coverage.json`, 35 politiques enregistrées, catalogue d'événements lisible (≥ 29), 29 codes d'erreur alignés avec le Guide A7.
6. Le monorepo web construit le portail et le back-office ; le client API est généré depuis le contrat et vérifié en CI.
7. Les 4 images se construisent ; les workflows passent `actionlint` et, si le dépôt GitHub est disponible, le statut `ci` est vert sur la pull request.
8. Un développeur suit `local-onboarding.md` et lance le socle sans aide (relecture par l'utilisateur).
9. Aucune dépendance sous licence non autorisée ; aucun secret commité.

## Tests et validations

```
# infra locale
cd realisation/infra/local-dev && docker compose up -d && docker compose ps
# backend
dotnet build realisation/src/backend/Pnmt.sln -c Release
dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes
dotnet test realisation/src/backend/Pnmt.sln
# web
pnpm -C realisation/src/web install
pnpm -C realisation/src/web gen:api
pnpm -C realisation/src/web lint
pnpm -C realisation/src/web typecheck
pnpm -C realisation/src/web test
pnpm -C realisation/src/web build
# contrat
npx @redocly/cli lint docs/api-reference/openapi.yaml
# images
docker build -f realisation/deploy/docker/api.Dockerfile -t pnmt-api:local .
# secrets
git ls-files | grep -E "\.env$"   # attendu : vide
```

Validation documentaire : DAT §6 mis à jour (D1) ; Guide A7 complété (`server.error`) ; `CLAUDE.md`, `realisation/README.md`, `planning/README.md`, note de réalisation et `conception-technique-solution.md` à jour.

## Risques

| Risque | Impact | Mitigation |
|---|---|---|
| API de Wolverine différente de l'hypothèse (EF Core, schéma, routage) | Retard Task 6 | Test d'atomicité comme critère ; repli documenté dans le DAT §6 (RabbitMQ.Client + Outbox maison) si Wolverine ne permet pas l'atomicité |
| Dépôt GitHub non encore disponible | Pipeline non prouvé | `actionlint` en local ; itération close « avec réserves », preuve reportée à la première pull request |
| Dépôt privé sans GitHub Advanced Security | Pas d'analyse CodeQL | gitleaks et audits de dépendances conservés ; décision à prendre avant l'itération 09 (test d'intrusion) |
| Ressources du poste insuffisantes (OpenSearch, Testcontainers) | Tests lents ou en échec | Heap OpenSearch réduite, Testcontainers limités aux conteneurs nécessaires par test |
| Licence d'un paquet devenue commerciale | Remplacement | Inventaire en Task 4 et job `security:licenses` |
| Écart entre la route générée par ASP.NET Core et le gabarit OpenAPI (paramètres typés `{id:guid}`) | Faux échecs du test de couverture | Normalisation des gabarits (suppression des contraintes) dans `OpenApiCoverageTests` |

## Decision de sortie

**Conditions de clôture** : critères d'acceptation 1 à 9 remplis ou écarts consignés et acceptés par l'utilisateur ; deux revues au plus par groupe avec tous les points bloquants et majeurs corrigés ou reportés explicitement ; note de réalisation complète.

**Conditions de démarrage de l'itération 01** : socle livré et commité ; environnement de recette provisoire (D-1) décidé ; plan de l'itération 01 rédigé à partir de l'analyse de celle-ci.

## Execution proposee

| Groupe | Tâches | Contenu | Point d'arrêt |
|---|---|---|---|
| 1 | 1 à 3 | Trace, sous-agents, infra locale | Revue + proposition de commit `Iteration 00 : socle technique (taches 1 a 3)` |
| 2 | 4 à 6 | Solution .NET, building blocks, messagerie | Revue + commit `(taches 4 a 6)` |
| 3 | 7 et 8 | Tests d'architecture et de contrat, monorepo web | Revue + commit `(taches 7 a 8)` |
| 4 | 9 et 10 | Images, CI, documentation, clôture | Revue + commit `(taches 9 a 10)` + bilan d'itération |

Les tâches 1 et 2 sont réalisées par l'orchestrateur (elles créent les sous-agents) ; à partir de la Task 3, l'implémentation est déléguée au sous-agent `implementeur` et chaque groupe est relu par le sous-agent `relecteur`.
