# Iteration 00 - Groupe 1 (taches 1 a 3) - Revue 1

- **Base** : `11f86df21aa7ca7c0384cbbeb74e9173755f2c62` (travail non commité : `git diff 11f86df` + fichiers non suivis `.claude/agents/`, `realisation/`)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), revue produite avec l'aide de l'IA, à valider par l'orchestrateur et l'utilisateur
- **Date** : 2026-12-24
- **Verdict** : **Corrections requises**

## Synthèse

Les tâches 1 et 2 sont réalisées et conformes au plan : branche, note de réalisation au canevas, `realisation/README.md` (6 rubriques, 8 règles), `corrections-transverses.md`, sous-agents au contenu exact du plan. La tâche 3 est honnêtement déclarée **incomplète** : Steps 1 et 4 non cochés, service `minio` provisoire tracé, validations Docker listées comme restant à jouer (D8), aucune n'est présentée comme passée. Le compose est correct sur pièces : healthchecks partout sauf la tâche ponctuelle d'initialisation, ports sur `127.0.0.1`, secrets via `.env` avec `${VAR:?}`, realm monté en lecture seule, `init.sql` sans secret (`\getenv`). Le realm Keycloak corrigé est un JSON valide. Il couvre les claims de `PNMT-CI-Securite.md` §8 (`sub`, `resource_access.pnmt-api.roles`, `acr`, `email`, `email_verified`, `scope`), sans régression sémantique par rapport à la base. L'ADR-002 est répercuté de façon cohérente dans le DAT, l'Architecture, le Guide, CLAUDE.md et le plan.

Restent deux écarts majeurs : la rétention par défaut des buckets verrouillés diverge entre le plan amendé et la note, et l'ADR-002 contredit l'environnement de recette transitoire D-1 sans que `planning/README.md` soit répercuté. S'y ajoutent des mineurs de cohérence documentaire (README de l'infra locale périmé, cases cochées en avance, épinglage SFTP, tableaux de la note incomplets).

Limites de cette revue : aucune exécution Docker (D8). La validité du compose est jugée par analyse YAML (js-yaml) et lecture, pas par `docker compose config`. Le comportement de l'import Keycloak (création ou non des portées intégrées) est jugé sur la documentation connue de Keycloak, pas sur une instance. Les faits cités dans l'ADR-002 sur MinIO n'ont pas été vérifiés par le relecteur (voir REV-00-009).

| Gravité | Nombre |
|---|---|
| Bloquant | 0 |
| Majeur | 2 |
| Mineur | 7 |

## Points

### REV-00-001 — Rétention par défaut des buckets verrouillés : plan et note divergent

- **Gravité** : Majeur
- **Emplacement** : `planning/iteration-00-socle-technique.md:186` ; `realisation/docs/implementation-notes/iteration-00.md:89` et `:107`
- **Référence** : plan Task 3 Step 1 (service `s3-init` : `masters` avec Object Lock, « rétention par défaut compliance ») ; DAT §9 (Object Lock mode compliance) ; D7
- **Constat** : le plan amendé après l'ADR-002 exige une rétention par défaut en mode compliance sur `masters`. La note (choix et écarts) consigne l'inverse : « Rétention par défaut de 100 ans volontairement absente en local ; seul le verrouillage est activé ». Les deux textes n'ont pas été réconciliés, et le tableau « Validations restant à jouer » ne vérifie que l'activation de l'Object Lock (`2 avec Object Lock`), pas la rétention par défaut. Lors du remplacement de `minio` par `s3`, l'implémenteur ne saura pas quelle règle appliquer.
- **Correction attendue** : arbitrer et consigner une seule règle. Par exemple : rétention par défaut compliance de courte durée en local (1 jour, pour garder des objets de test supprimables), 100 ans réservés à Ceph RGW. Aligner le plan ou la note en conséquence. Ajouter au tableau D8 la vérification `s3api get-object-lock-configuration` attendant `Mode: COMPLIANCE` et la durée retenue sur `masters` (et `masters-tiff` si la règle s'y applique).
- **Vérification** : plan Task 3 Step 1 et note disent la même chose ; la ligne correspondante figure dans « Validations restant à jouer ».
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-002 — ADR-002 : recette sur Ceph RGW incompatible avec la recette transitoire D-1, planning non répercuté

- **Gravité** : Majeur
- **Emplacement** : `PNMT-CI-Architecture-Technique.md:410` et `:413` ; `planning/README.md:62`, `:64` et `:92`
- **Référence** : ADR-002 (DAT §9.1) ; dépendance D-1 du planning (recette = VM Docker Compose, itérations 01 à 08, bascule Kubernetes en 09) ; CLAUDE.md « Divergence → corriger d'abord le contrat »
- **Constat** : l'ADR-002 place la **recette** sur Ceph RGW (Rook). Or, d'après D-1, la recette des itérations 01 à 08 est une VM Docker Compose, où Ceph/Rook n'est pas prévu. L'ADR ne dit pas quel stockage S3 sert sur cette VM. Par ailleurs, l'ADR engage un « test WORM sur Ceph RGW (itération 09) » et R12 des « procédures testées (itération 09) », mais le périmètre des itérations 09 (durcissement) et 07 (réplication vers le site secondaire, désormais multisite RGW) dans `planning/README.md` n'en dit rien. Ces engagements risquent d'être perdus.
- **Correction attendue** : préciser dans l'ADR-002 le stockage de la recette transitoire D-1 (S3 de développement retenu par l'essai, avec la même réserve d'écart de comportement) et réserver Ceph RGW aux environnements Kubernetes (intégration, recette sur cluster, préproduction, production). Reporter dans `planning/README.md` le test WORM sur Ceph RGW et les procédures d'exploitation et de restauration Ceph (itération 09), ainsi que la réplication multisite RGW (itération 07). Consigner la modification dans la note de réalisation.
- **Vérification** : DAT §9.1 et `planning/README.md` (D-1, lignes 07 et 09) cohérents ; `grep -n -i "ceph\|worm" planning/README.md` renvoie les engagements.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-003 — README de l'infra locale : le blocage MinIO y figure encore comme « à arbitrer »

- **Gravité** : Mineur
- **Emplacement** : `realisation/infra/local-dev/README.md:5`, `:37`, `:46` ; `realisation/infra/local-dev/docker-compose.yml:42`
- **Référence** : D7, ADR-002 ; note, section « Arbitrages de l'orchestrateur »
- **Constat** : le README annonce « Blocage MinIO (à arbitrer) » et propose de désigner une autre image par `MINIO_IMAGE` « après accord ». Or l'arbitrage est rendu (ADR-002) et le service `minio` est provisoire, en attente de son remplacement par `s3`/`s3-init`. Le README ne renvoie ni à l'ADR-002 ni au caractère provisoire du service.
- **Correction attendue** : remplacer l'encadré par « Service `minio` provisoire et non démarrable : remplacé par `s3`/`s3-init` après l'essai de l'ADR-002 (DAT §9.1, D7) ; d'ici là, démarrer les services en les nommant ». Supprimer l'invitation à substituer une image tierce, et aligner le commentaire du compose.
- **Vérification** : `grep -n "arbitrer\|après accord" realisation/infra/local-dev/README.md` ne renvoie rien ; l'ADR-002 est cité.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-004 — Task 3 Steps 2 et 3 cochés alors que leur contenu ne suit pas le plan amendé

- **Gravité** : Mineur
- **Emplacement** : `planning/iteration-00-socle-technique.md:195` et `:199` ; `realisation/infra/local-dev/.env.example:8-9` ; `realisation/infra/local-dev/README.md:37`
- **Référence** : plan Task 3 Step 2 (variables `S3_ACCESS_KEY`, `S3_SECRET_KEY`) et Step 3 ; règle d'implémenteur « coche `- [x]` à chaque étape terminée »
- **Constat** : `.env.example` contient `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD`, et non les variables exigées par le Step 2 amendé ; le README décrit MinIO (console 9001). Les deux étapes sont pourtant cochées. Le tableau D8 mentionne bien le remplacement des variables, mais sous « Task 3 Step 1 ».
- **Correction attendue** : décocher les Steps 2 et 3 jusqu'au remplacement du service, ou ajouter une mention explicite dans le plan et dans le tableau D8 (« Steps 2 et 3 à reprendre avec le Step 1 »).
- **Vérification** : état des cases cohérent avec le contenu de `.env.example` et du README.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-005 — Image `atmoz/sftp:alpine` non épinglée

- **Gravité** : Mineur
- **Emplacement** : `realisation/infra/local-dev/docker-compose.yml:171` ; `realisation/docs/implementation-notes/iteration-00.md:67`
- **Référence** : D4 (versions exactes épinglées à l'implémentation)
- **Constat** : la note reconnaît « digest à épingler », mais l'image reste sur l'étiquette flottante `alpine`, et ce reste-à-faire n'apparaît pas dans « Validations restant à jouer ».
- **Correction attendue** : épingler par digest (`atmoz/sftp:alpine@sha256:…`) et le consigner dans la note. Si la récupération du digest exige Docker, ajouter la ligne au tableau D8.
- **Vérification** : `grep -n "atmoz/sftp" docker-compose.yml` montre un digest, ou le tableau D8 contient l'action.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-006 — Note de réalisation : tableaux incomplets

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:9-16`, `:99`, `:102-109`
- **Référence** : plan Task 1 Step 1 (canevas de la note) ; D7, D8 ; CLAUDE.md (« Toute décision ou tout écart au plan est consigné »)
- **Constat** : (a) le tableau « Décisions initiales » s'arrête à D6, alors que D7 et D8 sont désormais des décisions du plan ; on ne les trouve que dans les arbitrages. (b) L'arrêt des conteneurs `pnmt` laissés dans WSL (`docker compose -p pnmt down`, sans `-v`) est mentionné dans les arbitrages, mais absent du tableau « Validations restant à jouer », qui sert de liste de reprise.
- **Correction attendue** : ajouter D7 et D8 au tableau des décisions, avec renvoi au plan ; ajouter en tête du tableau D8 la ligne « Nettoyage des conteneurs `pnmt` résiduels dans WSL avant reprise ».
- **Vérification** : lecture des deux tableaux.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-007 — `realisation/README.md` : contrats de l'itération 00 sans l'ADR-002

- **Gravité** : Mineur
- **Emplacement** : `realisation/README.md:79`
- **Référence** : plan Task 1 Step 2 (5) ; D7 ; plan Tasks 3 et 5 (`IObjectStorage` via `AWSSDK.S3`, ADR-002)
- **Constat** : la liste des références du DAT pour l'itération 00 (§2, §4, §6, §16) reprend le plan initial. Elle omet DAT §9/§9.1 (ADR-002) et §15.3 (infra locale), sur lesquels reposent désormais les Tasks 3 et 5.
- **Correction attendue** : ajouter « DAT §9 et §9.1 (stockage objet, ADR-002), §15.3 (infra locale) ».
- **Vérification** : lecture de la section « Iteration 00 - Socle technique ».
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-008 — DAT : ordre du registre des risques et mise en forme de l'ADR-002

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Architecture-Technique.md:692-695` et `:414-415`
- **Référence** : lisibilité du DAT
- **Constat** : R12 est inséré entre R11 et R10 (ordre affiché : R9, R11, R12, R10) ; l'ADR-002 se termine par une double ligne vide avant §10.
- **Correction attendue** : trier le registre (R9, R10, R11, R12) et retirer la ligne vide en trop.
- **Vérification** : lecture du tableau §20 et de la fin du §9.1.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

### REV-00-009 — ADR-002 : faits externes cités sans source

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Architecture-Technique.md:398`, `:403-405`
- **Référence** : charte IA ASI (vérifier faits et sources avant diffusion) ; DAT §9.1
- **Constat** : l'ADR affirme sans référence que MinIO a cessé de distribuer ses binaires et images communautaires fin 2025 et archivé ses dépôts, et que Ceph est un « projet de fondation (Linux Foundation) » sous licence LGPL. Le seul appui est le constat d'indisponibilité des images fait en Task 3 (note, ligne 78). Pour un document qui fait foi et sera diffusé au client, ces faits doivent être sourcés.
- **Correction attendue** : ajouter des références datées (annonce ou dépôt archivé MinIO, page de licence de Ceph, Ceph Foundation). À défaut, reformuler en constat daté (« au 2026-12-24, images introuvables sur Docker Hub et Quay »).
- **Vérification** : chaque affirmation externe de l'ADR est sourcée ou présentée comme un constat daté.
- **Décision** : A corriger (retenu par l'orchestrateur ; corrigé, voir la note de réalisation)

## Points vérifiés sans remarque

- **Task 1** : branche `iteration-00/socle-technique` active ; `git status --short --untracked-files=all` montre les trois fichiers attendus. Note conforme au canevas : référence de base `11f86df…`, Décisions initiales, Validations attendues identiques à la section « Tests et validations » du plan, Avancement Task 1 à 10, Etat constaté, Limites, Décision de sortie. `realisation/README.md` comporte objectif, structure (avec `.github/` expliqué), références, 8 règles verbatim, section itération 00 et statut. Le retrait de `realisation/ci` du plan est tracé. `corrections-transverses.md` donne le format constat → correction → limite, sans entrée.
- **Task 2** : `ls .claude/agents` → `implementeur.md relecteur.md` ; contenu identique au plan (frontmatter, modèle, outils). La délégation à un agent généraliste pour le groupe 1 est tracée.
- **Task 3, compose (sur pièces)** : YAML valide (analyse js-yaml) ; 11 services, healthcheck sur chacun sauf `minio-init` (tâche ponctuelle, justifiée) ; tous les ports liés à `127.0.0.1` ; volumes nommés ; toutes les valeurs sensibles en `${VAR:?}` depuis `.env` ; realm monté `:ro` par le chemin `../../../docs/keycloak/realm-pnmt-dev.json` ; `start-dev --import-realm`, base `keycloak` sur `postgres` ; vhost `pnmt` ; OpenSearch en nœud unique, sécurité désactivée en local, heap 1 Go ; tags épinglés et consignés (hors SFTP, REV-00-005).
- **`postgres/init.sql`** : aucun secret, mot de passe lu par `\getenv` (psql ≥ 15, image 17) ; bases `pnmt` et `keycloak` ; extensions `pg_trgm`, `citext`, `pgcrypto` dans `pnmt`. Le caractère non éprouvé est listé en D8.
- **`minio/init-buckets.sh`** : `sh -n` sans erreur ; 10 buckets du DAT §9. Script provisoire, remplacement par `s3/init-buckets.sh` tracé en D8.
- **README de l'infra locale** : démarrage, URL des consoles, arrêt, `down -v`, dépannage (mémoire ≥ 8 Go, `vm.max_map_count`) présents (hors REV-00-003).
- **D8** : Steps 1 et 4 non cochés ; la note distingue les vérifications réussies (`docker compose config -q`, `sh -n`, avant indisponibilité de WSL) des vérifications non faites ; aucune validation Docker n'est présentée comme passée ; le tableau « Validations restant à jouer » couvre l'essai ADR-002, la santé des 10 services, l'issuer, les buckets et le WORM, les extensions, le vhost, l'import du realm et `\getenv`.
- **Realm Keycloak** : JSON valide ; comparé sémantiquement à la base, seuls `clientScopes`, `clients` (portées) et les nouveaux `defaultDefaultClientScopes` / `defaultOptionalClientScopes` changent, le reste n'étant qu'un reformatage. Portées `basic` (`sub`, `auth_time`), `profile`, `email` (`email`, `email_verified`), `roles` (`resource_access.${client_id}.roles`, audience resolve), `web-origins`, `acr`, `offline_access` présentes ; `openid` retiré des portées des clients ; `partners.*` avec `include.in.token.scope = true` (claim `scope`). Durées (5 min, 30 min, 8 h) conformes à Sécurité §8. Aucun secret ni utilisateur ; le README Keycloak est complété et la vérification réelle différée (D8).
- **Répercussion de l'ADR-002** : plus aucune mention de MinIO comme choix courant dans les documents racine, `docs/` et le plan (seuls l'historique de l'ADR et D7 la citent). DAT §2, §3, §4.2, §7, §9, §15, §17, §19, R12 ; Architecture (diagramme, composants, stack) ; Guide A14 ; CLAUDE.md ; plan (Tasks 3, 4, 5, 10 ; `AWSSDK.S3` et Testcontainers générique cohérents avec D6).
- **Secrets et données personnelles** : `realisation/infra/local-dev/.env` ignoré (`git check-ignore`), identique à `.env.example` (valeurs factices) ; `git ls-files | grep '\.env$'` vide ; aucune clé ni mot de passe réel dans les fichiers revus ; seule adresse présente : `no-reply@pnmt.local` (fictive, préexistante).
- **Encodage** : tous les fichiers modifiés ou créés sont en UTF-8 sans BOM, fins de ligne LF, conformes à `.gitattributes`.
- **Point ouvert tracé** : D-7 (accord du client sur l'usage de l'IA) figure dans les limites.
