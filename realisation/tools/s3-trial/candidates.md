# Essai ADR-002 : candidats S3 de développement

Relevé du 2026-12-24 (lecture seule : API publiques GitHub, Docker Hub et GHCR). Essai : `.github/workflows/s3-trial.yml` (`workflow_dispatch` et `pull_request` filtré sur les chemins de l'essai). Aucune de ces commandes n'a été exécutée sur le poste (Docker indisponible, D8). Contenu préparé avec l'aide de l'IA : versions, licences et options à vérifier avant décision (charte IA ASI).

Les quatre candidats ont une image utilisable et une licence Apache-2.0 : aucun n'est écarté de la matrice. Garage reste exclu (pas d'Object Lock, ADR-002). Identifiants passés aux conteneurs : **factices** (`trialaccesskey` / `trialsecretfactice`). Les ports sont publiés sur `127.0.0.1:9000`.

## SeaweedFS

| | |
|---|---|
| Version | 4.59 (publiée le 2026-12-21) |
| Image | `chrislusf/seaweedfs:4.59` |
| Licence | Apache-2.0 |
| Dépôt | https://github.com/seaweedfs/seaweedfs |
| Démarrage | Commande par défaut de l'image (`mini -dir=/data`), port S3 8333, `AWS_ACCESS_KEY_ID` / `AWS_SECRET_ACCESS_KEY` |
| Object Lock | Aucune option de démarrage ; activé à la création du bucket |

Sources :
- https://github.com/seaweedfs/seaweedfs/releases/tag/4.59
- https://hub.docker.com/r/chrislusf/seaweedfs/tags
- https://github.com/seaweedfs/seaweedfs/wiki/Quick-Start-with-weed-mini
- https://github.com/seaweedfs/seaweedfs/wiki/S3-Object-Lock-and-Retention

## RustFS

| | |
|---|---|
| Version | 1.1.0 (publiée le 2026-12-18) |
| Image | `rustfs/rustfs:1.1.0` |
| Licence | Apache-2.0 |
| Dépôt | https://github.com/rustfs/rustfs |
| Démarrage | Commande par défaut de l'image, port S3 9000, `RUSTFS_ACCESS_KEY` / `RUSTFS_SECRET_KEY` |
| Object Lock | Aucune option de démarrage documentée trouvée ; l'essai le constate |

Sources :
- https://github.com/rustfs/rustfs/releases/tag/1.1.0
- https://hub.docker.com/r/rustfs/rustfs/tags
- https://github.com/rustfs/rustfs/blob/1.1.0/README.md
- https://github.com/rustfs/rustfs/blob/1.1.0/docker-compose-simple.yml

## Versity S3 Gateway

| | |
|---|---|
| Version | v1.12.0 (publiée le 2026-12-07) |
| Image | `versity/versitygw:v1.12.0` |
| Licence | Apache-2.0 |
| Dépôt | https://github.com/versity/versitygw |
| Démarrage | `VGW_BACKEND=posix`, `VGW_BACKEND_ARGS="--versioning-dir /data/versioning /data/s3"`, port 7070, `ROOT_ACCESS_KEY` / `ROOT_SECRET_KEY`, volumes anonymes `/data/s3` et `/data/versioning` |
| Object Lock | Option `--versioning-dir` appliquée (le versionnement, requis par l'Object Lock, n'est pas actif sans elle sur le back-end POSIX) |

Sources :
- https://github.com/versity/versitygw/releases/tag/v1.12.0
- https://hub.docker.com/r/versity/versitygw/tags
- https://github.com/versity/versitygw/wiki/Docker
- https://github.com/versity/versitygw/wiki/POSIX-versioning

## Zenko CloudServer

| | |
|---|---|
| Version | 9.7.2 (publiée le 2026-12-22). GitHub désigne 9.6.12 (2026-12-23, branche par défaut 9.6) comme « latest » ; la version la plus haute est retenue |
| Image | `ghcr.io/scality/cloudserver:9.7.2` (publiée par le workflow de release de l'éditeur ; l'image Docker Hub `zenko/cloudserver` n'est plus mise à jour : derniers tags de 2023) |
| Licence | Apache-2.0 |
| Dépôt | https://github.com/scality/cloudserver |
| Démarrage | Commande par défaut (`yarn start`), port 8000, `S3BACKEND=file`, `SCALITY_ACCESS_KEY_ID` / `SCALITY_SECRET_ACCESS_KEY` |
| Object Lock | Aucune option de démarrage documentée trouvée ; l'essai le constate |

La documentation Docker de l'éditeur porte encore sur `zenko/cloudserver` : son application à l'image GHCR est une hypothèse, à constater au premier passage.

Sources :
- https://github.com/scality/cloudserver/releases/tag/9.7.2
- https://github.com/scality/cloudserver/pkgs/container/cloudserver
- https://github.com/scality/cloudserver/blob/9.7.2/docs/DOCKER.rst
- https://github.com/scality/cloudserver/blob/9.7.2/.github/workflows/release.yaml
