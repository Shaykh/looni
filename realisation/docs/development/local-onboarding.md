# PNMT-CI — Démarrage du poste de développement

> Public : développeur qui rejoint le projet. État : itération 01 (référentiel et identité). Rédigé avec l'aide de l'IA, à relire.
> Références : `CLAUDE.md`, `realisation/README.md`, `PNMT-CI-Guide-Conception-Technique.md`, `realisation/docs/conception-technique-solution.md`.

Sauf mention contraire, les commandes se lancent depuis la racine du dépôt.

## 0. Ce qui est vérifié et ce qui ne l'est pas

Vérifié le 2026-12-30 (Docker dans WSL2) : `docker compose up -d` de tous les services (santé, import du realm, issuer, extensions PostgreSQL, vhost RabbitMQ, buckets, connexion SFTP), courriel de Keycloak reçu dans Mailpit, construction des quatre images.

Non vérifié : l'API et les workers lancés par `dotnet run` contre ce Compose, les serveurs web en mode `dev`. L'objectif « socle lancé en moins d'une heure » n'a pas été mesuré. Signalez toute étape fausse ou manquante.

## 1. Prérequis

| Outil | Version | Remarque |
|---|---|---|
| Git | récente | Fins de ligne LF imposées par `.gitattributes` |
| Docker + Docker Compose | 8 Go de mémoire alloués | Docker Desktop ou équivalent (voir variante WSL2) |
| SDK .NET | 10 (`global.json` à la racine du dépôt : 10.0.100, `latestFeature`) | |
| Node.js | 24 LTS, au moins 24.15.0 (`realisation/src/web/.nvmrc`, `engines`) | |
| pnpm | 10 (le dépôt fixe 10.34.10) | Installation globale recommandée |

### pnpm : pourquoi corepack ne suffit pas depuis la racine

```bash
npm i -g pnpm@10.34.10
pnpm --version        # 10.x
```

Corepack lit le champ `packageManager` dans le répertoire courant, et non dans la cible de `-C`. Depuis la racine du dépôt (qui n'a pas de `package.json`), `pnpm -C realisation/src/web ...` lance donc une autre version de pnpm, qui échoue (`ERR_PNPM_BAD_PM_VERSION`). Sans installation globale, lancez les commandes depuis `realisation/src/web`.

### Variante : Docker dans WSL2 (sans Docker Desktop)

Configuration utilisée sur le poste de référence : Docker Engine dans la distribution WSL2 Ubuntu, 8 Go de mémoire. Les commandes Docker s'écrivent alors :

```powershell
wsl -d Ubuntu -- docker compose ps
```

à lancer depuis le dossier concerné, ou depuis un terminal WSL (`/mnt/c/<chemin-du-depot>`). Pour OpenSearch, `vm.max_map_count` doit être suffisant :

```powershell
wsl -d Ubuntu -u root -- sysctl -w vm.max_map_count=1048576
```

## 2. Cloner

```bash
git clone <URL-du-dépôt>   # à compléter : URL du dépôt GitHub
cd <dossier-du-dépôt>
```

## 3. Infrastructure locale

Détails : `realisation/infra/local-dev/README.md`. Usage **local uniquement** (OpenSearch sans sécurité, Keycloak en `start-dev`).

```bash
cd realisation/infra/local-dev
cp -n .env.example .env        # PowerShell : Copy-Item .env.example .env
```

Remplacez les valeurs factices si vous le souhaitez, avant le premier démarrage (PostgreSQL, RabbitMQ et Keycloak conservent l'ancien mot de passe tant que leurs volumes existent). `.env` n'est pas suivi par Git.

### Stockage S3

L'ADR-002 (DAT §9.1) retient Ceph RGW en production et **RustFS 1.1.0** en local (repli documenté : SeaweedFS 4.59). Le service `s3` écoute sur le port 9000 et `s3-init` crée les buckets. Renseignez `S3_ACCESS_KEY` et `S3_SECRET_KEY` dans `.env` (un ancien `.env` avec `MINIO_*` doit être mis à jour), puis :

```bash
docker compose up -d
docker compose ps -a
```

Arrêt : `docker compose stop` ou `docker compose down` (volumes conservés). `docker compose down -v` supprime les données locales.

### Ports et URL

Tous les ports du compose sont liés à `127.0.0.1`.

| Composant | Adresse |
|---|---|
| API | <http://localhost:8080> (`/health/live`, `/health/ready`, `/openapi/v1.json` en `Development`) |
| Workers | port 8080 (`/health/live`) : **conflit avec l'API**, voir §4 |
| Portail (Next.js) | <http://localhost:3000> (`/api/health`) |
| Back-office (Vite) | <http://localhost:5173> |
| Keycloak (realm `pnmt`) | <http://localhost:8081> |
| PostgreSQL | `127.0.0.1:5432` |
| RabbitMQ | AMQP `127.0.0.1:5672`, console <http://127.0.0.1:15672> (vhost `pnmt`) |
| OpenSearch / Dashboards | <http://127.0.0.1:9200> / <http://127.0.0.1:5601> |
| Valkey (service `redis`) | `127.0.0.1:6379` |
| S3 (RustFS) | <http://localhost:9000> |
| ClamAV | `127.0.0.1:3310` |
| Mailpit | SMTP `127.0.0.1:1025`, console <http://127.0.0.1:8025> |
| SFTP | `sftp -P 2222 provider-dev@127.0.0.1` |

## 4. Configurer et lancer l'API et les workers

Aucun secret n'est dans les `appsettings*.json`. Les valeurs suivantes sont à fournir par `dotnet user-secrets` ou par variables d'environnement (`:` remplacé par `__`), pour `Pnmt.Api` **et** `Pnmt.Workers` :

| Clé | Contenu |
|---|---|
| `ConnectionStrings:Pnmt` | Chaîne complète, mot de passe compris (`POSTGRES_PASSWORD` du `.env`) |
| `Pnmt:Messaging:Password` | `RABBITMQ_DEFAULT_PASS` du `.env` |
| `Pnmt:Storage:AccessKey`, `Pnmt:Storage:SecretKey` | `S3_ACCESS_KEY` et `S3_SECRET_KEY` du `.env`. Obligatoires au démarrage |
| `Pnmt:Identity:AdminClientSecret` | `PNMT_KC_ADMIN_CLIENT_SECRET` du `.env`. Obligatoire au démarrage de l'API, des workers et de `--bootstrap-admin` (pas de `--migrate`) |
| `Pnmt:StudentNumber:Keys:1` | Clé de 32 octets en base64. Obligatoire au démarrage de l'API seulement (voir `.env.example`) |

### Courriels (worker `background` seulement)

Un worker de profil `background` refuse de démarrer sans serveur SMTP ni adresses des interfaces ; les autres profils et l'API n'en ont pas besoin. En `Development`, `appsettings.Development.json` vise Mailpit (`127.0.0.1:1025`, console <http://127.0.0.1:8025>) : rien à saisir.

| Clé | Contenu |
|---|---|
| `Pnmt:Smtp:Host`, `Port` | Serveur SMTP (port 587 par défaut) |
| `Pnmt:Smtp:Security` | `StartTls` (défaut), `SslOnConnect`, ou `None` (refusé hors `Development` et `Test`, et avec un identifiant) |
| `Pnmt:Smtp:UserName`, `Password` | Secrets, facultatifs ensemble (variables d'environnement ou user-secrets) |
| `Pnmt:Smtp:From` | Adresse d'expédition de la plateforme |
| `Pnmt:Smtp:TimeoutSeconds` | Délai maximal d'un envoi : 15 par défaut, 30 au plus |
| `Pnmt:Notification:PortalBaseUrl`, `BackofficeBaseUrl` | Adresses publiques des interfaces, pour les liens |

Un envoi en échec est repris cinq fois (1 s, 10 s, 1 min, 5 min, 5 min) puis placé dans `pnmt.notification.send.dlq` (console RabbitMQ). Une adresse refusée définitivement par le serveur n'est pas reprise : la ligne de `notification.notification` reste `failed`.

```bash
API=realisation/src/backend/src/Pnmt.Api
dotnet user-secrets set "ConnectionStrings:Pnmt" "Host=localhost;Port=5432;Database=pnmt;Username=postgres;Password=<mot-de-passe>" --project $API
dotnet user-secrets set "Pnmt:Messaging:Password" "<mot-de-passe>" --project $API
dotnet user-secrets set "Pnmt:Storage:AccessKey" "<cle>" --project $API
dotnet user-secrets set "Pnmt:Storage:SecretKey" "<secret>" --project $API
dotnet user-secrets set "Pnmt:Identity:AdminClientSecret" "<secret>" --project $API
# Mêmes cinq commandes avec --project realisation/src/backend/src/Pnmt.Workers
# API seulement :
dotnet user-secrets set "Pnmt:StudentNumber:Keys:1" "<cle-base64>" --project $API
```

Il n'y a pas de `launchSettings.json` : **définissez l'environnement**, sans quoi ni `appsettings.Development.json` ni les user-secrets ne sont lus.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project realisation/src/backend/src/Pnmt.Api
```

Workers, dans un autre terminal (profils : `ingestion`, `ocr`, `indexing`, `background`, `ai-extraction`, séparés par des virgules). `Urls` évite le conflit sur le port 8080 (8082 est un exemple de port libre) :

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
$env:WORKER_PROFILE = 'background'
$env:Urls = 'http://localhost:8082'
dotnet run --project realisation/src/backend/src/Pnmt.Workers
```

Sous Git Bash : `ASPNETCORE_ENVIRONMENT=Development dotnet run --project ...`.

L'API et les workers ont besoin de PostgreSQL et de RabbitMQ pour démarrer. Sans le service S3, `/health/ready` de l'API devrait répondre 503 (non vérifié). Une politique `POL-xxx` d'une itération à venir refuse tout.

### Base, premier administrateur et jeu de démonstration

Trois commandes de l'API, sans serveur HTTP, avec les mêmes réglages. Avant le premier démarrage de l'API et des workers, créez les schémas :

```bash
export ASPNETCORE_ENVIRONMENT=Development
API=realisation/src/backend/src/Pnmt.Api
dotnet run --project $API -- --migrate
PNMT_BOOTSTRAP_ADMIN_EMAIL=admin@demo.example dotnet run --project $API -- --bootstrap-admin
Pnmt__Seed__Enabled=true PNMT_SEED_NATIONAL_ADMIN_PASSWORD=<mdp> PNMT_SEED_ACCOUNT_PASSWORD=<mdp> \
  dotnet run --project $API -- --seed-demo
```

`--bootstrap-admin` (facultatif) se lance avant `--seed-demo` : il est refusé s'il existe déjà un administrateur national. Mots de passe : 12 caractères au moins, hors liste refusée. Comptes créés : `realisation/docs/deployment/recette.md` §5.

## 5. Build et tests backend

```bash
dotnet build realisation/src/backend/Pnmt.sln
dotnet test  realisation/src/backend/Pnmt.sln --filter "Category!=Integration"   # sans Docker
dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes
```

### Tests d'intégration

Ils utilisent Testcontainers (PostgreSQL, RabbitMQ, RustFS, Valkey, Keycloak, Mailpit) et exigent un démon Docker accessible depuis le processus `dotnet test`. Aucune variable n'est requise : les identifiants S3 sont générés à chaque exécution. `PNMT_TEST_S3_IMAGE` (facultative) remplace l'image S3, qui doit exposer l'API en HTTP sur le port 9000 et lire `RUSTFS_ACCESS_KEY` / `RUSTFS_SECRET_KEY`.

```bash
dotnet test realisation/src/backend/Pnmt.sln --filter "Category=Integration"
```

`dotnet test` sans filtre lance aussi ces tests : ils échouent sans Docker. La campagne complète tourne en CI ; en local, filtrez : `--filter "FullyQualifiedName~IntegrationTests.Notification"`.

## 6. Web

Monorepo pnpm `realisation/src/web` : `apps/portal`, `apps/backoffice`, `packages/{api-client,ui,config}`.

```bash
pnpm -C realisation/src/web install
pnpm -C realisation/src/web gen:api                      # client généré depuis docs/api-reference/openapi.yaml
pnpm -C realisation/src/web --filter @pnmt/portal dev     # port 3000
pnpm -C realisation/src/web --filter @pnmt/backoffice dev # port 5173
pnpm -C realisation/src/web test
pnpm -C realisation/src/web lint
pnpm -C realisation/src/web format:check
pnpm -C realisation/src/web typecheck
pnpm -C realisation/src/web build
```

- `schema.d.ts` est généré et versionné : ne le modifiez pas à la main.
- Portail : l'indexation par les moteurs n'est autorisée que si `PNMT_INDEXING_ENABLED=true`.
- La télémétrie Next.js n'est pas désactivée par le dépôt : définissez `NEXT_TELEMETRY_DISABLED=1`.

### Back-office : connexion

Le back-office demande Keycloak (realm `pnmt`, client public `pnmt-backoffice`) et l'API. Il lit au démarrage `/config.json` (`apiBaseUrl`, `oidcAuthority`, `oidcClientId`) ; `apps/backoffice/public/config.json` porte les valeurs locales ci-dessus. Utilisez <http://localhost:5173> (et non `127.0.0.1`) : c'est l'adresse de retour déclarée dans le realm et l'origine CORS que l'API admet en `Development` (`Pnmt:Cors:Origins`). Un compte à rôle de gestion doit enrôler un second facteur à la première connexion.

Image de déploiement : montez le `config.json` de l'environnement sur `/usr/share/nginx/html/config.json` et donnez à la CSP les origines de l'API et de Keycloak par `PNMT_CSP_CONNECT_SRC="https://api.exemple.ci https://id.exemple.ci"`.

### Portail : connexion et « Mon compte »

Les pages publiques s'affichent sans configuration. La connexion et « Mon compte » demandent Keycloak (realm `pnmt`), l'API et les variables ci-dessous, lues à l'exécution (le build n'en a pas besoin). Copiez `apps/portal/.env.example` en `apps/portal/.env` (ignoré par Git ; `.env.local` ne l'est pas, ne l'utilisez pas).

| Variable | Contenu |
|---|---|
| `NEXTAUTH_URL` | Adresse publique du portail (`http://localhost:3000`) ; en `https://`, les cookies sont `Secure` |
| `NEXTAUTH_SECRET` | Secret de chiffrement de la session (`openssl rand -base64 32`) |
| `PNMT_KEYCLOAK_ISSUER` | Adresse publique du realm (`http://localhost:8081/realms/pnmt`) |
| `PNMT_KEYCLOAK_INTERNAL_URL` | Facultative : adresse du realm vue du serveur du portail |
| `PNMT_PORTAL_CLIENT_SECRET` | Secret du client `pnmt-portal`, généré à l'import : console Keycloak, `Clients` > `pnmt-portal` > `Credentials` |
| `PNMT_API_BASE_URL` | Adresse de l'API vue du serveur du portail (`http://localhost:8080`) |

Le portail doit être servi sur une adresse déclarée dans le client `pnmt-portal` (`http://localhost:3000` dans le realm de développement).

Contrat OpenAPI : `npx @redocly/cli lint docs/api-reference/openapi.yaml`.

## 7. Ajouter un endpoint ou un module

Suivez le Guide de conception (A1 à A14, B1 à B7) et les règles de `realisation/README.md`.

### Endpoint : le contrat d'abord

1. Vérifier ou compléter `docs/api-reference/openapi.yaml` (`operationId`, `x-policy`, `x-abac`). Aucune route sans contrat.
2. Vérifier dans `realisation/contract-coverage.json` l'itération prévue pour cet `operationId` (toute opération du contrat doit y figurer).
3. Implémenter dans le module : `operationId` comme nom de l'endpoint, `RequireAuthorization("POL-xxx")`, contrôle de portée dans le handler. Endpoint anonyme : `AllowAnonymous()` et `PublicPolicyMetadata`.
4. Définir la politique : tant qu'elle n'a pas de gestionnaire, elle refuse tout.
5. Erreurs en `problem+json` avec un code stable (Guide A7). Événement : entrée au catalogue puis `IIntegrationEventPublisher`, sans donnée personnelle.
6. Lancer `dotnet test` (contrat compris) puis `gen:api`.

`contract-coverage.json` porte `currentIteration` (1 aujourd'hui) : toute opération d'une itération inférieure ou égale doit être implémentée, sinon le test échoue.

Les handlers Wolverine des modules sont découverts : chaque hôte passe la liste des assemblies de modules à `UsePnmtMessaging`.

### Module

Les 12 modules du DAT existent. Un module de plus est une décision d'architecture : mettre d'abord à jour le DAT. Il faut ensuite un projet `Pnmt.<Module>` (`Domain/`, `Application/`, `Infrastructure/`, `Endpoints/`, classe `<Module>Module`), un projet `Pnmt.<Module>.Contracts`, leur ajout à `Pnmt.sln`, leur enregistrement dans les deux hôtes et dans la liste de `Pnmt.ArchitectureTests/ArchitectureFixture.cs`. Un module ne référence d'un autre que son projet `Contracts`.

La recette provisoire (images de la plateforme, Keycloak en production, HTTPS) s'installe à part : voir `realisation/docs/deployment/recette.md`.

## 8. Dépannage

| Symptôme | Piste |
|---|---|
| WSL2 ne répond plus, conteneurs lents | Mémoire insuffisante (constaté sur un poste à 16 Go avec d'autres charges dans WSL) : arrêter les autres charges, ne démarrer que les services utiles |
| Conteneurs arrêtés après fermeture des terminaux | WSL2 peut éteindre la distribution inactive : garder un terminal WSL ouvert |
| OpenSearch s'arrête au démarrage | `vm.max_map_count` (voir §1) |
| Port déjà utilisé | 5432 (PostgreSQL local), 8080 (API et workers), 3000, 5173 : arrêter le service concurrent ou surcharger `Urls` |
| `ERR_PNPM_BAD_PM_VERSION` | Installer pnpm 10 globalement (§1) |
| Testcontainers ne trouve pas Docker sous Windows, Docker étant dans WSL | Exposer le démon WSL ou lancer les tests d'intégration dans WSL. Solution utilisée : lancer les tests dans WSL, sur une copie du dépôt placée dans le système de fichiers Linux |
| L'API s'arrête : `ConnectionStrings:Pnmt is required` ou `Pnmt:Messaging:... are required` | Variable d'environnement de l'hôte non définie ou secrets absents (§4) |
| `PRECONDITION_FAILED` au démarrage de l'API ou du worker | Files ou échanges RabbitMQ créés par une version antérieure du code : supprimer les files `pnmt.notification.*` et l'échange `pnmt.commands` dans la console RabbitMQ, ou le volume `rabbitmq-data` |
| `WORKER_PROFILE is not set` | Définir un profil connu (§4) |

Aucune donnée réelle en local : données fictives uniquement. Ne commitez jamais de secret.
