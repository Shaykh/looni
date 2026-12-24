# Iteration 00 - Task 11 (essai ADR-002) - Revue 1

- **Base** : `3657175361828c506979f476dc39c5674747a0d8` (travail non commité : `git diff HEAD` et fichiers non suivis `.github/workflows/s3-trial.yml`, `realisation/tools/s3-trial/{S3Trial.csproj,Program.cs,candidates.md}`)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-24. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (1 bloquant, 3 majeurs, 3 mineurs)

## Synthèse

Les Steps 1 à 4 de la Task 11 sont réalisés. Le workflow est sûr : `contents: read`, aucun `pull_request_target`, aucune expression `github.event.*`, SHA complets identiques à `ci.yml`, `persist-credentials: false`, identifiants factices, port lié à `127.0.0.1`, statut `ci` non touché. Le programme reprend fidèlement la configuration du client de `StorageSetup` et les appels de `S3ObjectStorage`. La construction des contrôles WORM est en grande partie solide : la rétention est relue avant chaque tentative, l'existence de la version est vérifiée après un refus, 404 et 501 ne valent pas refus. Les fiches candidates sont exactes (vérifiées sur les API publiques).

Un défaut empêche de se fier au résultat : un refus est reconnu au seul code HTTP 400, 403 ou 409, sans contrôle positif. Un serveur qui rejette la requête pour une raison étrangère à la rétention (en-tête ou format non pris en charge) produit donc un **faux PASS** en 5c, 5d ou 5e (REV-00-401). S'y ajoutent trois écarts majeurs : le contrôle 3 ne prouve pas que l'Object Lock est actif sur le bucket créé, l'attente de disponibilité peut provoquer de faux FAIL, et l'envoi multipart, utilisé par l'application pour les fichiers au-delà de 16 Mio, n'est pas couvert.

Validations rejouées par le relecteur (poste Windows, sans Docker ni WSL) :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/tools/s3-trial -c Release` | 0 avertissement, 0 erreur |
| `yaml.safe_load` du workflow | OK ; déclencheurs `workflow_dispatch` et `pull_request` (chemins `.github/workflows/s3-trial.yml`, `realisation/tools/s3-trial/**`) |
| `bash -n` sur les 6 scripts `run` extraits | OK |
| `grep github.event` dans le workflow | aucun résultat |
| `S3Trial` contre `http://127.0.0.1:59999` | message clair, code 2, rapport `reachable: false` écrit |
| Releases, licences (API GitHub), tags Docker Hub et manifeste GHCR `scality/cloudserver:9.7.2` | conformes à `candidates.md` |
| Tag `actions/download-artifact` v8.0.2 | commit `9000827ccba6bdab643e8b6fd33ac0654aef8333`, dernière version publiée |

Non rejoué : exécution des expressions `jq` (jq absent du poste ; relues à la main, voir points vérifiés), `actionlint`, exécution réelle du workflow (Docker).

## Points

### REV-00-401 — Un refus sans rapport avec la rétention produit un faux PASS (contrôles 5b à 5e)

- **Gravité** : Bloquant
- **Emplacement** : `realisation/tools/s3-trial/Program.cs:293-310` (`RequireRefusedAsync`), utilisé en `Program.cs:170`, `182`, `270`
- **Référence** : plan Task 11, Step 2, contrôle 5 (« doit être refusé » : refus dû à la rétention) ; DAT §9.1 (critère « Object Lock compliance ») ; consigne de revue (un faux PASS est le défaut le plus grave).
- **Constat** : toute `AmazonS3Exception` en 400, 403 ou 409 vaut refus et donc PASS, quel que soit son `ErrorCode`. Or 400 est aussi la réponse d'un serveur qui ne comprend pas la requête. Deux cas réalistes :
  - `PutObjectRetention` (5c, 5e) : avec `AWSSDK.S3` 4.x, la somme de contrôle part par défaut en `x-amz-checksum-*` ; un serveur qui exige `Content-MD5` répond `400 InvalidRequest`. Même résultat si le serveur ne sait pas lire le format de `RetainUntilDate`. Dans les deux cas, le contrôle passe en PASS sans que la protection soit prouvée.
  - `DeleteObject` avec `x-amz-bypass-governance-retention` (5d) : un serveur qui ne prend pas cet en-tête en charge et répond 400 passe aussi en PASS.

  Les vérifications faites après le refus (`after >= before`, version toujours présente) montrent que l'objet n'a pas bougé. Elles ne montrent pas que c'est la rétention qui l'a protégé. Le tableau `compare` affiche alors « 5 WORM : PASS ».
- **Correction attendue** :
  1. Ajouter des contrôles positifs, avec la même forme de requête, qui doivent être **acceptés**. Prolonger la rétention (`PutObjectRetention` COMPLIANCE à `before + 1 jour`) prouve que la requête de 5c et 5e est comprise. Supprimer une version dans un bucket versionné sans verrou (`PutBucketVersioning` Enabled sur le bucket standard) prouve que la suppression de 5b l'est. Une version en mode GOVERNANCE supprimée avec `BypassGovernanceRetention` prouve que l'en-tête de 5d est compris. Si le contrôle positif échoue, le contrôle négatif associé passe en ERROR (non concluant), pas en PASS.
  2. Classer en PASS le seul refus attendu (`403 AccessDenied`, réponse documentée d'AWS dans ces cas). Tout autre code de refus (400, 409, ou un autre `ErrorCode`) passe en ERROR « refus à analyser », avec son message.
- **Vérification** : avec un bouchon HTTP qui répond `400 InvalidRequest` à `PUT ?retention` et `DELETE ?versionId`, les contrôles 5b à 5e doivent ressortir en ERROR ou FAIL, jamais en PASS. Le rapport doit contenir les contrôles positifs.
- **Décision** : A corriger — retenu : contrôles positifs de même forme (prolonger la rétention, supprimer une version dans un bucket versionné non verrouillé, contourner une rétention GOVERNANCE) ; seul `403 AccessDenied` après un contrôle positif réussi vaut PASS, tout autre refus = ERROR « refus à analyser »

### REV-00-402 — Le contrôle 3 ne prouve pas que l'Object Lock est actif sur le bucket créé

- **Gravité** : Majeur
- **Emplacement** : `realisation/tools/s3-trial/Program.cs:118-122`
- **Référence** : plan Task 11, Step 2, contrôle 3 ; DAT §9.1 (« prenant en charge la création de bucket avec Object Lock »).
- **Constat** : le contrôle se contente d'appeler `PutBucket` avec `ObjectLockEnabledForBucket = true`. Un serveur qui ignore l'en-tête `x-amz-bucket-object-lock-enabled` crée un bucket ordinaire et obtient PASS. Ensuite, 4a peut aussi réussir sur un serveur qui active l'Object Lock sur un bucket existant, ou qui stocke la configuration sans l'appliquer. Les groupes 3 et 4 peuvent donc afficher PASS alors que la création d'un bucket verrouillé, critère explicite de l'ADR, n'est pas prouvée.
- **Correction attendue** : dans le contrôle 3, juste après la création et avant 4a, relire `GetObjectLockConfiguration` et exiger `ObjectLockEnabled = Enabled`. Relire aussi `GetBucketVersioning` et exiger `Enabled`. En cas d'écart, FAIL avec les valeurs lues.
- **Vérification** : avec un bouchon qui accepte `PUT /bucket` et répond 404 `ObjectLockConfigurationNotFoundError` à `GET ?object-lock`, le contrôle 3 doit ressortir en FAIL.
- **Décision** : A corriger

### REV-00-403 — Attente de disponibilité non authentifiée : risque de faux FAIL

- **Gravité** : Majeur
- **Emplacement** : `.github/workflows/s3-trial.yml:100-108` ; `realisation/tools/s3-trial/Program.cs:33-49`
- **Référence** : plan Task 11, Step 3 (« attente de disponibilité bornée (60 s) ») ; consigne de revue (serveur qui répond avant d'être prêt).
- **Constat** : la boucle considère le candidat disponible dès la première réponse HTTP hors 5xx, typiquement un `403` anonyme. Or plusieurs candidats sont faits de plusieurs processus. CloudServer lance `yarn start`, c'est-à-dire `start_mdserver`, `start_dataserver` et `start_s3server` en parallèle (`package.json` 9.7.2). SeaweedFS `mini` lance master, volume, filer et S3 dans un même processus. La passerelle S3 peut donc refuser une requête anonyme avant que les métadonnées soient prêtes. Ensuite, `S3Trial` traite tout `AmazonS3Exception` de `ListBuckets` comme « joignable », 503 compris, et enchaîne les contrôles : le contrôle 1 risque un faux FAIL. Le temps de démarrage mesuré est alors aussi sous-estimé.
- **Correction attendue** : définir la disponibilité comme un `ListBuckets` **signé** qui renvoie 200. Le plus simple : dans `S3Trial`, répéter `ListBuckets` jusqu'à un succès dans un budget de 60 s. Un 5xx ou une erreur réseau relance une tentative. Un 403 de signature ou de clé arrête avec un message explicite (identifiants mal transmis au conteneur). Faire écrire le délai obtenu par le programme dans le rapport ; à défaut, faire porter la boucle du workflow sur ce même critère. Le temps de démarrage du tableau doit correspondre à cette disponibilité réelle.
- **Vérification** : relecture de la boucle. Avec un bouchon qui renvoie 503 pendant 5 s puis 200, le contrôle 1 doit passer et le délai mesuré doit être d'environ 5 s.
- **Décision** : A corriger — attendre un `ListBuckets` signé renvoyant 200 (workflow et S3Trial)

### REV-00-404 — L'envoi multipart de `TransferUtility` n'est pas couvert

- **Gravité** : Majeur
- **Emplacement** : `realisation/tools/s3-trial/Program.cs:54` (objet de 1 Mio), `Program.cs:218-232` ; `realisation/docs/implementation-notes/iteration-00.md:498`
- **Référence** : plan Task 11, Step 2 (« téléversement par `TransferUtility` (comme `S3ObjectStorage.PutAsync`) ») ; DAT §9.1 (« l'API S3 utilisée par l'application », « compatibilité `AWSSDK.S3` ») ; DAT §10 (fichiers jusqu'à 5 Go).
- **Constat** : `TransferUtility` bascule en multipart (`CreateMultipartUpload`, `UploadPart`, `CompleteMultipartUpload`) au-delà de 16 Mio. Les mémoires et thèses numérisés dépassent couramment ce seuil : c'est le chemin qu'emprunte réellement `PutAsync`. C'est aussi le point le plus fragile des serveurs compatibles S3, entre sommes de contrôle par partie du SDK 4.x et écriture multipart dans un bucket verrouillé. La note consigne l'exclusion, mais elle n'a pas été arbitrée (l'arbitrage de l'orchestrateur n'en parle pas), et l'essai peut désigner un candidat qui casse l'ingestion.
- **Correction attendue** : ajouter un contrôle 2g : objet d'environ 20 Mio envoyé par `TransferUtility` dans le bucket standard, puis relu avec comparaison du SHA-256. Ajouter aussi un contrôle 5f : même envoi dans le bucket verrouillé, avec vérification de la rétention `COMPLIANCE`. Mettre à jour la ligne « Non couvert » de la note. À défaut, faire arbitrer explicitement l'exclusion par l'orchestrateur, dans la note.
- **Vérification** : le rapport contient 2g et 5f ; `compare` les intègre aux groupes 2 et 5.
- **Décision** : A corriger — retenu : contrôles 2g (≈ 20 Mio, bucket standard, multipart) et 5f (multipart dans le bucket verrouillé, rétention appliquée)

### REV-00-405 — Note et fiche non alignées sur le déclencheur `pull_request`

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:479` ; `realisation/tools/s3-trial/candidates.md:3`
- **Référence** : CLAUDE.md (décision consignée dans la même tâche) ; arbitrage de l'orchestrateur (Task 11).
- **Constat** : « Livré » écrit encore « `workflow_dispatch` seul », et `candidates.md` « (lancement manuel) ». L'arbitrage qui suit, le plan amendé et le workflow ont pourtant ajouté `pull_request` filtré sur les chemins.
- **Correction attendue** : corriger les deux mentions (« `workflow_dispatch` et `pull_request` filtré sur les chemins de l'essai »).
- **Vérification** : `grep -n "workflow_dispatch\` seul\|lancement manuel"` ne renvoie plus rien.
- **Décision** : A corriger

### REV-00-406 — Tableau comparatif muet sur un candidat injoignable ; mémoire trompeuse si le conteneur s'est arrêté

- **Gravité** : Mineur
- **Emplacement** : `.github/workflows/s3-trial.yml:185-188` ; `.github/workflows/s3-trial.yml:119`
- **Référence** : plan Task 11, Step 3 (tableau comparatif) ; DAT §9.1 (critère « moins de 1 Go de mémoire »).
- **Constat** : un rapport `reachable: false` affiche « - » dans les cinq groupes, comme un contrôle non joué, sans dire que le candidat était injoignable ni pourquoi (`.error`). Par ailleurs, `docker stats --no-stream` sur un conteneur arrêté renvoie `0B`, ce qui s'afficherait comme une mémoire de 0 et pourrait passer pour un candidat conforme au critère de 1 Go.
- **Correction attendue** : dans `compare`, si `.reachable` est faux, afficher `injoignable` (ou `.error` tronqué) dans les colonnes de contrôle. Avant `docker stats`, vérifier `docker inspect -f '{{.State.Running}}' s3` et écrire `arrêté` au lieu d'une mesure.
- **Vérification** : relecture ; un rapport simulé `reachable: false` produit une ligne explicite.
- **Décision** : A corriger

### REV-00-407 — Pas de groupe de concurrence sur le déclencheur `pull_request`

- **Gravité** : Mineur
- **Emplacement** : `.github/workflows/s3-trial.yml:7-12`
- **Référence** : Guide de conception (sobriété de la CI) ; amendement `pull_request` de la Task 11.
- **Constat** : chaque push sur la branche qui touche l'essai lance 4 conteneurs et 5 jobs, et une exécution périmée continue en parallèle de la nouvelle.
- **Correction attendue** : ajouter `concurrency: { group: s3-trial-${{ github.ref }}, cancel-in-progress: true }`. Cette expression au niveau du workflow, hors `run`, ne pose pas de problème d'injection.
- **Vérification** : relecture YAML.
- **Décision** : A corriger

## Points vérifiés sans remarque

- **Plan** : Steps 1 à 4 cochés et réalisés ; tâche, amendement et arbitrage consignés dans le plan et la note ; écarts (action `download-artifact`, journaux quand un contrôle n'est pas PASS, images épinglées par tag, CloudServer 9.7.2) déclarés.
- **Sécurité du workflow** : `permissions: contents: read` au niveau du workflow ; pas de `pull_request_target` ; aucune expression `${{ }}` dans un `run` (valeurs de matrice passées par `env`) ; `actions/checkout`, `setup-dotnet` et `upload-artifact` avec les SHA exacts de `ci.yml` ; `download-artifact` v8.0.2 épinglé par son SHA complet, vérifié ; `persist-credentials: false` ; identifiants factices et de faible entropie, sans secret GitHub ; port publié sur `127.0.0.1` seulement ; noms de jobs (`trial (…)`, `compare`) distincts du statut requis `ci`.
- **Fidélité à l'application** : même version `AWSSDK.S3` (4.1.100.2) que `Directory.Packages.props` ; client identique à `StorageSetup` (`ServiceURL`, `AuthenticationRegion = us-east-1`, `ForcePathStyle = true`, comportement par défaut du SDK 4.x pour les sommes de contrôle) ; `TransferUtilityUploadRequest` identique à `PutAsync` (flux, `AutoCloseStream = false`) ; `GetObject`, `GetObjectMetadata` avec 404, `GetPreSignedURL` avec choix du protocole selon le schéma, `DeleteObject` sans version : mêmes appels que `S3ObjectStorage`.
- **Contrôles WORM, construction** : chaque tentative porte sur son propre objet ; la rétention `COMPLIANCE` future est relue avant chaque tentative, donc un prérequis manquant (pas de version, pas de rétention par défaut) donne FAIL et jamais PASS ; une opération acceptée donne FAIL ; 404 et 501 donnent ERROR (non concluant) ; la version est relue après le refus de suppression et la rétention après le refus de raccourcissement. Seule faiblesse : l'interprétation des refus (REV-00-401).
- **Statuts et codes de sortie** : PASS, FAIL (S3 ou attente) et ERROR (autre exception, délai de 60 s) ; code 0 même avec des contrôles en échec, 1 pour des arguments invalides, 2 si le candidat est injoignable (rejoué) ; rapport écrit dans les deux derniers cas, en camelCase (`group`, `id`, `name`, `status`, `message`), clés que lisent les expressions `jq`.
- **Scripts et jq (relus)** : `case` et tableaux `options` corrects ; `-v /data/s3 -v /data/versioning` sont bien des volumes anonymes ; `curl -w` renvoie `000` en cas d'échec (cas traité avant la comparaison numérique) ; `date +%s%3N` existe sous GNU ; `|| true` couvre bien tout le pipeline `docker stats` malgré `pipefail` ; rapport de repli si `S3Trial` n'a pas tourné ; `def cell` (`gsub` avec échappements valides, `.[0:300]`) ; `all(.checks[]; …)` combiné à `.reachable` ; `any(f)` sur un tableau ; agrégation par groupe FAIL > ERROR > PASS, sans faux PASS ; `compare` en `if: always()` qui tolère un rapport absent ; `merge-multiple` cohérent avec des fichiers `<candidat>.json`.
- **Fiches candidates** : versions et dates (SeaweedFS 4.59 du 2026-12-21, RustFS 1.1.0 du 2026-12-18, versitygw v1.12.0 du 2026-12-07, CloudServer 9.7.2 du 2026-12-22, 9.6.12 « latest » du 2026-12-23) ; licences Apache-2.0 selon l'API GitHub ; tags présents sur Docker Hub et GHCR. Options de démarrage confirmées dans les sources : SeaweedFS `CMD ["mini","-dir=/data"]` et `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY` ; RustFS `RUSTFS_ACCESS_KEY`/`RUSTFS_SECRET_KEY`, port 9000 ; versitygw `ROOT_ACCESS_KEY`/`ROOT_SECRET_KEY` (alias acceptés), port `:7070`, `VGW_BACKEND_ARGS` découpé par l'entrypoint, `--versioning-dir` documenté ; CloudServer `SCALITY_ACCESS_KEY_ID`/`SCALITY_SECRET_ACCESS_KEY` lus par `lib/Config.js` avec `S3BACKEND=file`, port 8000. L'hypothèse sur l'image GHCR est signalée.
- **Données et secrets** : aucune donnée personnelle ; aucun secret ; mention de l'aide de l'IA dans `candidates.md`.

Hors périmètre : l'échec du job `backend-integration` (`PNMT_TEST_S3_IMAGE is not set`, `PlatformContainersFixture.cs:61`) relève de la variable que l'essai doit permettre de fixer ; il n'est pas traité par la Task 11 et reste à suivre dans la note.
