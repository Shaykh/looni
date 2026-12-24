# Infrastructure locale PNMT-CI

Dépendances de développement (Docker Compose, projet `pnmt`). **Usage local uniquement** : OpenSearch sans sécurité, Keycloak en `start-dev`, mots de passe factices.

> **Stockage S3 provisoire** : les images `minio/minio` et `minio/mc` ne sont plus téléchargeables. Décision prise (ADR-002, DAT §9.1) : Ceph RGW en production, implémentation S3 légère en local, choisie après un court essai. Les services `minio` et `minio-init` de ce fichier sont provisoires et seront remplacés par `s3` et `s3-init` (variables `S3_ACCESS_KEY`, `S3_SECRET_KEY`). D'ici là, démarrer les autres services en les nommant (voir ci-dessous).

## Démarrage

```bash
cp -n .env.example .env
docker compose up -d
docker compose ps --format "table {{.Service}}\t{{.Status}}"
```

Sans MinIO :

```bash
docker compose up -d postgres rabbitmq opensearch opensearch-dashboards redis keycloak clamav mailhog sftp
```

Sous Windows sans Docker Desktop (Docker dans WSL2), depuis PowerShell, dans ce dossier :

```powershell
wsl -d Ubuntu -- docker compose ps
```

`init.sql` n'est exécuté que sur un volume PostgreSQL vide ; le realm Keycloak n'est importé que s'il n'existe pas encore.

## Services

Tous les ports sont liés à `127.0.0.1`. Identifiants dans `.env`.

| Service | Adresse | Identifiants |
|---|---|---|
| PostgreSQL (`pnmt`, `keycloak`) | `127.0.0.1:5432` | `postgres` / `POSTGRES_PASSWORD` |
| RabbitMQ (vhost `pnmt`) | AMQP `127.0.0.1:5672`, console <http://127.0.0.1:15672> | `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS` |
| MinIO | S3 <http://127.0.0.1:9000>, console <http://127.0.0.1:9001> | `MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD` |
| OpenSearch | <http://127.0.0.1:9200> | aucun |
| OpenSearch Dashboards | <http://127.0.0.1:5601> | aucun |
| Valkey (`redis`) | `127.0.0.1:6379` | aucun |
| Keycloak | <http://127.0.0.1:8081> (realm `pnmt`) | `KEYCLOAK_ADMIN` / `KEYCLOAK_ADMIN_PASSWORD` |
| ClamAV (clamd) | `127.0.0.1:3310` | aucun |
| MailHog | SMTP `127.0.0.1:1025`, console <http://127.0.0.1:8025> | aucun |
| SFTP | `sftp -P 2222 provider-dev@127.0.0.1`, dossier `deliveries` | `provider-dev` / `SFTP_DEV_PASSWORD` (sans `:`) |

Buckets créés par `minio-init` : `quarantine`, `deliveries`, `masters-staging`, `masters` et `masters-tiff` (verrouillage d'objets), `access`, `text`, `thumbs`, `supporting`, `exports`. Liste : `docker compose exec minio sh -c 'mc alias set local http://127.0.0.1:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" && mc ls local'`.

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
