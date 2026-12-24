# Iteration 00 - Notes de realisation

Trace de réalisation du socle technique (plan : `planning/iteration-00-socle-technique.md`).

**Référence de base** : `11f86df21aa7ca7c0384cbbeb74e9173755f2c62` (commit `docs: passage a GitHub Actions et plan de l'iteration 00`) · **Branche** : `iteration-00/socle-technique`

## Decisions initiales

| # | Décision |
|---|---|
| D1 | Tables d'Outbox/Inbox Wolverine dans un schéma commun `wolverine` de la base `pnmt` (écart au DAT §6, mis à jour en Task 6) ; atomicité prouvée par test d'intégration. |
| D2 | CI GitHub Actions : `ci.yml`, `images.yml`, `codeql.yml` dans `.github/workflows/`, job d'agrégation `ci` seul statut requis sur `main`, actions épinglées par SHA, permissions minimales, images sur GHCR. |
| D3 | Couverture du contrat progressive via `realisation/contract-coverage.json` (operationId → itération prévue). |
| D4 | Majeures fixées par le plan ; versions exactes épinglées à l'implémentation et consignées ici. |
| D5 | Image worker minimale en 00 ; outils OCR/PDF ajoutés en 02. |
| D6 | Bibliothèques sous licence libre (Guide C4) ; MediatR, MassTransit ≥ 9, FluentAssertions ≥ 8 interdits. |
| D7 | Stockage objet : ADR-002 (Ceph RGW en production ; S3 léger avec Object Lock en local, recette D-1 et tests ; API S3 standard via `AWSSDK.S3`). |
| D8 | Validations Docker différées tant que WSL est occupé ; rejouées à la reprise ; aucune n'est réputée passée sans exécution. |

### Décisions et constats de démarrage (orchestrateur)

- **Environnement du poste** (constaté le 2026-12-24) : SDK .NET 10.0.403 (et 9.0.321), Node 24.22.1, corepack 0.36.0 (pnpm à activer par corepack en Task 8). Docker n'est pas installé côté Windows : il est disponible **dans WSL2 (distribution Ubuntu), Docker Engine 28.5.2, 8 Go de mémoire, `vm.max_map_count = 1048576`**. Les commandes Docker de l'itération sont exécutées par `wsl -d Ubuntu -- docker ...` depuis `/mnt/c/Cheick/looni`. Conséquence à traiter en Task 7 (Testcontainers depuis `dotnet test` sous Windows) : exposer le démon WSL ou exécuter les tests d'intégration dans WSL — à décider à ce moment-là et à consigner.
- **Sous-agents** : `.claude/agents/implementeur.md` et `relecteur.md` sont créés en Task 2, mais un agent défini en cours de session n'est chargé qu'au démarrage d'une nouvelle session Claude Code. Pour le groupe 1, la délégation se fait à un sous-agent généraliste (modèle Sonnet pour l'implémentation, Opus pour la relecture) auquel on transmet le contenu exact du fichier d'agent comme consigne. Même comportement attendu ; écart de forme uniquement.
- **Plan corrigé** : la structure cible de Task 1 Step 2 mentionnait un dossier `realisation/ci` devenu sans objet avec GitHub Actions (workflows dans `.github/workflows/`) ; mention retirée du plan.
- **D-7** (accord du client sur l'usage de l'IA dans la réalisation) : toujours à confirmer ; la réalisation démarre à la demande de l'utilisateur, le point reste ouvert dans les limites.

## Validations attendues

Reprise de la section « Tests et validations » du plan :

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

## Avancement Task 1

Branche `iteration-00/socle-technique` créée depuis `11f86df`. Fichiers créés : cette note, `realisation/README.md`, `realisation/docs/implementation-notes/corrections-transverses.md`.

## Avancement Task 2

`.claude/agents/implementeur.md` (modèle `sonnet`) et `.claude/agents/relecteur.md` (modèle `opus`, outils Read, Grep, Glob, Bash, Write) créés avec le contenu exact du plan. Chargés par Claude Code au prochain démarrage de session (voir décisions de démarrage).

## Avancement Task 3

**Statut : incomplète.** Fichiers écrits, validation (Step 4) non réalisée. Steps 1 à 4 ouverts (Steps 2 et 3 décochés après REV-00-004, en attente du service `s3`).

Livré dans `realisation/infra/local-dev/` : `docker-compose.yml`, `.env.example`, `postgres/init.sql`, `minio/init-buckets.sh`, `README.md`. `.gitignore` complété. Un `.env` local (non suivi) a été copié depuis l'exemple.

Images (tags) : `postgres:17.12`, `rabbitmq:4.4.2-management`, `opensearchproject/opensearch:2.19.9`, `opensearchproject/opensearch-dashboards:2.19.9`, `valkey/valkey:8.1.13`, `quay.io/keycloak/keycloak:26.8.4`, `clamav/clamav:1.5.5`, `mailhog/mailhog:v1.0.1`, `atmoz/sftp:alpine` (pas de tag de version publié ; digest à épingler). MinIO : voir ci-dessous.

### Vérifications

- Réussies : `docker compose config -q`, `sh -n minio/init-buckets.sh`.
- `docker compose up -d` sur les 9 services hors MinIO : images téléchargées, conteneurs démarrés ; `postgres` et `opensearch` vus `healthy`. Durée 7 min 23 s, téléchargements compris.
- Ensuite la VM WSL a cessé de répondre (`Wsl/Service/0x8007274c`, ports 8081, 9200 et 8025 en délai dépassé) pendant plus de 20 minutes. **Non vérifiés** : état de santé des autres services, démarrage en moins de 3 minutes, issuer Keycloak, extensions PostgreSQL, vhost RabbitMQ, buckets et WORM.
- Cause probable, non démontrée : manque de mémoire (poste à 16 Go, environ 3 Go libres ; d'autres ports à l'écoute dans WSL, dont 6443, suggèrent un cluster Kubernetes actif en parallèle).

### Blocage MinIO

Au 2026-12-24, `minio/minio` et `minio/mc` sont introuvables sur Docker Hub (API 404, pull refusé) et les manifestes testés sur `quay.io` sont absents. Les dépôts GitHub sont archivés. Aucun tag `RELEASE.*` ne peut donc être épinglé et vérifié. Le compose conserve, à titre indicatif et **non vérifiable**, `RELEASE.2025-09-07T16-13-09Z` (serveur) et `RELEASE.2025-08-13T08-35-41Z` (mc), surchargeables par `MINIO_IMAGE` / `MINIO_MC_IMAGE`. Conséquence : `docker compose up -d` sans liste de services échoue. `init-buckets.sh` n'a jamais été exécuté. Aucune image tierce de remplacement n'a été téléchargée (outil non qualifié).

### Risque MinIO

L'image communautaire n'est plus maintenue ni distribuée : à réévaluer (registre miroir, image tierce, construction depuis les sources ou autre stockage S3 compatible avec Object Lock). La décision touche aussi le DAT (production, opérateur MinIO) et les tests d'intégration Testcontainers (Task 7). Elle n'est pas prise ici.

### Choix et écarts

- Mot de passe du rôle `keycloak` lu depuis l'environnement par `\getenv` (psql) : `init.sql` reste un fichier SQL, sans secret.
- `minio-init` n'a pas de healthcheck (tâche ponctuelle). La commande `docker compose exec minio-init mc ls local` du plan ne peut pas fonctionner sur un conteneur arrêté : commande de remplacement dans le README.
- Healthchecks : Keycloak par `bash` / `/dev/tcp` sur le port 9000 ; SFTP limité à l'écoute du port 22 ; les autres avec les outils des images (non encore éprouvés pour la plupart).
- Cycles de vie (expirations) et comptes S3 distincts du DAT §9 non configurés : non demandés par la Task 3. Rétention par défaut de 100 ans volontairement absente en local. **Arbitrage de l'orchestrateur (REV-00-001)** : rétention par défaut COMPLIANCE de 1 jour en local sur `masters` et `masters-tiff` (objets de test supprimables) ; 100 ans uniquement sur Ceph RGW. Plan Task 3 Step 1 aligné.
- SFTP : volume nommé, non relié au bucket `deliveries` (DAT §3 ; le plan demande un répertoire).

### Point à vérifier sur le contrat Keycloak

`realm-pnmt-dev.json` déclare `clientScopes` sans y définir `profile`, `email`, `roles`, que ses clients référencent. Hypothèse (non vérifiée) : Keycloak ne crée alors pas les portées intégrées à l'import, et les jetons n'auraient pas les rôles ni l'e-mail. À contrôler au premier import réussi ; `docs/` non modifié.

### Arbitrages de l'orchestrateur après le retour de la Task 3 (2026-12-24)

- **MinIO introuvable → ADR-002** : décision de l'utilisateur : **Ceph RGW** (Rook) en production ; en local et en tests d'intégration, implémentation S3 légère avec Object Lock retenue après un court essai ; code limité à l'API S3 standard (`AWSSDK.S3`). Documents mis à jour dans la même tâche : DAT v0.3 (§2, §3, §4.2, §7, §9 + nouvel ADR-002 en §9.1, §15, §17, §19, risque R12), Architecture (diagramme, §7, stack), Guide A14, CLAUDE.md, plan (D7, Task 3, Task 4, Task 5, Task 10). Le `docker-compose.yml` livré garde provisoirement le service `minio` (images non téléchargeables) : il sera remplacé par le service `s3` / `s3-init` après l'essai.
- **WSL occupé → D8** : décision de l'utilisateur : continuer sans WSL, occupé par une autre charge ; reprise des tâches nécessitant Docker quand il sera libéré. Aucun `wsl --shutdown` n'a été fait. Les conteneurs `pnmt` démarrés par l'implémenteur sont peut-être encore présents dans WSL : à arrêter (`docker compose -p pnmt down`, sans `-v`) à la reprise.
- **Realm Keycloak corrigé (contrat d'abord)** : constat de l'implémenteur confirmé — `clientScopes` déclarait seulement les portées métier, donc Keycloak n'aurait pas créé `basic`, `profile`, `email`, `roles`, `web-origins`, `acr`, `offline_access` (jetons sans `sub`, rôles, e-mail ni `acr`, requis par `PNMT-CI-Securite.md` §8). Ajout de ces portées et de leurs mappers, `defaultDefaultClientScopes` / `defaultOptionalClientScopes`, retrait de `openid` (pas une portée Keycloak) des portées des clients. Vérification sur instance réelle différée (D8).

### Validations restant à jouer (D8)

| Validation | Tâche |
|---|---|
| Essai ADR-002 et choix de l'implémentation S3 de développement ; remplacement du service `minio` par `s3`/`s3-init` (+ variables `S3_ACCESS_KEY`, `S3_SECRET_KEY`, dossier `s3/`) | Task 3 Step 1 |
| `docker compose up -d` : 10 services sains en moins de 3 min, `issuer` du realm, 10 buckets dont 2 avec Object Lock, extensions PG, vhost `pnmt` | Task 3 Step 4 |
| Import du realm corrigé : jeton contenant `sub`, `resource_access.pnmt-api.roles`, `email`, `acr` | Task 3 Step 4 (+ itération 01) |
| `init.sql` avec `\getenv` (non éprouvé) | Task 3 Step 4 |
| Règle Object Lock par défaut : `get-object-lock-configuration` sur `masters` et `masters-tiff` → `Mode: COMPLIANCE`, `Days: 1` | Task 3 Step 4 |
| Épinglage de `atmoz/sftp` par digest (`atmoz/sftp:alpine@sha256:…`, pas de tag de version publié) | Task 3 Step 1 |
| `.env.example` et README de l'infra locale alignés sur le service `s3` (Steps 2 et 3 décochés, REV-00-004) | Task 3 Steps 2 et 3 |
| Arrêt des conteneurs `pnmt` restés dans WSL (`docker compose -p pnmt down`, sans `-v`) avant toute relance | Reprise |
| `dotnet test … --filter "FullyQualifiedName~ResultTests\|FullyQualifiedName~HealthAndErrorsTests"` : doit prouver `/health/live` 200, `/health/ready` 200 avec PostgreSQL, RabbitMQ et S3, et une exception rendue en 500 problem+json `server.error` avec `traceId` | Task 5 Step 8 |
| `dotnet test … --filter "FullyQualifiedName~Messaging"` : doit prouver qu'un commit écrit la ligne et délivre le message, qu'un échec ne laisse ni ligne ni message (D1), et que l'enveloppe est conforme au catalogue §3 ; puis remplacer « à prouver » au DAT §6 | Task 6 Step 5 | **Joué le 2026-12-24 en CI (premier passage de la PR) : 3 tests passés — D1 prouvée.**
| Définir `PNMT_TEST_S3_IMAGE`, `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY` (toutes obligatoires) après l'essai ADR-002 ; sans elles, `HealthAndErrorsTests` échoue avec un message explicite. L'injection des identifiants dans le conteneur (noms de variables propres à l'image) est à câbler après cet essai | Task 5 Step 8 |
| Construction des 4 images (`docker build`, contexte racine), démarrage en non root et `HEALTHCHECK` au vert (dont sonde .NET sur image chiseled, CSP du back-office, portail standalone) | Task 9 Step 6 |
| `docker run --rm -e WORKER_PROFILE=unknown pnmt-workers:local` : message explicite et code de sortie non nul | Task 9 Step 6 |
| `actionlint` (image `rhysd/actionlint`) sur les 3 workflows | Task 9 Step 6 |
| Branche poussée, pull request, statut `ci` vert (inclut gitleaks sur l'historique et `backend-integration`, après l'essai ADR-002) | Task 9 Step 6 |

## Avancement Task 4

**Statut : terminée** (Steps 1 à 4).

Livré : `realisation/src/backend/` — `Pnmt.sln` (32 projets : 2 hôtes, 2 building blocks, 24 projets de modules, 4 projets de tests), `global.json` (SDK 10.0.100, `latestFeature`), `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.config/dotnet-tools.json` (`nuget-license` 4.0.21). Chaque module a ses dossiers `Domain/`, `Application/`, `Infrastructure/`, `Endpoints/` et sa classe `<Module>Module`.

`dotnet build realisation/src/backend/Pnmt.sln -c Release` : 0 avertissement, 0 erreur. `dotnet format … --verify-no-changes` : aucun écart. `dotnet list package --vulnerable --include-transitive` : aucune vulnérabilité.

#### Versions et licences des paquets référencés

| Paquet | Version | Licence | Remarque |
|---|---|---|---|
| AspNetCore.HealthChecks.NpgSql | 9.0.0 | Apache-2.0 | — |
| AspNetCore.HealthChecks.Rabbitmq | 9.0.0 | Apache-2.0 | — |
| AWSSDK.S3 | 4.1.100.2 | Apache-2.0 | — |
| EFCore.NamingConventions | 10.0.1 | Apache-2.0 | — |
| FluentValidation | 12.2.0 | Apache-2.0 | — |
| Meziantou.Analyzer | 3.0.362 | MIT | — |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 | MIT | — |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | — |
| Microsoft.AspNetCore.OpenApi | 10.0.16 | MIT | — |
| Microsoft.EntityFrameworkCore | 10.0.16 | MIT | — |
| Microsoft.EntityFrameworkCore.Relational | 10.0.16 | MIT | — |
| Microsoft.Bcl.Cryptography | 10.0.16 | MIT | transitif épinglé (correctif) |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT | — |
| Microsoft.OpenApi | 2.13.1 | MIT | — |
| Microsoft.OpenApi.YamlReader | 2.13.1 | MIT | — |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | PostgreSQL | — |
| NSubstitute | 6.2.0 | BSD-3-Clause | — |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.22.0 | Apache-2.0 | — |
| OpenTelemetry.Extensions.Hosting | 1.22.0 | Apache-2.0 | — |
| OpenTelemetry.Instrumentation.AspNetCore | 1.22.0 | Apache-2.0 | — |
| OpenTelemetry.Instrumentation.Http | 1.22.0 | Apache-2.0 | — |
| Serilog.AspNetCore | 11.0.1 | Apache-2.0 | — |
| Serilog.Sinks.OpenTelemetry | 4.3.1 | Apache-2.0 | — |
| Shouldly | 4.3.0 | BSD-3-Clause | — |
| Testcontainers | 4.17.0 | MIT | — |
| Testcontainers.PostgreSql | 4.17.0 | MIT | — |
| Testcontainers.RabbitMq | 4.17.0 | MIT | — |
| System.Text.Json | 11.0.1 | MIT | transitif épinglé (correctif) |
| TngTech.ArchUnitNET.xUnitV3 | 0.13.5 | Apache-2.0 | — |
| WolverineFx | 6.68.4 | MIT | — |
| WolverineFx.EntityFrameworkCore | 6.68.4 | MIT | — |
| WolverineFx.Postgresql | 6.68.4 | MIT | — |
| WolverineFx.RabbitMQ | 6.68.4 | MIT | — |
| WolverineFx.RuntimeCompilation | 6.68.4 | MIT | — |
| xunit.runner.visualstudio | 4.0.2 | Apache-2.0 | — |
| xunit.v3.mtp-off | 4.0.4 | Apache-2.0 | — |
| YamlDotNet | 18.1.2 | MIT | — |

Inventaire `nuget-license -t` : 202 paquets, MIT 151, Apache-2.0 41, BSD-3-Clause 6, PostgreSQL 3, Apache-2.0 OR MPL-2.0 1. Aucune licence commerciale ou « source-available » ; ni MediatR, ni MassTransit, ni FluentAssertions. `FluentValidation`, `NSubstitute`, `YamlDotNet`, `Microsoft.OpenApi*` sont référencés d'avance (liste du plan), sans code métier.

Dépendances transitives :

- **Apache-2.0** (27) : AWSSDK.Core 4.1.100.2, AWSSDK.Extensions.Numerics 4.1.100, Castle.Core 5.1.1, Grpc.Core.Api 2.71.0, Grpc.Net.Client 2.71.0, Grpc.Net.Common 2.71.0, NewId 4.0.1, OpenTelemetry 1.22.0, OpenTelemetry.Api 1.22.0, OpenTelemetry.Api.ProviderBuilderExtensions 1.22.0, Serilog 4.4.2, Serilog.Extensions.Hosting 11.0.1, Serilog.Extensions.Logging 11.0.1, Serilog.Formatting.Compact 3.1.0, Serilog.Settings.Configuration 11.0.1, Serilog.Sinks.Console 6.1.2, Serilog.Sinks.Debug 3.0.1, Serilog.Sinks.File 7.0.0, System.Linq.Dynamic.Core 1.7.4, TngTech.ArchUnitNET 0.13.5, xunit.analyzers 2.4.0, xunit.v3.assert 4.0.4, xunit.v3.common 4.0.4, xunit.v3.core.mtp-off 4.0.4, xunit.v3.extensibility.core 4.0.4, xunit.v3.runner.common 4.0.4, xunit.v3.runner.inproc.console 4.0.4.
- **Apache-2.0 OR MPL-2.0** (1) : RabbitMQ.Client 7.2.2.
- **BSD-3-Clause** (4) : Google.Protobuf 3.30.1, NetTopologySuite 2.5.0, NetTopologySuite.IO.PostGis 2.1.0, Polly.Core 8.6.5.
- **MIT** (131) : BouncyCastle.Cryptography 2.7.0, Cronos 0.11.0, CycleDetection 2.0.0, DiffEngine 11.3.0, Docker.DotNet.Enhanced 4.3.3, Docker.DotNet.Enhanced.Handler.Abstractions 4.3.3, Docker.DotNet.Enhanced.LegacyHttp 4.3.3, Docker.DotNet.Enhanced.NativeHttp 4.3.3, Docker.DotNet.Enhanced.NPipe 4.3.3, Docker.DotNet.Enhanced.Unix 4.3.3, Docker.DotNet.Enhanced.X509 4.3.3, EmptyFiles 4.4.0, FastExpressionCompiler 5.4.1, Humanizer.Core 2.14.1, ImTools 4.0.0, JasperFx 2.102.0, JasperFx.Events 2.102.0, JasperFx.RuntimeCompiler 5.1.0, JasperFx.SourceGenerator 2.102.0, JetBrains.Annotations 2026.2.0, Microsoft.AspNetCore.TestHost 10.0.16, Microsoft.Bcl.AsyncInterfaces 6.0.0, Microsoft.Bcl.AsyncInterfaces 9.0.0, Microsoft.Bcl.TimeProvider 10.0.0, Microsoft.Build.Framework 18.0.2, Microsoft.CodeAnalysis 5.0.0, Microsoft.CodeAnalysis.Analyzers 3.11.0, Microsoft.CodeAnalysis.Common 5.0.0, Microsoft.CodeAnalysis.CSharp 5.0.0, Microsoft.CodeAnalysis.CSharp.Scripting 5.0.0, Microsoft.CodeAnalysis.CSharp.Workspaces 5.0.0, Microsoft.CodeAnalysis.Scripting 5.0.0, Microsoft.CodeAnalysis.Scripting.Common 5.0.0, Microsoft.CodeAnalysis.VisualBasic 5.0.0, Microsoft.CodeAnalysis.VisualBasic.Workspaces 5.0.0, Microsoft.CodeAnalysis.Workspaces.Common 5.0.0, Microsoft.CodeAnalysis.Workspaces.MSBuild 5.0.0, Microsoft.CodeCoverage 18.13.0, Microsoft.EntityFrameworkCore.Abstractions 10.0.16, Microsoft.EntityFrameworkCore.Analyzers 10.0.16, Microsoft.EntityFrameworkCore.Design 10.0.4, Microsoft.Extensions.Caching.Abstractions 10.0.16, Microsoft.Extensions.Caching.Memory 10.0.16, Microsoft.Extensions.Configuration 11.0.0, Microsoft.Extensions.Configuration.Abstractions 11.0.0, Microsoft.Extensions.Configuration.Binder 11.0.0, Microsoft.Extensions.Configuration.CommandLine 10.0.0, Microsoft.Extensions.Configuration.CommandLine 10.0.16, Microsoft.Extensions.Configuration.EnvironmentVariables 10.0.0, Microsoft.Extensions.Configuration.EnvironmentVariables 10.0.16, Microsoft.Extensions.Configuration.FileExtensions 10.0.0, Microsoft.Extensions.Configuration.FileExtensions 10.0.16, Microsoft.Extensions.Configuration.Json 10.0.0, Microsoft.Extensions.Configuration.Json 10.0.16, Microsoft.Extensions.Configuration.UserSecrets 10.0.0, Microsoft.Extensions.Configuration.UserSecrets 10.0.16, Microsoft.Extensions.DependencyInjection 11.0.0, Microsoft.Extensions.DependencyInjection.Abstractions 11.0.0, Microsoft.Extensions.DependencyModel 11.0.0, Microsoft.Extensions.Diagnostics 10.0.0, Microsoft.Extensions.Diagnostics 10.0.16, Microsoft.Extensions.Diagnostics.Abstractions 11.0.0, Microsoft.Extensions.Diagnostics.HealthChecks 8.0.11, Microsoft.Extensions.Diagnostics.HealthChecks.Abstractions 10.0.0, Microsoft.Extensions.FileProviders.Abstractions 11.0.0, Microsoft.Extensions.FileProviders.Physical 10.0.0, Microsoft.Extensions.FileProviders.Physical 10.0.16, Microsoft.Extensions.FileSystemGlobbing 10.0.0, Microsoft.Extensions.FileSystemGlobbing 10.0.16, Microsoft.Extensions.Hosting 10.0.0, Microsoft.Extensions.Hosting 10.0.16, Microsoft.Extensions.Hosting.Abstractions 11.0.0, Microsoft.Extensions.Logging 11.0.0, Microsoft.Extensions.Logging.Abstractions 11.0.0, Microsoft.Extensions.Logging.Configuration 10.0.0, Microsoft.Extensions.Logging.Configuration 10.0.16, Microsoft.Extensions.Logging.Console 10.0.0, Microsoft.Extensions.Logging.Console 10.0.16, Microsoft.Extensions.Logging.Debug 10.0.0, Microsoft.Extensions.Logging.Debug 10.0.16, Microsoft.Extensions.Logging.EventLog 10.0.0, Microsoft.Extensions.Logging.EventLog 10.0.16, Microsoft.Extensions.Logging.EventSource 10.0.0, Microsoft.Extensions.Logging.EventSource 10.0.16, Microsoft.Extensions.ObjectPool 10.0.2, Microsoft.Extensions.Options 11.0.0, Microsoft.Extensions.Options.ConfigurationExtensions 10.0.0, Microsoft.Extensions.Options.ConfigurationExtensions 10.0.16, Microsoft.Extensions.Primitives 11.0.0, Microsoft.IdentityModel.Abstractions 8.19.2, Microsoft.IdentityModel.JsonWebTokens 8.19.2, Microsoft.IdentityModel.Logging 8.19.2, Microsoft.IdentityModel.Protocols 8.19.2, Microsoft.IdentityModel.Protocols.OpenIdConnect 8.19.2, Microsoft.IdentityModel.Tokens 8.19.2, Microsoft.TestPlatform.ObjectModel 18.13.0, Microsoft.TestPlatform.TestHost 18.13.0, Microsoft.VisualStudio.SolutionPersistence 1.0.52, Microsoft.Win32.Registry 5.0.0, Mono.Cecil 0.11.6, Mono.TextTemplating 3.0.0, Newtonsoft.Json 13.0.3, Newtonsoft.Json 13.0.4, SharpYaml 2.1.5, SharpZipLib 1.4.2, Spectre.Console 0.55.0, Spectre.Console.Ansi 0.55.0, SSH.NET 2026.0.0, System.CodeDom 6.0.0, System.Composition 9.0.0, System.Composition.AttributedModel 9.0.0, System.Composition.Convention 9.0.0, System.Composition.Hosting 9.0.0, System.Composition.Runtime 9.0.0, System.Composition.TypedParts 9.0.0, System.Diagnostics.DiagnosticSource 11.0.0, System.Diagnostics.EventLog 10.0.0, System.Diagnostics.EventLog 10.0.16, System.IdentityModel.Tokens.Jwt 8.19.2, System.IO.Hashing 11.0.0, System.IO.Pipelines 11.0.1, System.Management 6.0.1, System.Security.AccessControl 6.0.1, System.Text.Encodings.Web 11.0.1, System.Threading.RateLimiting 8.0.0, System.ValueTuple 4.6.2, Weasel.Core 9.51.2, Weasel.EntityFrameworkCore 9.51.2, Weasel.Postgresql 9.51.2, WolverineFx.Newtonsoft 6.68.4, WolverineFx.RDBMS 6.68.4.
- **PostgreSQL** (2) : Npgsql 10.0.4, Npgsql.NetTopologySuite 9.0.4.

#### Choix de versions et écarts

- **Wolverine 6.68.4 et non 7.4.3** (dernière publiée) : la 7.x impose Npgsql 11, qui supprime `NpgsqlConnectionStringBuilder.Multiplexing`, encore appelé par `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4 (vérifié par résolution des références binaires). La 6.68.4 reste sur Npgsql 10 ; références binaires vers Npgsql toutes résolues. À réévaluer avec .NET 11 ou un fournisseur EF compatible Npgsql 11.
- **`WolverineFx.RuntimeCompilation` ajouté** (MIT, même famille, non listé au plan) : depuis Wolverine 6, le compilateur d'exécution est un paquet séparé ; sans lui aucun hôte ne démarre.
- **`xunit.v3.mtp-off` 4.0.4** au lieu du métapaquet `xunit.v3` : ce dernier (4.x) impose Microsoft.Testing.Platform, avec lequel `dotnet test --filter` (commandes du plan) échoue sur le SDK 10. Même bibliothèque, exécution VSTest.
- **`OpenTelemetry.Instrumentation.EntityFrameworkCore` non référencé** : aucune version stable publiée. Les traces des commandes EF Core viennent de la source `Npgsql`. Les métriques runtime utilisent le compteur intégré `System.Runtime`.
- **`Microsoft.OpenApi` 2.13.1 + `Microsoft.OpenApi.YamlReader` 2.13.1** au lieu de `Microsoft.OpenApi.Readers` (1.x, incompatible avec ASP.NET Core 10).
- **`TngTech.ArchUnitNET.xUnitV3` 0.13.5** : existe, mais compilé contre `xunit.v3.assert` 1.1.0 ; comportement à confirmer en Task 7 (repli : `TngTech.ArchUnitNET` + Shouldly).
- Microsoft.* en 10.0.x (les 11.x ciblent net11.0).
- Épinglage transitif central activé : `System.Text.Json` 11.0.1 et `Microsoft.Bcl.Cryptography` 10.0.16, les versions résolues par défaut étant vulnérables (NU1903).

#### Règles d'analyseurs abaissées (`.editorconfig`)

| Règle | Portée | Justification |
|---|---|---|
| CA1716 | `src/BuildingBlocks/Pnmt.SharedKernel/**.cs` | Le type `Error` est imposé par le plan ; code consommé en C# seulement (restreinte par REV-00-104) |
| MA0004 | `Program.cs` | Aucun `SynchronizationContext` dans un hôte ASP.NET Core |
| MA0004 | `tests/**` | `ConfigureAwait(false)` déconseillé sous xUnit (xUnit1030) |
| CA1707 | `tests/**` | Noms `Methode_condition_resultat` imposés par le guide A2 |

## Avancement Task 5

**Statut : Steps 1 à 7 faits ; Step 8 partiel** (`ResultTests` passent ; `HealthAndErrorsTests` écrits, non exécutés, D8).

Livré : SharedKernel (`Result`, `Error`, `ErrorCategory`, 29 `ErrorCodes`, `Entity`, `AggregateRoot`, `ValueObject`, `IDomainEvent`) ; `Http/` (problem+json, `ETag`, `GlobalExceptionHandler`) ; `Security/` (8 rôles, 35 politiques refusant tout, `ICurrentUser`, JWT Bearer) ; `Observability/` ; `Storage/` (`IObjectStorage`, S3, 10 buckets) ; `Pnmt.Api` ; ligne `server.error` au Guide A7. Par script : les 35 `Policies` sont identiques aux `x-policy` du contrat, les 8 `Role` aux rôles du realm.

`dotnet test … --filter "Category!=Integration"` : 5 tests réussis à la livraison de la Task 5 (`ResultTests`) ; 39 après les corrections de la revue 1 du groupe 2 (voir « Corrections d'alignement post-revue »). `Pnmt.ContractTests` reste vide jusqu'à la Task 7.

#### Configuration et secrets

Aucun secret dans `appsettings*.json`. Clés à fournir par variables d'environnement ou `dotnet user-secrets` (projets `Pnmt.Api` et `Pnmt.Workers`) :

| Clé (variable d'environnement : `:` remplacé par `__`) | Contenu |
|---|---|
| `ConnectionStrings:Pnmt` | Chaîne complète, mot de passe compris (remplace celle de `appsettings.Development.json`) |
| `Pnmt:Messaging:Password` | Mot de passe RabbitMQ |
| `Pnmt:Storage:AccessKey`, `Pnmt:Storage:SecretKey` | Identifiants S3 |

En local, définir `ASPNETCORE_ENVIRONMENT=Development` (API) ou `DOTNET_ENVIRONMENT=Development` (workers) : sans cela ni `appsettings.Development.json` ni les user-secrets ne sont lus. L'API et les workers écoutent tous deux sur 8080 : surcharger `Urls` pour les lancer ensemble (à reprendre dans l'onboarding, Task 10).

#### Précisions d'implémentation et limites

- `ETag.ParseRequired` renvoie `Result<uint>` (exemple du Guide A6 aligné, REV-00-108) ; une valeur illisible donne `concurrency.stale` (412).
- `GlobalExceptionHandler` : une `BadHttpRequestException` garde son statut (`request.invalid`, `file.too-large` pour 413) au lieu de devenir un 500.
- `traceId` = identifiant de l'`Activity` courante, à défaut `HttpContext.TraceIdentifier` (REV-00-103), identique dans la réponse et dans le log.
- Les refus 401/403 de l'authentification n'ont pas encore de corps problem+json avec `auth.required` / `access.denied` (non demandé en 00).
- `PutAsync` passe par un fichier temporaire supprimé à la fermeture : l'empreinte est vérifiée avant toute écriture, un objet verrouillé ne pouvant pas être retiré ensuite.
- `/health/ready` couvre PostgreSQL, RabbitMQ et S3 ; OpenSearch (Guide A11) viendra avec son premier usage.
- Fichiers non listés au plan : `Storage/StorageSetup.cs`, `Storage/S3HealthCheck.cs`, `Messaging/RabbitMqHealthConnection.cs`, `Messaging/IIntegrationEventEnvelope.cs`, `Security/NotImplementedPolicyRequirement.cs`, `Pnmt.Workers/appsettings.Development.json`.

## Avancement Task 6

**Statut : Steps 1 à 4 faits ; Step 5 non exécuté** (D8). L'atomicité de l'Outbox (D1) **n'est pas prouvée**.

Livré : `Messaging/` (attribut et classification dans `Pnmt.SharedKernel`, REV-00-101 ; enveloppe, publisher, configuration Wolverine : stockage PostgreSQL schéma `wolverine`, `AutoApplyTransactions`, Outbox durable, exchanges `pnmt.events` et `pnmt.commands`, routage par `eventName`, 5 reprises puis file de rejet) ; `Pnmt.Workers` (profils, `/health/live`) ; `OutboxAtomicityTests` (2 cas), `EnvelopeTests` (1 cas) ; DAT §6 mis à jour (version 0.3 inchangée).

Vérifié sans Docker par une sonde jetable hors dépôt (transports et persistance Wolverine désactivés, aucun conteneur) :

- l'API démarre ; `/health/live` 200 ; route en échec 500 `server.error` ; `/openapi/v1.json` 200 ; `/health/ready` 503 sans dépendances ;
- le code généré par Wolverine pour le handler de test passe le `MessageContext` du handler au publisher et l'inscrit dans l'Outbox de la transaction EF Core. C'est un indice favorable, pas une preuve d'atomicité ;
- `Pnmt.Workers` s'arrête avec un message explicite si `WORKER_PROFILE` est absent ou inconnu. Son démarrage nominal n'a pas été exécuté.

#### Précisions et points à traiter ensuite

- **Itération 01** : Wolverine ne découvre les handlers que dans l'assembly de l'hôte ; inclure les assemblies des modules (`Discovery.IncludeAssembly`) avant le premier handler métier.
- `producer` vient du nom de l'assembly de l'événement (`Pnmt.<Module>.Contracts`) ; `causationId` vient du message en cours de traitement ; `correlationId` prend un UUID v7 s'il n'y a pas d'`Activity`.
- `actorUserId` reprend le claim `sub` de Keycloak ; à confirmer quand l'identifiant utilisateur interne existera (01).
- File de rejet : file par défaut de Wolverine ; le nommage `<file>.dlq` (DAT §6) sera réglé avec les premiers consommateurs.
- **Écart au plan (REV-00-105)** : le Step 2 demande un « hôte générique » pour `Pnmt.Workers` ; l'hôte est construit par `WebApplication.CreateSlimBuilder`, un hôte web minimal étant nécessaire pour exposer `/health/live` sur 8080 (exigence du même Step). Accepté par l'orchestrateur, sans changement de code.
- Génération de code à l'exécution (mode `Dynamic`) : à garder en tête pour les images (Task 9).
- Tests S3 : l'image lue dans `PNMT_TEST_S3_IMAGE` doit exposer l'API en HTTP sur le port 9000. `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY` sont obligatoires et transmises à l'API (REV-00-102) ; aucune variable n'est encore transmise au conteneur (noms propres à l'image) : à câbler après l'essai ADR-002.

## Avancement Task 7

**Step 1 réalisé par l'orchestrateur** (pour que l'implémenteur n'ait pas à deviner) : `realisation/contract-coverage.json` généré par script depuis les sections « Contrats » des US (spécifications par domaine) et la colonne « US / exigences » du tableau de découpage de `planning/README.md`. Règle : itération prévue = **itération de la première US qui cite l'opération**. 90 opérations, toutes rattachées ; 8 opérations citées par des US de plusieurs itérations (`listDisciplines` 1/2/4, `getPublicStatistics` 4/8, `getMyProfile` 1/4, `updateInstitutionSettings` 1/3, `getManagedDocument` 2/3, `updateDocument` 2/3/5, `uploadDocumentFile` 2/8, `submitDocument` 3/5/8) : la plus petite est retenue, les itérations suivantes enrichissent l'opération.

**Statut : Steps 2 à 5 faits.** Aucune validation de cette tâche n'exige Docker.

Livré :

- `Pnmt.ArchitectureTests` : `ArchitectureFixture`, `ModuleDependencyTests`, `LayerDependencyTests`, `NamingTests`, `RuleSamples` (violations volontaires).
- `Pnmt.ContractTests` : `ApiFactory`, `RepositoryFiles`, `OpenApiContract`, `ContractOperation`, `ContractCoverage`, `CoveragePlan`, `CoverageException`, `OpenApiCoverageTests`, `PolicyRegistryTests`, `EventCatalogueTests`, `ErrorCodeCatalogueTests`.
- `Pnmt.Infrastructure.Common/Security/PublicPolicyMetadata.cs`.

#### Techniques retenues

- API démarrée sans Docker (environnement `Test`) : `DisableAllExternalWolverineTransports`, `DisableAllWolverineMessagePersistence`, `RunWolverineInSoloMode`, retrait des health checks « ready », configuration factice (hôtes `unused.invalid`). `Program.cs` n'est pas modifié.
- Contrat lu avec `Microsoft.OpenApi` 2.x + `Microsoft.OpenApi.YamlReader`. La racine du dépôt est repérée par `docs/api-reference/openapi.yaml` (un dossier `docs/` seul désignerait `realisation/`).
- Opération anonyme : `security: []` ou exigence vide `{}`.
- Les références entre projets sont aussi contrôlées dans les `.csproj` : une référence inutilisée n'apparaît pas dans l'assembly compilée, l'analyse des types ne la voit pas.
- La règle entre modules est limitée aux espaces de noms `Pnmt.*` : le type généré `JasperFx.Generated.DiscoveredEventModels` porte le même nom dans chaque module et provoquait 11 faux positifs.
- Couches `Domain` / `Application` et événements vides en 00 : les règles et les comparaisons sont prouvées sur des violations et des endpoints fictifs, propres aux projets de tests.

#### Écarts

- `PublicPolicyMetadata` ajouté au code de production (non listé dans les fichiers de la tâche) : le Step 3 règle 2 et la Sécurité §9 exigent une « métadonnée de politique publique », qui n'existait pas. Aucun endpoint ne la porte encore.
- Fichiers de tests ajoutés au-delà de la liste (un type par fichier, MA0048 ; utilitaires). `RuleSamples.cs` désactive MA0048.

#### Vérification manuelle (Step 5)

Référence temporaire `Pnmt.Catalog` → `Pnmt.Workflow`, référence seule :

```
ModuleDependencyTests.Module_project_only_references_other_modules_through_contracts(module: "Catalog") [FAIL]
Pnmt.Catalog must only reference the Contracts project of another module
échec : 1, réussite : 157, total : 158
```

Avec en plus une classe temporaire `Pnmt.Catalog.Domain.TemporaryViolation` utilisant `WorkflowModule` :

```
ModuleDependencyTests.Module_types_do_not_depend_on_another_module_internals(module: "Catalog", other: "Workflow") [FAIL]
    Pnmt.Catalog.Domain.TemporaryViolation does depend on "Pnmt.Workflow.WorkflowModule"
échec : 2, réussite : 156, total : 158
```

Référence et classe retirées ; `git diff --stat -- realisation/src/backend/src/Modules` est vide.

#### Validation

`dotnet build -c Release` : 0 avertissement, 0 erreur ; `dotnet format --verify-no-changes` : aucun écart ; `dotnet test --filter "Category!=Integration"` : 230 réussis (SharedKernel 5, Integration 28, Architecture 176, Contract 21). Commande du Step 5 : 197 réussis (Architecture 176, Contract 21).

## Avancement Task 8

Statut : Steps 1 à 6 réalisés le 2026-12-24 (non commités). Contenu produit avec l'aide de l'IA.

### Livré (`realisation/src/web/`)

- Racine : `package.json` (pnpm 10.34.10 dans `packageManager`, scripts `build`, `test`, `lint`, `format`, `format:check`, `gen:api`, `typecheck`), `pnpm-workspace.yaml`, `.npmrc`, `.nvmrc` (24), `tsconfig.base.json`, `eslint.config.js`, `.prettierrc`, `.prettierignore`, `.gitignore`, `pnpm-lock.yaml`.
- `packages/config` : configurations ESLint, Prettier et tsconfig partagées.
- `packages/api-client` : `schema.d.ts` généré et versionné, `createPnmtClient`, `ApiError`, 2 tests.
- `packages/ui` : thème Mantine PNMT, `AppShellLayout`, `errors.fr.ts` (29 codes A7), 2 tests.
- `apps/portal` (Next.js, App Router) : accueil, `/a-propos`, `/mentions-legales`, `/robots.txt` dynamique, `/api/health`, 7 tests.
- `apps/backoffice` (React + Vite) : routes `/` et 404, TanStack Query (`staleTime` 30 s, Guide B2), aucune authentification, 1 test.

### Environnement

Node 24.22.1. pnpm absent du PATH : pnpm 10.34.10 installé par `npm i --prefix <dossier temporaire de session> pnpm@10.34.10`, puis ajouté au PATH de la session (rien d'installé globalement). Corepack a été essayé puis écarté : il lit `packageManager` dans le répertoire courant et non dans la cible de `-C` ; depuis la racine du dépôt, il lance pnpm 12, qui échoue (`ERR_PNPM_BAD_PM_VERSION`). Les commandes `pnpm -C realisation/src/web ...` supposent donc un pnpm 10 installé (`npm i -g pnpm@10.34.10`), ou un lancement depuis `realisation/src/web` avec corepack.

### Versions et licences (dépendances directes, épinglées exactement)

| Paquet | Version | Licence |
|---|---|---|
| pnpm (outil) | 10.34.10 | MIT |
| next | 16.5.3 | MIT |
| react, react-dom | 19.3.1 | MIT |
| @mantine/core, @mantine/hooks | 9.9.2 | MIT |
| @tanstack/react-query | 5.108.9 | MIT |
| react-router | 8.5.5 | MIT |
| openapi-fetch | 0.17.0 | MIT |
| openapi-typescript | 7.13.0 | MIT |
| typescript | 5.9.3 | Apache-2.0 |
| vite | 8.4.6 | MIT |
| @vitejs/plugin-react | 6.4.0 | MIT |
| vitest | 5.1.2 | MIT |
| jsdom | 31.3.0 | MIT |
| @testing-library/react | 16.3.3 | MIT |
| @testing-library/dom | 10.4.2 | MIT |
| eslint, @eslint/js | 9.39.5 | MIT |
| typescript-eslint | 8.77.0 | MIT |
| eslint-plugin-react | 7.37.5 | MIT |
| eslint-plugin-jsx-a11y | 6.10.2 | MIT |
| prettier | 3.10.3 | MIT |
| @types/node | 24.19.5 | MIT |
| @types/react | 19.3.4 | MIT |
| @types/react-dom | 19.3.0 | MIT |

Inventaire transitif (`pnpm licenses list`) : MIT, Apache-2.0, BSD-2/3-Clause, 0BSD, ISC, MPL-2.0 (`axe-core`, `lightningcss`), et quatre licences **hors liste du Guide C4**, à arbitrer avant le contrôle de licences de la Task 9 :

- `BlueOak-1.0.0` : `lru-cache`, `minimatch`, `@isaacs/nonrecursive-glob-match` ;
- `Python-2.0` : `argparse` ;
- `CC-BY-4.0` : `caniuse-lite` (données, dépendance de Next.js) ;
- `CC0-1.0` : `language-subtag-registry`.

`pnpm audit --audit-level high` : `No known vulnerabilities found` (idem sans seuil).

### Validations

`install`, `gen:api`, `lint`, `format:check`, `typecheck`, `test` (12 tests : ui 2, api-client 2, portail 7, back-office 1), `build` (les deux applications) : réussies. Second `gen:api` : `schema.d.ts` identique. `install --frozen-lockfile` : réussi. Le déterminisme est à reconfirmer par `git diff` après commit (job CI). Aucun serveur démarré : `robots.txt` et `/api/health` n'ont pas été appelés en HTTP (`robots` est testé unitairement et marqué dynamique au build).

### Écarts et décisions

1. **Chemin du contrat** : le plan (Step 2) et le Guide B2 donnent `../../../../docs/...`, qui ne mène pas à `docs/` depuis `packages/api-client`. Le script utilise `../../../../../docs/api-reference/openapi.yaml`. À corriger dans le plan et le Guide.
2. **TypeScript 5.9.3** au lieu de 7.1.2 : `typescript-eslint` exige `<6.1.0` et `openapi-typescript` `^5.x`.
3. **ESLint 9.39.5** au lieu de 10.x : `eslint-plugin-react` et `eslint-plugin-jsx-a11y` ne déclarent pas la prise en charge d'ESLint 10.
4. **`sharp` non installé** (`ignoredOptionalDependencies`) : ses binaires libvips sont sous LGPL (Guide C4 : au cas par cas). `next/image` n'est pas utilisé ; à décider avant d'optimiser des images (Guide B5).
5. **`errors.fr.ts`** : codes extraits du tableau A7 par script ; le test lit directement le Guide et vérifie l'égalité des deux ensembles.
6. `lint` exécute `eslint .` à la racine (récursif par nature) au lieu de `pnpm -r`.
7. Réponse `problem+json` illisible ou sans `code` : `ApiError` avec `code` = `server.error` et le statut HTTP réel.
8. **i18n (Guide B6)** : textes regroupés dans des fichiers `messages/fr.ts`, sans `next-intl` ni `i18next` (hors périmètre de la tâche). Restent aussi hors périmètre : tests `axe`/Playwright (B7, checklist C5), React Hook Form/Zod, `If-Match` dans le client (B2), métadonnées de référencement avancées et `sitemap.xml` (B5).
9. Couleur primaire (vert, contraste prévu pour du texte blanc, non mesuré) : hypothèse, aucune charte fournie.
10. Aucune police distante. La télémétrie Next.js a été désactivée pendant les validations (`NEXT_TELEMETRY_DISABLED=1`) mais ne l'est pas par le dépôt.
11. Ajouts non listés dans le plan : `.prettierignore`, `.gitignore` local (`.next/`, `next-env.d.ts`, `*.tsbuildinfo`), `apps/portal/app/PortalShell.tsx` (composant client requis pour passer `next/link` à Mantine).

### Modifications proposées hors `realisation/src/web/` (non faites)

- Task 9 : définir `NEXT_TELEMETRY_DISABLED=1` en CI et dans les Dockerfiles ; ajouter `output: 'standalone'` (et `outputFileTracingRoot`) à `next.config.ts` ; indiquer `package_json_file: realisation/src/web/package.json` à `pnpm/action-setup` ; Node >= 24.15.
- Plan et Guide B2 : corriger le chemin du contrat.
- `CLAUDE.md` / guide de démarrage : préciser que pnpm 10 doit être installé.

### Arbitrages de l'orchestrateur sur la Task 8 (2026-12-24)

| Écart | Décision |
|---|---|
| Chemin du contrat dans `gen:api` (5 niveaux, et non 4) | Accepté ; plan Task 8 Step 2 et Guide B2 corrigés |
| TypeScript 5.9 et ESLint 9 (plugins incompatibles avec les majeures récentes) | Accepté ; montée via Dependabot quand les plugins suivront |
| `sharp` non installé (binaires libvips LGPL) | Accepté : pas d'optimisation d'images Next.js en V1 de socle ; à réexaminer si des images sont servies par le portail |
| Licences transitives BlueOak-1.0.0, Python-2.0, CC0-1.0, CC-BY-4.0 | Admises pour l'outillage transitif (Guide C4 complété) ; **validé par l'utilisateur le 2026-12-24** (point d'arrêt du groupe 3) |
| pnpm 10 requis hors corepack depuis la racine | `CLAUDE.md` complété ; à reprendre dans `local-onboarding.md` (Task 10) |
| Propositions pour la Task 9 (`output: 'standalone'`, `NEXT_TELEMETRY_DISABLED`, `pnpm/action-setup` sur le `package.json` web, Node depuis `.nvmrc`) | Intégrées au plan, Task 9 |
| Non faits (i18n bibliothèque, axe/Playwright, sitemap, `If-Match`) | Hors périmètre de la Task 8 ; itérations 01 à 04 et 09 |

## Avancement Task 9

**Statut : Steps 1 à 5 faits** (fichiers écrits, validés sans Docker) ; **Step 6 non exécuté** (D8, et aucune branche poussée). Les images ne sont pas construites et le pipeline n'a jamais tourné. Contenu produit avec l'aide de l'IA.

### Livré

- `realisation/deploy/docker/` : `api.Dockerfile`, `workers.Dockerfile`, `portal.Dockerfile`, `backoffice.Dockerfile`, `backoffice.nginx.conf`, `healthcheck/` (sonde) ; `.dockerignore` à la racine.
- `.github/workflows/` : `ci.yml`, `images.yml`, `codeql.yml` (désactivé) ; `.github/dependabot.yml` ; `.github/pull_request_template.md` (checklist C5 reprise à l'identique).
- `.github/licenses/` : `nuget-allowed-licenses.json`, `npm-allowed-licenses.json`, `check-npm-licenses.mjs`.
- `apps/portal/next.config.ts` : `output: 'standalone'`.

### Versions

Images : `dotnet/sdk:10.0.405-noble`, `dotnet/aspnet:10.0.16-noble-chiseled-extra` (API), `dotnet/aspnet:10.0.16-noble` (workers), `node:24.24.0-slim`, `nginxinc/nginx-unprivileged:1.30.6-alpine` (branche stable). `@redocly/cli` 2.99.0. Images épinglées par tag, pas par digest.

| Action | Version | SHA |
|---|---|---|
| actions/checkout | v7.0.1 | `3d3c42e5aac5ba805825da76410c181273ba90b1` |
| actions/setup-dotnet | v6.1.0 | `0f4a354dd5547a28c70b7853dbd95d5b67886e73` |
| actions/setup-node | v7.2.0 | `8fccf151e3ba8038c300f83b40c8fd1e94f9c5ce` |
| actions/cache | v6.1.0 | `55cc8345863c7cc4c66a329aec7e433d2d1c52a9` |
| actions/upload-artifact | v7.0.2 | `cf430e030ddbb5b0abf93d22962f4752f3646cd9` |
| pnpm/action-setup | v6.1.1 | `73e46992e05b19abd31f2f3c20e0e7370d762115` |
| docker/setup-buildx-action | v4.4.1 | `f87e5991a6d7451dcb8d9637bfbc97413f497069` |
| docker/login-action | v4.8.0 | `8aa5831fb8d48d8f76594c7ddde61ae58019f550` |
| docker/metadata-action | v6.2.0 | `dc802804100637a589fabce1cb79ff13a1411302` |
| docker/build-push-action | v7.4.0 | `c3c9e263c25d99ce0380d002d59b67737d91b0dc` |
| github/codeql-action (init, analyze) | v4.39.7 | `536ab0cf61cdc964bbc218ac93b5274e7c297b2c` |
| gitleaks/gitleaks-action | v3.0.0 | `e0c47f4f8be36e29cdc102c57e68cb5cbf0e8d1e` |

### Choix et écarts

- **Sonde de santé .NET** (fichiers non listés au plan) : l'image chiseled n'a ni shell ni `curl`, `aspnet:10.0` n'a pas `curl` non plus (à confirmer à la construction). `healthcheck/` est une application de quelques lignes, sans paquet, hors solution, utilisée par les images API et workers. Elle lance un processus `dotnet` toutes les 30 s.
- Variante `chiseled-extra` pour l'API : ICU requis (`InvariantGlobalization=false`).
- **gitleaks** : action officielle, sans licence (propriétaire du dépôt : compte personnel, de type `User`, vérifié par l'API publique). Job `security` : `pull-requests: read` en plus de `contents: read` ; commentaires de PR désactivés.
- **CodeQL désactivé** (`if: false`) : le dépôt répond 404 à l'API publique non authentifiée et `gh` n'est pas authentifié sur le poste ; il est donc considéré **privé** (déduction). Sans GitHub Advanced Security, décision attendue. **Mise à jour du 2026-12-24** : l'utilisateur confirme que le dépôt est **public** ; CodeQL activé (`if: false` retiré).
- **Licences** : listes dans `.github/licenses/`. `0BSD` (`tslib`) rattachée à « BSD » du Guide C4. Les 4 licences d'outillage transitif sont refusées si le paquet est une dépendance directe.
- Les workflows ciblent `main` (plan, D2), mais la branche par défaut du dépôt distant est `master` (`origin/HEAD`) ; `main`, `master` et `develop` pointent sur `f1df48a`. **À trancher** : branche par défaut (Dependabot et l'exécution planifiée l'utilisent).
- **`backend-integration` échouera en l'état**, donc le statut `ci` sera rouge : `HealthAndErrorsTests` exige `PNMT_TEST_S3_IMAGE`, `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY`, qui dépendent de l'essai ADR-002. Rien n'a été inventé ni désactivé.

### Validations exécutées (poste Windows, sans Docker)

- YAML des 3 workflows et de `dependabot.yml` analysé ; `needs`, `permissions`, `if` relus ; entrées `with` de chaque action comparées à son `action.yml` au SHA épinglé. Ne remplace pas `actionlint`.
- Licences NuGet : 202 paquets, aucune licence refusée (contre-épreuve avec la seule liste `MIT` : code 51). Licences npm : 366 paquets, aucune refusée (contre-épreuve : `GPL-3.0` et `CC0-1.0` en dépendance directe refusées).
- `dotnet list package --vulnerable` : aucune vulnérabilité ; `pnpm audit --audit-level high` : aucune.
- `dotnet format --verify-no-changes` sans écart ; `dotnet build -c Release` 0 avertissement ; tests `Category!=Integration` : 244 réussis (SharedKernel 5, Integration 28, Architecture 190, Contract 21).
- Web : `format:check`, `lint`, `typecheck`, `test` (13), `build`, `gen:api` (sans différence) réussis ; la sortie standalone contient `apps/portal/server.js`.
- Redocly : contrat valide (30 avertissements).
- Sonde : code 1 sur une URL injoignable. Workers publiés avec `WORKER_PROFILE=unknown` : arrêt avec message explicite et code non nul (hors image).
- Non exécutés : `docker build`, `actionlint`, gitleaks, pipeline sur GitHub.

## Avancement Task 10

Steps 1 et 2 (onboarding, conception « tel que réalisé ») rédigés par un implémenteur en parallèle de la Task 9 ; Steps 3 et 4 réalisés par l'orchestrateur (Step 5 : commandes rejouées hors tests d'intégration — 244 tests backend, 13 tests web, contrat valide, aucun `.env` suivi — ; `dotnet test` sans filtre différé, D8, case non cochée) : `CLAUDE.md` (commandes réellement vérifiées), statuts de `planning/README.md` et `realisation/README.md`, section CI et décisions D2/D5 du document « tel que réalisé » alignées sur les fichiers livrés, DAT §4.2 (horloge → `TimeProvider`), état constaté, limites et décision de sortie ci-dessous. Signalement par l'implémenteur d'une mention « MinIO » dans `CLAUDE.md` : vérifié inexact (déjà corrigé).

## Arbitrages de l'orchestrateur sur le groupe 2 (2026-12-24)

Écarts remontés par l'implémenteur, **acceptés** (build Release 0 avertissement et tests unitaires 5/5 rejoués par l'orchestrateur) :

| Écart | Décision |
|---|---|
| WolverineFx 6.68.4 au lieu de 7.x (7.x impose Npgsql 11, incompatible avec le fournisseur EF Core 10.0.4) | Accepté ; montée en 7.x quand Npgsql EF Core le permettra (suivi Dependabot) |
| `WolverineFx.RuntimeCompilation` ajouté (hôtes non démarrables sans lui) | Accepté ; même famille et licence (MIT) que Wolverine, pas de nouveau choix d'architecture |
| `xunit.v3.mtp-off` au lieu de `xunit.v3` (filtre `dotnet test --filter` cassé sur le SDK 10) | Accepté ; même projet xUnit v3 |
| `OpenTelemetry.Instrumentation.EntityFrameworkCore` non référencé (aucune version stable) ; traces SQL par la source `Npgsql` | Accepté ; à réévaluer quand une version stable paraîtra |
| Épinglage transitif de `System.Text.Json` et `Microsoft.Bcl.Cryptography` (versions par défaut vulnérables) | Accepté |
| DAT §19 à aligner (Wolverine 6.x, YamlReader au lieu de `Microsoft.OpenApi.Readers`) | Fait à la clôture de l'itération (Task 10, document « tel que réalisé ») |

- **Revue 2 du groupe 2** (`iteration-00-g2-revue-2.md`, verdict Conforme) : REV-00-109 (ligne périmée de la note Task 5), REV-00-110 (`DeferredProblemResult` implémente `IStatusCodeHttpResult`) et REV-00-111 (message de la fixture en anglais) corrigés par l'orchestrateur.
- **REV-00-107, emplacement des tests unitaires** (orchestrateur) : accepté dans `Pnmt.IntegrationTests/Unit/` et `Pnmt.ArchitectureTests` pour ne pas créer un 33e projet ; en contrepartie, la CI (Task 9) filtre par trait `Category` et non par nom de projet (plan amendé). Renommage ou projet `Pnmt.Infrastructure.UnitTests` à reconsidérer à l'itération 01.

### Arbitrages de l'orchestrateur sur la Task 7 (2026-12-24)

- `PublicPolicyMetadata` (production, `Infrastructure.Common/Security`) : **accepté** — exigé par `PNMT-CI-Securite.md` §9 et la règle 2 du Step 3 (opérations anonymes avec politique publique explicite) ; aucun endpoint ne le porte encore.
- Contrôle des `ProjectReference` en plus d'ArchUnitNET, règle inter-modules par assembly limitée aux espaces de noms `Pnmt.*`, repérage de la racine par `docs/api-reference/openapi.yaml`, fichiers de tests supplémentaires : **acceptés** (nécessaires pour que les règles échouent réellement).
- Plan : mention de `Microsoft.OpenApi.Readers` remplacée par `Microsoft.OpenApi.YamlReader`.

## Avancement Task 11

Essai ADR-002 préparé le 2026-12-24 (Steps 1 à 4). **L'essai n'a pas été exécuté** : aucun résultat de candidat n'est acquis. Le workflow est à lancer par l'utilisateur, puis son rapport sera versé ici et dans l'ADR-002.

### Livré

- `.github/workflows/s3-trial.yml` : `workflow_dispatch` et `pull_request` filtré sur les chemins de l'essai, matrice de 4 candidats (`fail-fast: false`), attente bornée à 60 s d'un `ListBuckets` signé renvoyant 200, mémoire et temps de démarrage (hors tirage d'image), journaux, rapports JSON en artefacts, résumé par candidat et job `compare`. `ci.yml`, compose local et tests d'intégration inchangés.
- `realisation/tools/s3-trial/` : console `S3Trial` hors solution (`AWSSDK.S3` 4.1.100.2, client configuré comme `StorageSetup`, région `us-east-1`) et `candidates.md`. Code de sortie 0 (rapport écrit), 1 (arguments), 2 (injoignable).
- Contrôles : 1 ; 2a à 2g (téléversement, lecture et SHA-256, métadonnées présentes et 404, URL présignée, suppression, multipart de 20 Mio) ; 3 (création puis relecture de l'Object Lock et du versionnement) ; 4a et 4b ; 5a à 5f (rétention appliquée, suppression de version, raccourcissement, les deux avec `BypassGovernanceRetention`, multipart verrouillé avec relecture SHA-256), chacun sur son propre objet. Chaque refus 5b à 5e est précédé d'un contrôle positif de même forme ; seul `403 AccessDenied` vaut alors `PASS`. `FAIL` : réponse S3 en échec, attente non satisfaite ou opération interdite acceptée ; `ERROR` : exception hors S3, contrôle positif en échec ou refus à analyser.

### Candidats

| Candidat | Version | Image | Licence |
|---|---|---|---|
| SeaweedFS | 4.59 | `chrislusf/seaweedfs:4.59` | Apache-2.0 |
| RustFS | 1.1.0 | `rustfs/rustfs:1.1.0` | Apache-2.0 |
| Versity S3 Gateway | v1.12.0 | `versity/versitygw:v1.12.0` | Apache-2.0 |
| Zenko CloudServer | 9.7.2 | `ghcr.io/scality/cloudserver:9.7.2` | Apache-2.0 |

### Écarts et précisions

- Action `actions/download-artifact` v8.0.2 (`9000827`), absente de `ci.yml`, nécessaire au job d'agrégation.
- Journaux du conteneur affichés aussi quand un contrôle n'est pas `PASS`, et pas seulement quand le job échoue.
- Images épinglées par tag, non par empreinte.
- CloudServer : 9.7.2 retenue, bien que GitHub désigne 9.6.12 comme « latest » (voir `candidates.md`).
- 5b active le versionnement sur le bucket standard (contrôle positif), après les contrôles 2.
- Non couvert par l'essai : réplication, comportement après redémarrage, objets de plus de 20 Mio.

### Vérifications

`dotnet build realisation/tools/s3-trial -c Release` : 0 avertissement. Workflow : YAML lu par PyYAML, scripts `run` validés par `bash -n` ; `actionlint` et `jq` absents du poste, **expressions `jq` non exécutées**. `S3Trial` : voir les vérifications de la revue 1 dans « Corrections d'alignement post-revue ». `dotnet build realisation/src/backend/Pnmt.sln -c Release` : vert.

**Arbitrage de l'orchestrateur (Task 11)** : ajout d'un déclencheur `pull_request` filtré sur `.github/workflows/s3-trial.yml` et `realisation/tools/s3-trial/**`, pour que l'essai tourne dès le push sur la branche de la PR (sinon il faudrait fusionner sur `main` avant de pouvoir le lancer) ; `actions/download-artifact` ajouté (job d'agrégation) et `timeout-minutes: 15` acceptés.

## Avancement Task 11 : résultat de l'essai

Workflow `s3-trial` exécuté en CI le 2026-12-24 (rapport transmis par l'utilisateur) ; la mention « essai non exécuté » ci-dessus est antérieure.

| Candidat | 1 Bucket | 2 Objets | 3 Bucket verrouillé | 4 Configuration | 5 WORM | Mémoire | Démarrage |
|---|---|---|---|---|---|---|---|
| SeaweedFS 4.59 | PASS | PASS | PASS | PASS | PASS | 358,8 Mio | 10 739 ms |
| RustFS 1.1.0 | PASS | PASS | PASS | PASS | PASS | 84,7 Mio | 5 398 ms |
| Versity S3 Gateway v1.12.0 | injoignable | injoignable | injoignable | injoignable | injoignable | n/d | n/d |
| Zenko CloudServer 9.7.2 | PASS | FAIL | PASS | PASS | FAIL | 695,2 Mio | 10 120 ms |

Cause rapportée pour Versity : « S3Trial non execute » (non diagnostiquée). **Décision de l'utilisateur** : RustFS 1.1.0 ; repli SeaweedFS 4.59.

## Avancement Task 12

Adoption de RustFS, le 2026-12-24.

### Livré

- `PlatformContainersFixture` : image `rustfs/rustfs:1.1.0` (surchargeable par `PNMT_TEST_S3_IMAGE`, facultative), identifiants aléatoires par exécution (`RandomNumberGenerator`) injectés dans le conteneur et transmis à l'API, attente d'une réponse HTTP (tout statut) sur le port 9000. `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY` supprimées ; `ci.yml` inchangé. `S3HealthCheck` ne fait qu'un `ListBuckets` : aucun bucket créé par la fixture.
- Compose : `minio`/`minio-init` remplacés par `s3`/`s3-init`, volume `s3-data`, `s3/init-buckets.sh` (remplace `minio/init-buckets.sh`), `.env.example` en `S3_ACCESS_KEY`/`S3_SECRET_KEY`, README.
- Documents : DAT §9.1 (ADR-002) et R12, document « tel que réalisé », onboarding ; `CLAUDE.md` (ligne `Category=Integration`, modifiée par l'orchestrateur).
- `amazon/aws-cli:2.44.8` : dernier tag de version publié sur Docker Hub au 2026-12-24 (majeure 2, non fixée par le plan).
- `appsettings.Development.json` : inchangés, ils visent déjà `http://localhost:9000`.

### Écarts et choix

- **`CLAUDE.md`** (Step 3) : l'implémenteur ne modifie pas ce fichier sur consigne d'un agent ; la ligne `Category=Integration` a été mise à jour par l'orchestrateur (« non encore exécuté localement (D8) : Docker ; S3 = RustFS (ADR-002), aucune variable requise »), à relire par l'utilisateur avant commit.
- `s3` n'a pas de healthcheck (non prévu par le plan, outils de l'image non vérifiés) : `s3-init` dépend de `service_started` et attend par `list-buckets` (30 essais, 2 s entre deux). Le critère d'acceptation « tous sains » ne peut pas être constaté pour ce service.
- Le contrôle de verrouillage vérifie `ObjectLockEnabled=Enabled` et le mode `COMPLIANCE`, sans `grep`.
- Revue 1 (`iteration-00-t12-revue-1.md`, verdict Conforme, 4 mineurs) corrigée par l'orchestrateur : REV-00-409 note alignée sur la modification de `CLAUDE.md` ; REV-00-410 commandes `--entrypoint aws` (plan Task 3, README) ; REV-00-411 ADR-002 : recette D-1 décrite en une seule puce ; REV-00-412 `timeout-minutes: 30` sur le job `backend-integration` (borne l'attente sans réponse ; préféré à un délai propre à la stratégie d'attente Testcontainers).
- Critère et tableaux historiques de la note (« Etat constate », « Limites restantes », « Validations restant à jouer ») non réécrits : ce qui concerne MinIO et les variables `PNMT_TEST_S3_*` y est remplacé par la présente section.

### Hypothèses à valider (D8 / CI)

- RustFS persiste ses données dans `/data` et démarre sans commande explicite (l'essai l'a lancé sans volume) ; droits d'écriture de l'utilisateur de l'image sur le volume nommé.
- `amazon/aws-cli:2.44.8` fournit `/bin/sh` et exécute le script ; la surcharge d'`entrypoint` suffit.
- `put-object-lock-configuration` et `get-object-lock-configuration` se comportent sur RustFS comme à l'essai (mené avec `AWSSDK.S3`, non avec l'AWS CLI) ; un bucket préexistant sans verrouillage fait échouer le script.
- L'attente HTTP de Testcontainers suffit : RustFS accepte les requêtes signées dès sa première réponse.

### Vérifications

Poste Windows, sans Docker : `dotnet build -c Release` 0 avertissement, 0 erreur ; `dotnet format --verify-no-changes` sans écart ; `dotnet test --filter "Category!=Integration"` 244 tests réussis (SharedKernel 5, Integration 28, Architecture 190, Contract 21) ; `sh -n s3/init-buckets.sh` sans erreur ; compose lu par PyYAML (`docker compose config` non joué). **Non exécutés** : tests d'intégration (preuve attendue du job `backend-integration`), compose et `init-buckets.sh` (D8).

## Corrections d'alignement post-revue

### Groupe 4 — revue 1 (`iteration-00-g4-revue-1.md`)

Points portant surtout sur la clôture rédigée par l'orchestrateur : corrigés par l'orchestrateur.

| Point | Correction |
|---|---|
| REV-00-301 | « État constaté » : bilan des revues exact (groupe 4 en cours) |
| REV-00-302 | Avancement Task 10 : Step 5 décrit comme partiel (case non cochée) |
| REV-00-303 | Critère 9 : secrets « partiellement vérifié », gitleaks non exécuté |
| REV-00-304 | `CLAUDE.md` : commande d'intégration marquée non exécutée ; commandes de licences en sous-shells depuis la racine |
| REV-00-305 | Guide C4 : outils réels (`nuget-license`, `pnpm licenses` + script) et rattachement de `0BSD` à BSD |
| REV-00-306 | `persist-credentials: false` sur les 7 `actions/checkout` |
| REV-00-307 | Identifiant du compte GitHub retiré de la note |

### Groupe 4 — revue 2 (`iteration-00-g4-revue-2.md`, verdict Conforme)

REV-00-308 (décision de sortie alignée sur l'état constaté, gitleaks ajouté aux conditions de démarrage de 01) et REV-00-309 (bilan des revues à jour) corrigés par l'orchestrateur.

### Groupe 1 — revue 1 (`realisation/docs/revues/iteration-00-g1-revue-1.md`)

Les 9 points ont été retenus. Ils portent sur des documents de pilotage et de contrat ; l'orchestrateur les a corrigés lui-même (écart de forme à la répartition des rôles : aucun code applicatif concerné).

| Point | Correction |
|---|---|
| REV-00-001 | Rétention par défaut COMPLIANCE 1 jour en local ; plan Task 3 Step 1 et Step 4, note et tableau D8 alignés |
| REV-00-002 | ADR-002 : préproduction et production sur Ceph RGW à partir de 09 ; recette D-1 sur le S3 léger ; `planning/README.md` : D-1, itération 07 (réplication multisite) et 09 (Ceph RGW, test WORM) |
| REV-00-003 | README de l'infra locale : renvoi à l'ADR-002, services `minio` présentés comme provisoires |
| REV-00-004 | Task 3 Steps 2 et 3 décochés jusqu'au passage au service `s3` ; ligne ajoutée au tableau D8 |
| REV-00-005 | Épinglage par digest de `atmoz/sftp` ajouté au tableau D8 (consultation du registre impossible sans Docker) |
| REV-00-006 | D7 et D8 ajoutés au tableau des décisions ; arrêt des conteneurs `pnmt` ajouté au tableau D8 |
| REV-00-007 | `realisation/README.md` : DAT §9, §9.1, §15.3 ajoutés aux contrats de l'itération 00 |
| REV-00-008 | DAT : risques remis dans l'ordre R10, R11, R12 ; double ligne vide supprimée |
| REV-00-010 à 013 (revue 2, mineurs) | Corrigés par l'orchestrateur après le second tour (limite de deux tours atteinte, points soumis à l'utilisateur au point d'arrêt) : statut de la Task 3 dans la note, commentaire du compose, ligne stockage de l'Architecture, procédures Ceph dans la ligne 09 du planning |
| REV-00-009 | ADR-002 : arrêt de MinIO reformulé en constat daté de l'itération ; licence et gouvernance de Ceph marquées « à confirmer » lors de l'inventaire des licences |

### Groupe 2 — revue 1 (`realisation/docs/revues/iteration-00-g2-revue-1.md`)

| Point | Correction |
|---|---|
| REV-00-101 | `IntegrationEventAttribute` et `DataClassification` déplacés dans `Pnmt.SharedKernel/Messaging/` (`Pnmt.SharedKernel.Messaging`) ; projets `Contracts` inchangés |
| REV-00-102 | Les trois variables `PNMT_TEST_S3_*` sont obligatoires (échec citant l'ADR-002) et les identifiants sont transmis à la configuration S3 de l'API ; injection dans le conteneur différée (tableau D8) |
| REV-00-103 | `traceId` replié sur `HttpContext.TraceIdentifier` sans `Activity` (`ToHttpResult` construit le problem+json à l'exécution ; `GlobalExceptionHandler`) ; tests unitaires du repli |
| REV-00-104 | CA1716 limitée à `Pnmt.SharedKernel` |
| REV-00-105 | Écart consigné (Avancement Task 6), sans changement de code |
| REV-00-106 | `EnvelopeTests` vérifie que `eventId` est un UUID version 7 (non exécuté, D8) |
| REV-00-107 | Tests unitaires sans Docker ni trait `Integration` : `Pnmt.IntegrationTests/Unit/` (statuts HTTP, problem+json, `ETag`, enveloppe, `eventVersion`, refus sans attribut) et `Pnmt.ArchitectureTests/WorkerProfilesTests.cs`. Aucun projet ni paquet ajouté |
| REV-00-108 | Exemple du Guide A6 aligné (`Result<uint>`, appel à `WithETag` retiré : la méthode n'existe pas) ; section d'arbitrage sortie de « Avancement Task 10 » |

Écart de placement (REV-00-107) : `Pnmt.SharedKernel.UnitTests` ne référence ni `Infrastructure.Common` ni `Workers`. Les tests sont donc dans les projets qui les référencent déjà, au prix d'un nom de projet moins parlant (« Integration », « Architecture »). La vérification de la version d'événement passe par `PublishAsync` avec un bus factice (`DispatchProxy`), `ParseVersion` restant privé.

Validation : `dotnet build -c Release` 0 avertissement, 0 erreur ; `dotnet format --verify-no-changes` sans écart ; `dotnet test --filter "Category!=Integration"` 39 tests réussis (SharedKernel 5, Integration 28, Architecture 6). Tests d'intégration non exécutés (D8).

### Groupe 3 — revue 1 (`realisation/docs/revues/iteration-00-g3-revue-1.md`)

| Point | Correction |
|---|---|
| REV-00-201 | Règle `Domain` en liste blanche, évaluée pour chacun des 12 modules (`SharedKernel`, `Domain` du module, BCL dont `Microsoft.CSharp`) ; échantillon `DomainUsingInfrastructureCommon` détecté, témoin conforme `DomainUsingAllowedTypes`. `Application` : règle inchangée, témoin prouvant que `Infrastructure.Common` est autorisé. Guide A1 aligné sur le DAT §4.3. `Pnmt.ArchitectureTests` : 190 tests |
| REV-00-202 | `apps/portal/test/health.test.ts` : appel de `GET()`, statut 200 et corps `{"status":"ok"}` (portail : 8 tests) |
| REV-00-203 | Setup commun `packages/config/vitest.setup.ts` (export `@pnmt/config/vitest-setup`), référencé par les deux applications ; doublons supprimés. `@pnmt/config` ajouté en `devDependencies` des applications ; `@pnmt/config` déclare les paquets nécessaires au setup (versions déjà présentes dans le monorepo, lockfile mis à jour) et un script `typecheck` pour que le fichier déplacé reste vérifié |

### Task 11 — revue 1 (`realisation/docs/revues/iteration-00-t11-revue-1.md`)

| Point | Correction |
|---|---|
| REV-00-401 | Contrôle positif avant chaque refus : 5b suppression d'une version dans le bucket standard versionné ; 5c prolongation `COMPLIANCE` d'un jour ; 5d suppression avec bypass d'une version `GOVERNANCE` ; 5e prolongation avec l'en-tête de bypass. Échec du positif : `ERROR` « controle positif en echec » ; seul `403 AccessDenied` vaut `PASS`, tout autre refus : `ERROR` « refus a analyser » |
| REV-00-402 | Contrôle 3 : relecture `GetObjectLockConfiguration` et `GetBucketVersioning` (`Enabled` exigés) |
| REV-00-403 | Disponibilité : `ListBuckets` signé renvoyant 200 (60 s), dans `S3Trial` et par son mode `wait` appelé par le workflow ; le démarrage mesuré va jusqu'à ce 200 (lancement du processus compris) |
| REV-00-404 | Contrôles 2g et 5f (20 Mio par `TransferUtility`) |
| REV-00-405 | Note et `candidates.md` alignés sur les déclencheurs réels |
| REV-00-406 | Tableau : « injoignable » (cause sous le tableau) ou « rapport manquant » ; mémoire « n/d » si le conteneur n'est plus en cours |
| REV-00-407 | `concurrency` par workflow et ref, `cancel-in-progress` sur `pull_request` |

Revue 2 (`iteration-00-t11-revue-2.md`, verdict Conforme) : REV-00-408 (Mineur) corrigé par l'orchestrateur — 5f relit l'objet verrouillé (version téléversée) et compare son SHA-256, comme 2g.

Écart (REV-00-403) : un 403 de signature ou de clé n'arrête pas l'attente avant 60 s (la ligne « Décision » exige seulement d'attendre le 200) ; la dernière erreur figure dans le message et le rapport.

Vérifications : `dotnet build realisation/tools/s3-trial -c Release` 0 avertissement ; YAML lu par PyYAML, `bash -n` sur les scripts `run` ; expressions `jq` non exécutées (`jq` absent). `S3Trial` contre un endpoint injoignable : code 2, rapport `reachable: false`. Bouchon S3 local en mémoire (hors dépôt) : conforme, tout `PASS` ; `400` ou `403` à tout sauf `ListBuckets`, ou `400` sur `PUT ?retention` et `DELETE ?versionId` : 5b à 5e en `ERROR` ; refus en `400` après positifs réussis : `ERROR` « refus a analyser » ; protection ignorée : 5b à 5e `FAIL` ; Object Lock ignoré à la création : 3 `FAIL` ; `503` pendant 5 s : attente de 5,7 s puis contrôles joués. Ces bouchons ne remplacent pas l'essai réel des candidats.

### Correction CI : SDK .NET (2026-12-24)

- **Constat** : le job `s3-trial` échoue à la restauration (`MSB4181`) avec le SDK **11.0.101** préinstallé sur le runner. `global.json` était dans `realisation/src/backend/` ; or `dotnet` le cherche à partir du répertoire courant en remontant, et toutes les commandes de CI (et de `CLAUDE.md`) sont lancées depuis la racine : `setup-dotnet` installait le SDK 10 mais le SDK le plus récent était utilisé. `ci.yml` et `codeql.yml` étaient exposés de la même façon.
- **Correction** : `global.json` déplacé à la racine du dépôt (contenu inchangé : 10.0.100, `latestFeature`) ; `global-json-file: global.json` dans `ci.yml`, `codeql.yml`, `s3-trial.yml` ; onboarding aligné. Le plan (Task 4) cite l'emplacement initial : historique, non modifié.
- **Cause réelle (corrigée ensuite)** : l'échec persistait avec le SDK 10.0.405. Il ne touche que le job `versitygw` : la variable d'environnement `VERSION` du job (`v1.12.0`) est lue par MSBuild comme la propriété `Version` (noms insensibles à la casse), valeur invalide qui fait échouer la restauration sans message. Reproduit localement (`VERSION=v1.12.0 dotnet build` : échec ; sans la variable : succès). C'est aussi la cause du « Versity injoignable » de l'essai. Correction : variable renommée `CANDIDATE_VERSION` dans `s3-trial.yml`. Le déplacement de `global.json` est conservé (il impose bien le SDK prévu).
- **Conséquence** : Versity S3 Gateway n'a donc pas été évalué. Le choix de RustFS (2026-12-24) n'est pas remis en cause ; le prochain passage du workflow donnera son résultat, versé à l'ADR-002 pour information.

### Premier passage de la CI (2026-12-24)

- **backend-integration** : 3 tests passés (`OutboxAtomicityTests` commit et rollback, `EnvelopeTests`) avec PostgreSQL et RabbitMQ réels sur le runner GitHub — **D1 prouvée** (DAT §6 mis à jour) ; 3 échecs attendus (`HealthAndErrorsTests`) : `PNMT_TEST_S3_IMAGE` non définie, en attente de l'essai ADR-002. Constat : les runners GitHub disposent de Docker, l'essai ADR-002 peut y être mené sans attendre WSL.
- **gitleaks** : 2 constats `generic-api-key` sur `CLAUDE.md` ligne 15 (commits `11f86df` et `f61312c`) : **faux positif** — le mot-clé « key » de « Keycloak » suivi de la chaîne `OCRmyPDF/Tesseract`. Ajout de `.gitleaks.toml` (règles par défaut conservées, exclusion limitée à la valeur exacte `OCRmyPDF/Tesseract`). Efficacité de l'exclusion à constater au passage suivant (gitleaks non installé sur le poste).

## Etat constate

Bilan au 2026-12-24 (orchestrateur), par critère d'acceptation du plan :

| # | Critère | État |
|---|---|---|
| 1 | Infra locale : 10 services sains, realm importé, buckets dont 2 verrouillables | **Non vérifié** (D8) ; service S3 provisoire en attendant l'essai ADR-002 |
| 2 | `dotnet build` 32 projets, 0 avertissement ; `dotnet test` vert | Build vérifié ; 244 tests hors intégration verts ; 6 tests d'intégration **verts en CI** (PR au vert le 2026-12-24 : PostgreSQL, RabbitMQ et RustFS réels), non exécutés localement (D8) |
| 3 | Les tests d'architecture échouent sur une dépendance interdite | **Prouvé** (référence temporaire `Pnmt.Catalog` → `Pnmt.Workflow`, sortie consignée en Task 7) |
| 4 | Outbox : rollback sans message, commit avec enveloppe conforme | **Prouvé** en CI le 2026-12-24 (`OutboxAtomicityTests` ×2, `EnvelopeTests`, PostgreSQL et RabbitMQ réels) |
| 5 | Tests de contrat : 90 opérations, 35 politiques, ≥ 29 événements, 29 codes d'erreur | **Vérifié** |
| 6 | Monorepo web : portail et back-office construits, client API généré et vérifié | **Vérifié** localement (13 tests, build, `gen:api` déterministe) ; vérification CI non exécutée |
| 7 | 4 images construites ; `actionlint` ; statut `ci` vert | **Non vérifié** (D8 et absence de push) |
| 8 | Onboarding suivi sans aide | **À faire** par l'utilisateur (relecture) |
| 9 | Licences autorisées, aucun secret commité | Licences **vérifiées** (contrôles NuGet et npm locaux) ; secrets : **partiellement vérifié** (`git ls-files` sans `.env`, relectures) — gitleaks non exécuté (D8) |

Livré : solution .NET (32 projets) et building blocks ; tests d'architecture et de contrat ; monorepo web ; infra locale (fichiers) ; Dockerfiles et workflows GitHub Actions ; sous-agents ; onboarding et document « tel que réalisé » (`realisation/docs/conception-technique-solution.md`). Décisions structurantes prises en cours d'itération : GitHub Actions (remplace GitLab), ADR-002 (Ceph RGW), D8.

Revues (`realisation/docs/revues/`) : groupes 1 à 3, deux tours chacun, clos sans point ouvert ; groupe 4, deux tours (revue 1 : 1 majeur, 6 mineurs ; revue 2 : conforme, 2 mineurs), tous corrigés.

## Limites restantes

- CI : verte sur la PR depuis le 2026-12-24 (adoption de RustFS, `global.json` à la racine, correction `s3-trial`) ; branche par défaut `main` ; CI cible du DAT §16 (SBOM, Trivy, Cosign, couverture publiée, lint Markdown) reportée à l'itération 09.
- `0BSD` (`tslib`) admis au titre de « BSD » dans la liste blanche npm (Guide C4).
- DAT §4.2 : projets `Pnmt.<Module>.UnitTests` créés avec le premier code métier de chaque module.
- Wolverine ne découvre que les handlers de l'assembly hôte (`Discovery.IncludeAssembly` en 01) ; 401/403 sans corps problem+json ; API et workers sur le port 8080 en local.
- Règle d'architecture `Domain` (REV-00-204) : la BCL est reconnue par le préfixe d'espace de noms `System` ; un paquet tiers publié sous `System.*` (ex. `System.Reactive`) ou un type de l'espace de noms global échapperait à la liste blanche. Parade : toute `PackageReference` ajoutée à un projet de module est revue en pull request (Guide C5) ; restreindre aux assemblies du framework partagé si le cas se présente.
- Validations Docker différées (D8) : voir le tableau « Validations restant à jouer ».
- Risque d'écart de comportement entre le S3 de développement et Ceph RGW (ADR-002) : test WORM sur Ceph prévu en itération 09.
- D-7 : accord du client sur l'usage de l'IA dans la réalisation à confirmer.

## Decision de sortie

**Décision de l'utilisateur (2026-12-24)** : itération 00 **close avec réserves**. Depuis la proposition ci-dessous, la CI est verte sur la PR (tests d'intégration sur PostgreSQL, RabbitMQ et RustFS réels ; gitleaks ; CodeQL) et l'ADR-002 est tranché (RustFS). Réserves reportées, à lever dès que WSL est libéré et au plus tard avant la première recette : infra locale Docker Compose (critère 1, dont `s3`/`s3-init`), import du realm et claims, épinglage par digest (`atmoz/sftp`, `amazon/aws-cli`), construction des images et actionlint, tests d'intégration en local ; D-7 (accord du client sur l'usage de l'IA) toujours ouvert.

**Proposition de l'orchestrateur** (historique) : itération 00 **terminée avec réserves**. Les critères 3 et 5 sont remplis ; les critères 6 et 9 sont remplis localement (CI non exécutée, gitleaks non exécuté) ; les critères 1, 2 (partie intégration : `HealthAndErrorsTests`, en attente du S3 de développement) et 7 dépendent de Docker ; le critère 4 est prouvé en CI et restent à jouer (tableau « Validations restant à jouer (D8) ») ; le critère 8 attend la relecture de l'utilisateur. Décision de clôture à prendre par l'utilisateur.

**Ce sur quoi l'itération 01 peut s'appuyer** : structure modulaire et règles d'architecture testées ; contrat OpenAPI couvert progressivement (23 opérations attendues en 01) ; registre des 35 politiques (à implémenter en remplaçant `NotImplementedPolicyRequirement`) ; `ICurrentUser` et claims alignés sur le realm corrigé ; problem+json et codes d'erreur ; publication d'événements via l'Outbox (atomicité prouvée en CI) ; client API généré côté web.

**Conditions de démarrage de l'itération 01** : (1) ~~validations D8~~ — **reportées** par l'utilisateur (clôture avec réserves) ; essai ADR-002, `HealthAndErrorsTests` et première exécution de la CI (dont gitleaks) **faits en CI** le 2026-12-24 ; (2) ~~décision sur la branche par défaut et push~~ — **levé le 2026-12-24** : l'utilisateur a défini `main` comme branche par défaut et poussé `iteration-00/socle-technique` ; pull request ouverte, CI verte ; (3) environnement de recette provisoire D-1 décidé ; (4) D-7 confirmé ; (5) plan de l'itération 01 rédigé, incluant `Discovery.IncludeAssembly` de Wolverine pour les modules et le corps problem+json des 401/403.
