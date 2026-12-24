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

## Avancement Task 4

_À compléter._

## Avancement Task 5

_À compléter._

## Avancement Task 6

_À compléter._

## Avancement Task 7

_À compléter._

## Avancement Task 8

_À compléter._

## Avancement Task 9

_À compléter._

## Avancement Task 10

_À compléter._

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

## Etat constate

_À compléter en fin d'itération._

## Limites restantes

- Validations Docker différées (D8) : voir le tableau « Validations restant à jouer ».
- Risque d'écart de comportement entre le S3 de développement et Ceph RGW (ADR-002) : test WORM sur Ceph prévu en itération 09.
- D-7 : accord du client sur l'usage de l'IA dans la réalisation à confirmer.

## Decision de sortie

_À compléter en fin d'itération._
