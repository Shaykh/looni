# PNMT-CI — Conception technique de la solution « telle que réalisée »

> Version 0.1 · 2026-12-24 · Itération 00 (socle technique). Rédigé avec l'aide de l'IA, à relire.
> Ce document **décrit** ce qui existe dans le dépôt ; il ne fait pas foi. Précédence : contrats (`docs/`), DAT, Guide de conception, Sécurité. Détail et preuves : `realisation/docs/implementation-notes/iteration-00.md`. Démarrage d'un poste : `development/local-onboarding.md`.

## 1. Vue de la solution

Monolithe modulaire .NET 10 et workers, deux frontaux web, sans aucune fonctionnalité métier.

```
realisation/
├── contract-coverage.json        # operationId → itération prévue
├── infra/local-dev/              # Docker Compose
└── src/
    ├── backend/                  # Pnmt.sln : 32 projets
    │   ├── src/Pnmt.Api          # hôte HTTP
    │   ├── src/Pnmt.Workers      # hôte worker
    │   ├── src/BuildingBlocks/   # Pnmt.SharedKernel, Pnmt.Infrastructure.Common
    │   ├── src/Modules/          # 12 modules + 12 projets Contracts
    │   └── tests/                # 4 projets de tests
    └── web/                      # monorepo pnpm : apps/{portal,backoffice}, packages/{api-client,ui,config}
```

Modules : Access, Audit, Catalog, Digitization, Discovery, Ingestion, Notification, Organization, Preservation, Reporting, Rights, Workflow. Chacun a ses dossiers `Domain/`, `Application/`, `Infrastructure/`, `Endpoints/` et une classe `<Module>Module` dont `Add<Module>Module` et `Map<Module>Endpoints` sont **vides**.

Projets de tests : `Pnmt.SharedKernel.UnitTests`, `Pnmt.ArchitectureTests`, `Pnmt.ContractTests`, `Pnmt.IntegrationTests` (dont `Unit/`, tests sans Docker placés là faute de projet unitaire pour `Infrastructure.Common`).

### 1.1 Hôtes

| Hôte | Contenu | Santé |
|---|---|---|
| `Pnmt.Api` | Observabilité, Wolverine, `TimeProvider`, problem+json, authentification JWT et politiques, stockage S3, OpenAPI, 12 modules | `/health/live` ; `/health/ready` (PostgreSQL, RabbitMQ, S3), anonymes ; `/openapi/v1.json` en `Development` et `Test` seulement |
| `Pnmt.Workers` | Observabilité, Wolverine, utilisateur courant, stockage, 12 modules | `/health/live` |

`Pnmt.Workers` est construit par `WebApplication.CreateSlimBuilder` (hôte web minimal, pour exposer la santé ; écart accepté au plan). Les deux écoutent sur le port 8080 par défaut.

### 1.2 Profils de workers

`WORKER_PROFILE` (obligatoire, liste séparée par des virgules) : `ingestion`, `ocr`, `indexing`, `background`, `ai-extraction`. Valeur absente ou inconnue : arrêt avec message explicite. Les profils ne font aujourd'hui que qualifier le nom de service Wolverine ; aucun consommateur n'existe.

## 2. Building blocks

| Sujet | Disponible |
|---|---|
| Noyau (`Pnmt.SharedKernel`) | `Result`, `Error`, `ErrorCategory`, 29 `ErrorCodes`, `Entity`, `AggregateRoot`, `ValueObject`, `IDomainEvent`, `IntegrationEventAttribute`, `DataClassification`. L'horloge est le `TimeProvider` du framework |
| HTTP | Traduction `Result` → problem+json avec `traceId`, `GlobalExceptionHandler` (`server.error`), `ETag` |
| Sécurité | 8 rôles, 35 politiques, `ICurrentUser`, JWT Bearer, `PublicPolicyMetadata` |
| Messagerie | `IIntegrationEventPublisher` (implémentation Wolverine), enveloppe du catalogue, Outbox PostgreSQL, échanges `pnmt.events` (topic) et `pnmt.commands` (direct), routage des événements par `eventName` |
| Stockage | `IObjectStorage` sur l'API S3 standard (`AWSSDK.S3`), 10 buckets du DAT §9, health check ; empreinte vérifiée avant écriture |
| Observabilité | Serilog (console JSON compacte), OpenTelemetry (ASP.NET Core, HttpClient, `Npgsql`, Wolverine) ; export OTLP si `OTEL_EXPORTER_OTLP_ENDPOINT` est défini |

Reprises Wolverine : 1 s, 10 s, 1 min, 5 min, 5 min, puis file de rejet par défaut de Wolverine (le nommage `<file>.dlq` du DAT §6 reste à régler).

## 3. Conventions effectives

- `Directory.Build.props` : `net10.0`, nullable, `TreatWarningsAsErrors`, analyseurs (`latest-recommended`, Meziantou) ; versions centralisées avec épinglage transitif.
- Règles d'analyseurs abaissées, justifiées dans `.editorconfig` et la note (CA1716, MA0004, CA1707 dans leur portée).
- Règles de dépendance vérifiées par tests d'architecture : un module n'accède à un autre que par `Contracts` (types et références de projet) ; `Domain` en liste blanche (`SharedKernel`, son `Domain`, BCL) ; `Application` peut utiliser les abstractions de `Infrastructure.Common`, pas l'`Infrastructure` ni les `Endpoints` de son module. Les couches étant vides, les règles sont prouvées sur des violations fictives.
- Erreurs `problem+json` à codes stables (Guide A7, `server.error` ajouté).
- Secrets : jamais dans le dépôt ; user-secrets ou variables d'environnement ; `.env.example` seulement.
- Web : TypeScript strict partagé, ESLint et Prettier de `packages/config`, textes dans des fichiers `messages/fr.ts` (pas de bibliothèque d'i18n).

## 4. Contrats et tests de contrat

| Contrat | Contrôle (`Pnmt.ContractTests`) |
|---|---|
| `docs/api-reference/openapi.yaml` | Tout endpoint exposé est au contrat (méthode, chemin, `x-policy`) ; toute opération d'une itération ≤ `currentIteration` est implémentée ; `contract-coverage.json` liste exactement les 90 opérations |
| Politiques | Les 35 politiques du contrat sont enregistrées |
| `docs/events/catalogue-evenements.md` | Catalogue lisible ; événements déclarés conformes |
| Codes d'erreur | Alignement avec le Guide A7 (29 codes) ; vérifié aussi côté web (`errors.fr.ts`) |

`currentIteration` vaut 0 : aucune opération n'est due. L'itération prévue d'une opération est celle de la première US qui la cite ; les exceptions doivent être motivées. Les tests démarrent l'API sans Docker (transports et persistance Wolverine désactivés, configuration factice). `Microsoft.OpenApi` 2.x et `Microsoft.OpenApi.YamlReader` lisent le contrat. Lint du contrat : Redocly.

## 5. Données

- Aucune table métier, aucun `DbContext` de module, aucune migration.
- Convention : un module = un schéma PostgreSQL (constante `Name` de la classe de module) ; base `pnmt`, base `keycloak` distincte pour Keycloak.
- **D1** : les tables d'Outbox/Inbox Wolverine sont dans un schéma commun `wolverine`, créé au démarrage des hôtes. L'atomicité avec les écritures des modules (même connexion, même transaction EF Core) est **prouvée** par `OutboxAtomicityTests` et `EnvelopeTests` (CI GitHub Actions, conteneurs PostgreSQL et RabbitMQ réels, 2026-12-24).
- Buckets : `quarantine`, `deliveries`, `masters-staging`, `masters`, `masters-tiff`, `access`, `text`, `thumbs`, `supporting`, `exports`. `masters` et `masters-tiff` verrouillables (compliance 1 jour en local, 100 ans uniquement sur Ceph RGW).

## 6. Sécurité

- Authentification JWT Bearer contre le realm Keycloak `pnmt`, audience `pnmt-api`. Les rôles `resource_access.pnmt-api.roles` sont recopiés en claims `roles`.
- `ICurrentUser` lit `sub`, `email`, `roles` et `acr` (MFA si `acr` = `mfa`).
- Politique par défaut : utilisateur authentifié. Les 35 politiques `POL-xxx` portent une exigence **sans gestionnaire : elles refusent tout** tant qu'une itération ne les a pas définies.
- Une opération publique est déclarée par `AllowAnonymous()` et `PublicPolicyMetadata` (Sécurité §9) ; aucun endpoint ne la porte encore.
- Les refus 401/403 n'ont pas encore de corps problem+json (`auth.required`, `access.denied`).
- Événements sans donnée personnelle (convention) ; `actorUserId` reprend le `sub` Keycloak (à confirmer à l'itération 01).
- Realm de développement corrigé (portées intégrées `basic`, `profile`, `email`, `roles`, `acr`...) ; import non vérifié.

## 7. Clients web

| Élément | Réalisé |
|---|---|
| `apps/portal` (Next.js, App Router) | Accueil, `/a-propos`, `/mentions-legales`, `/robots.txt` (indexation si `PNMT_INDEXING_ENABLED=true`), `/api/health` |
| `apps/backoffice` (React, Vite) | Routes `/` et 404, TanStack Query (`staleTime` 30 s) |
| `packages/api-client` | `schema.d.ts` généré et versionné, `createPnmtClient` (jeton optionnel), `ApiError` issu de problem+json |
| `packages/ui` | Thème Mantine, `AppShellLayout`, messages d'erreur en français |
| `packages/config` | ESLint, Prettier, tsconfig, setup Vitest |

Les applications n'appellent pas encore l'API et n'ont pas d'authentification.

## 8. Infrastructure locale

`realisation/infra/local-dev/docker-compose.yml`, ports liés à `127.0.0.1` : PostgreSQL 17.12, RabbitMQ 4.4.2, OpenSearch et Dashboards 2.19.9, Valkey 8.1.13, Keycloak 26.8.4, ClamAV 1.5.5, MailHog 1.0.1, SFTP (`atmoz/sftp:alpine`, digest à épingler), plus `s3` (RustFS 1.1.0, port 9000) et `s3-init` (`amazon/aws-cli` 2.44.8, création des 10 buckets dont 2 verrouillés), non exécutés (D8).

**ADR-002** : Ceph RGW en production ; en local, en tests et en recette transitoire, **RustFS 1.1.0** (repli SeaweedFS 4.59), retenu par l'essai `s3-trial` du 2026-12-24. Le code se limite à l'API S3 standard.

## 9. Intégration continue

Fichiers livrés par la Task 9 (confrontés à la clôture). **Aucun workflow n'a encore tourné** et aucune image n'a été construite (D8).

| Fichier | Contenu |
|---|---|
| `.github/workflows/ci.yml` | Pull requests et `main` : `contracts-lint`, `backend` (format, build, tests hors `Category=Integration`), `backend-integration`, `web`, `security` (gitleaks, vulnérabilités, licences), et `ci`, job d'agrégation seul statut requis sur `main` |
| `.github/workflows/images.yml` | `main`, tags `v*`, manuel : images `pnmt-{api,workers,portal,backoffice}` vers GHCR |
| `.github/workflows/codeql.yml` | C# et JavaScript/TypeScript ; désactivé si dépôt privé sans GitHub Advanced Security |
| `.github/dependabot.yml`, `pull_request_template.md` | Mises à jour hebdomadaires ; checklist du Guide C5 |
| `realisation/deploy/docker/` | 4 Dockerfiles non root (image worker sans outils OCR) et configuration nginx du back-office |

Compléments livrés : `.dockerignore` ; listes blanches de licences et script de contrôle npm dans `.github/licenses/` (contrôles exécutés localement : 202 paquets NuGet et 366 npm conformes) ; sonde de santé .NET minimale `realisation/deploy/docker/healthcheck/` (les images *chiseled* n'ont ni shell ni `curl`) ; image API en variante `chiseled-extra` (ICU). Actions épinglées par SHA (tableau dans la note), permissions minimales, gitleaks par l'action officielle. CodeQL actif (C# et JavaScript/TypeScript ; dépôt public confirmé le 2026-12-24).

**Limites connues** : `backend-integration` ne demande plus de variable S3 : la cause du statut `ci` rouge est levée, sous réserve du passage en CI ; les workflows ciblent `main` alors que la branche par défaut du dépôt distant est `master` (à décider) ; la CI cible du DAT §16 (SBOM, Trivy, signature Cosign, couverture publiée, lint Markdown des contrats) n'est pas livrée en 00 : itération 09 (durcissement) ; les projets `Pnmt.<Module>.UnitTests` du DAT §4.2 seront créés avec le premier code métier de chaque module.

## 10. Décisions

| # | Décision | État |
|---|---|---|
| D1 | Schéma commun `wolverine` pour l'Outbox/Inbox (écart au DAT §6, mis à jour) | Prouvée en CI |
| D2 | CI GitHub Actions, job d'agrégation `ci`, images sur GHCR | Workflows livrés, jamais exécutés |
| D3 | Couverture progressive du contrat par `contract-coverage.json` | Appliquée |
| D4 | Majeures fixées par le plan, versions exactes consignées dans la note | Appliquée |
| D5 | Image worker minimale ; outils OCR/PDF à l'itération 02 | Dockerfile livré (runtime .NET seul), image non construite |
| D6 | Bibliothèques sous licence libre (Guide C4) ; MediatR, MassTransit ≥ 9, FluentAssertions ≥ 8 interdits | Vérifiée pour NuGet et npm |
| D7 | Stockage objet : ADR-002 | RustFS 1.1.0 retenu (repli SeaweedFS 4.59) ; fixture et compose à prouver |
| D8 | Validations Docker différées ; aucune n'est réputée passée sans exécution | En cours (§12) |

### Versions et écarts arbitrés

| Écart | Raison |
|---|---|
| WolverineFx 6.68.4 et non 7.x | La 7.x impose Npgsql 11, incompatible avec le fournisseur EF Core 10 |
| `WolverineFx.RuntimeCompilation` ajouté | Nécessaire au démarrage des hôtes depuis Wolverine 6 |
| `xunit.v3.mtp-off` | `dotnet test --filter` sur le SDK 10 |
| `Microsoft.OpenApi` 2.13.1 + `YamlReader` au lieu de `Microsoft.OpenApi.Readers` | 1.x incompatible avec ASP.NET Core 10 |
| Pas d'`OpenTelemetry.Instrumentation.EntityFrameworkCore` | Aucune version stable ; traces par la source `Npgsql` |
| `System.Text.Json` et `Microsoft.Bcl.Cryptography` épinglés | Versions par défaut vulnérables |
| TypeScript 5.9.3 (et non 7), ESLint 9 (et non 10) | Compatibilité des outils et plugins |
| `sharp` non installé | Binaires LGPL ; pas d'optimisation d'images Next.js |
| Licences transitives BlueOak-1.0.0, Python-2.0, CC0-1.0, CC-BY-4.0 | Admises pour l'outillage (Guide C4), validées au point d'arrêt du groupe 3 |

## 11. Limites connues et reste à faire

- Aucun métier : ni table, ni endpoint métier, ni page fonctionnelle, ni consommateur.
- Toutes les politiques sont refusées.
- Frontaux sans authentification ; pas de tests `axe` ni Playwright.
- Aucun environnement déployé ; recette (D-1) à l'itération 01, Kubernetes et Ceph RGW à l'itération 09.
- Outils OCR/PDF absents de l'image worker (itération 02).
- S3 de développement (RustFS) non éprouvé par la fixture ni par le compose ; écart de comportement possible avec Ceph RGW (test WORM à l'itération 09).
- **D-7 ouvert** : accord du client sur l'usage de l'IA dans la réalisation à confirmer.
- Wolverine ne découvre que les handlers de l'assembly hôte : `Discovery.IncludeAssembly` à ajouter à l'itération 01.
- `/health/ready` ne couvre pas OpenSearch.
- La règle d'architecture `Domain` reconnaît la BCL par le préfixe `System` : revoir toute `PackageReference` ajoutée à un module.

## 12. Validations différées (D8)

| Validation | Tâche |
|---|---|
| Service `s3`/`s3-init` avec RustFS : montage `/data`, image sans commande explicite, image `amazon/aws-cli`, Object Lock par défaut | 3 / 12 |
| `docker compose up -d` : services sains en moins de 3 min, issuer, buckets, Object Lock COMPLIANCE 1 jour, extensions PostgreSQL, vhost, `init.sql` | 3 |
| Jeton du realm : `sub`, `resource_access.pnmt-api.roles`, `email`, `acr` | 3 / itération 01 |
| Épinglage de `atmoz/sftp` par digest | 3 |
| Santé de l'API contre les dépendances réelles et 500 `server.error` (`HealthAndErrorsTests`) | 5 |
| Fixture d'intégration sur RustFS (identifiants injectés, attente HTTP) : job `backend-integration` | 12 |
| Construction des 4 images (démarrage, `HEALTHCHECK`, `WORKER_PROFILE=unknown` dans l'image) et `actionlint` | 9 |
| Push de la branche, pull request et statut `ci` vert (dont gitleaks) — après accord de l'utilisateur | 9 |

À la reprise : arrêter les conteneurs `pnmt` restés dans WSL (`docker compose -p pnmt down`, sans `-v`).
