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
| `dotnet test … --filter "FullyQualifiedName~Messaging"` : doit prouver qu'un commit écrit la ligne et délivre le message, qu'un échec ne laisse ni ligne ni message (D1), et que l'enveloppe est conforme au catalogue §3 ; puis remplacer « à prouver » au DAT §6 | Task 6 Step 5 |
| Définir `PNMT_TEST_S3_IMAGE`, `PNMT_TEST_S3_ACCESS_KEY` et `PNMT_TEST_S3_SECRET_KEY` (toutes obligatoires) après l'essai ADR-002 ; sans elles, `HealthAndErrorsTests` échoue avec un message explicite. L'injection des identifiants dans le conteneur (noms de variables propres à l'image) est à câbler après cet essai | Task 5 Step 8 |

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

_À compléter._

## Avancement Task 8

_À compléter._

## Avancement Task 9

_À compléter._

## Avancement Task 10

_À compléter._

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

## Corrections d'alignement post-revue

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

## Etat constate

_À compléter en fin d'itération._

## Limites restantes

- Validations Docker différées (D8) : voir le tableau « Validations restant à jouer ».
- Risque d'écart de comportement entre le S3 de développement et Ceph RGW (ADR-002) : test WORM sur Ceph prévu en itération 09.
- D-7 : accord du client sur l'usage de l'IA dans la réalisation à confirmer.

## Decision de sortie

_À compléter en fin d'itération._
