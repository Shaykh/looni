# Infrastructure locale PNMT-CI

Dépendances de développement (Docker Compose, projet `pnmt`). **Usage local uniquement** : OpenSearch sans sécurité, Keycloak en `start-dev`, mots de passe factices.

> **Stockage S3** : RustFS 1.1.0 (`rustfs/rustfs:1.1.0`, Apache-2.0), retenu par l'essai ADR-002 (DAT §9.1) ; repli documenté : SeaweedFS 4.59. La production reste sur Ceph RGW. L'image se surcharge par `S3_IMAGE` (elle doit lire `RUSTFS_ACCESS_KEY` et `RUSTFS_SECRET_KEY` : un repli SeaweedFS demande d'adapter le service). Démarrage complet vérifié avec RustFS le 2026-12-30 (note de l'itération 01).
>
> Un `.env` créé avant ce changement doit remplacer `MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD` par `S3_ACCESS_KEY` / `S3_SECRET_KEY`. Les anciens conteneurs MinIO se suppriment avec `docker compose up -d --remove-orphans`.

> **Courriels** : Mailpit remplace MailHog (mêmes ports). Sur un poste déjà initialisé, `docker compose up -d --remove-orphans` supprime l'ancien conteneur ; le realm Keycloak déjà importé garde l'ancien hôte SMTP `mailhog` : le supprimer (ou la base `keycloak`) pour le réimporter, voir `docs/keycloak/README.md`.

## Démarrage

```bash
cp -n .env.example .env
docker compose up -d
docker compose ps --format "table {{.Service}}\t{{.Status}}"
```

Sous Windows sans Docker Desktop (Docker dans WSL2), depuis PowerShell, dans ce dossier :

```powershell
wsl -d Ubuntu -- docker compose ps
```

`init.sql` n'est exécuté que sur un volume PostgreSQL vide ; le realm Keycloak n'est importé que s'il n'existe pas encore.

Le realm de l'itération 01 demande `PNMT_KC_ADMIN_CLIENT_SECRET` dans `.env` (voir `.env.example`). Un Keycloak déjà initialisé garde l'ancien realm : supprimer le realm `pnmt` (ou la base `keycloak`) avant de redémarrer, voir `docs/keycloak/README.md`.

## Services

Tous les ports sont liés à `127.0.0.1`. Identifiants dans `.env`.

| Service | Adresse | Identifiants |
|---|---|---|
| PostgreSQL (`pnmt`, `keycloak`) | `127.0.0.1:5432` | `postgres` / `POSTGRES_PASSWORD` |
| RabbitMQ (vhost `pnmt`) | AMQP `127.0.0.1:5672`, console <http://127.0.0.1:15672> | `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS` |
| S3 (RustFS, service `s3`) | <http://127.0.0.1:9000> | `S3_ACCESS_KEY` / `S3_SECRET_KEY` |
| OpenSearch | <http://127.0.0.1:9200> | aucun |
| OpenSearch Dashboards | <http://127.0.0.1:5601> | aucun |
| Valkey (`redis`) | `127.0.0.1:6379` | aucun |
| Keycloak | <http://127.0.0.1:8081> (realm `pnmt`) | `KEYCLOAK_ADMIN` / `KEYCLOAK_ADMIN_PASSWORD` |
| ClamAV (clamd) | `127.0.0.1:3310` | aucun |
| Mailpit (service `mailpit`) | SMTP `127.0.0.1:1025`, console <http://127.0.0.1:8025> | aucun (sans TLS, local seulement) |
| SFTP | `sftp -P 2222 provider-dev@127.0.0.1`, dossier `deliveries` | `provider-dev` / `SFTP_DEV_PASSWORD` (sans `:`) |

Buckets créés par `s3-init` (`s3/init-buckets.sh`, idempotent) : `quarantine`, `deliveries`, `masters-staging`, `masters` et `masters-tiff` (verrouillage d'objets, rétention par défaut `COMPLIANCE` d'un jour), `access`, `text`, `thumbs`, `supporting`, `exports`. Liste : `docker compose run --rm --entrypoint aws s3-init --endpoint-url http://s3:9000 s3api list-buckets` ; verrouillage : `docker compose run --rm --entrypoint aws s3-init --endpoint-url http://s3:9000 s3api get-object-lock-configuration --bucket masters` (idem `masters-tiff`). Le service `s3` n'a pas de healthcheck : `s3-init` attend lui-même sa disponibilité et doit finir en `exited (0)` (`docker compose logs s3-init`).

La recette (images de la plateforme, HTTPS) est une composition distincte : voir [`../../docs/deployment/recette.md`](../../docs/deployment/recette.md).

## Arrêt et remise à zéro

```bash
docker compose stop        # arrêt, conteneurs conservés
docker compose down        # suppression des conteneurs, volumes conservés
docker compose down -v     # remise à zéro : supprime les volumes du projet (données perdues)
```

## Dépannage

- **Mémoire** : allouer au moins 8 Go à Docker (OpenSearch, Keycloak, ClamAV).
- **OpenSearch s'arrête (`vm.max_map_count`)** sous WSL2 : `wsl -d Ubuntu -u root -- sysctl -w vm.max_map_count=1048576` (persistant via `/etc/sysctl.conf`).
- **Conteneurs arrêtés après fermeture des terminaux** : WSL2 peut éteindre la distribution inactive ; garder un terminal WSL ouvert.
- **Mot de passe modifié dans `.env`** : PostgreSQL, RabbitMQ et Keycloak conservent l'ancien tant que leurs volumes existent.
- **Port déjà utilisé** : arrêter le service local concurrent (ex. PostgreSQL sur 5432).
