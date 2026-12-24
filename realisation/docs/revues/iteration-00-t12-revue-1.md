# Iteration 00 - Task 12 - Revue 1

- **Base** : HEAD (`5c6d141`), travail non commité : `git diff HEAD` (fixture, compose, `.env.example`, README local-dev, DAT §9.1/R12, document « tel que réalisé », onboarding, note, plan, `CLAUDE.md`), suppression de `realisation/infra/local-dev/minio/init-buckets.sh`, fichier non suivi `realisation/infra/local-dev/s3/init-buckets.sh`
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-24. Revue (tour 1) produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (4 points mineurs, aucun bloquant ni majeur)

## Synthèse

Les quatre étapes de la Task 12 sont réalisées comme le plan les décrit. La fixture lance RustFS avec des identifiants aléatoires, qu'elle transmet au conteneur et à l'API. Elle ne demande plus aucune variable et attend une réponse HTTP, quel que soit son statut. Le compose remplace `minio`/`minio-init` par `s3`/`s3-init` comme prévu. Le script `init-buckets.sh` est correct en sh POSIX, idempotent, avec une attente bornée. Il crée les 10 buckets du DAT §9, verrouille `masters` et `masters-tiff` (`COMPLIANCE`, 1 jour) et échoue si l'un des deux préexiste sans verrouillage. La documentation est cohérente. Plus aucun fichier actif ne mentionne MinIO, sauf comme historique ou comme consigne de migration. Aucun secret.

Les quatre points restants sont mineurs. Ils portent sur la traçabilité : la note contredit l'état de `CLAUDE.md`, et la commande de vérification de la Task 3 ne fonctionne plus avec ce compose. Un point porte sur la lisibilité de l'ADR-002, un autre sur la robustesse : l'attente Testcontainers n'a pas de délai maximal.

Validations rejouées par le relecteur (poste Windows, sans Docker) :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | 0 avertissement, 0 erreur |
| `dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes` | code de sortie 0 |
| `dotnet test realisation/src/backend/Pnmt.sln --filter "Category!=Integration"` | 244 réussis (SharedKernel 5, Integration 28, Contract 21, Architecture 190), 0 échec |
| `sh -n` et `dash -n` sur `s3/init-buckets.sh` | OK ; fichier ASCII, fins de ligne LF |
| API Testcontainers 4.17.0 (documentation XML du paquet) | `ForPort`, `ForPath`, `ForStatusCodeMatching(Predicate<HttpStatusCode>)`, `IWaitStrategy.WithTimeout` présents |

Non rejoués (Docker absent, D8) : tests d'intégration, `docker compose config`/`up`, exécution d'`init-buckets.sh`. La preuve viendra du job `backend-integration` et de l'infra locale. Les hypothèses correspondantes sont consignées dans la note.

Information pour l'utilisateur (aucun fichier suivi en cause) : le `.env` local, non suivi et ignoré par `.gitignore:11`, contient encore `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD`. Tant qu'il n'est pas mis à jour comme l'indique le README, `docker compose up` échouera sur `${S3_ACCESS_KEY:?}`.

## Points

### REV-00-409 — Note de réalisation : « `CLAUDE.md` non modifié » alors qu'il l'est

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:534` (et `:528`)
- **Référence** : CLAUDE.md, « Façon de travailler » (tout écart est consigné dans la note, dans la même tâche) ; plan, Task 12 Step 3.
- **Constat** : la section « Écarts et choix » déclare `CLAUDE.md` non modifié et demande que l'orchestrateur ou l'utilisateur le modifie. Or le diff montre la ligne `Category=Integration` déjà modifiée, conformément au Step 3 : « NON ENCORE EXÉCUTÉ localement (D8) : Docker ; S3 = RustFS (ADR-002), aucune variable requise ». La note ne correspond plus aux fichiers, et la ligne « Documents » (`:528`) ne cite pas `CLAUDE.md`.
- **Correction attendue** : remplacer l'écart par un constat : « `CLAUDE.md` (ligne `Category=Integration`) modifié par l'orchestrateur, l'implémenteur ne modifiant pas ce fichier ». Ajouter `CLAUDE.md` à la liste « Documents ».
- **Vérification** : relecture de la note, cohérente avec `git diff HEAD -- CLAUDE.md`.
- **Décision** : A corriger — corrigé par l'orchestrateur

### REV-00-410 — Plan Task 3 : la commande de contrôle des buckets ne fonctionne plus avec `s3-init`

- **Gravité** : Mineur
- **Emplacement** : `planning/iteration-00-socle-technique.md:209` ; `realisation/infra/local-dev/docker-compose.yml:64`
- **Référence** : plan, Task 3 « Expected » (validation D8 restant à jouer) ; README local-dev (commande de liste).
- **Constat** : `s3-init` remplace son point d'entrée par `["/bin/sh", "/init-buckets.sh"]`. La commande du plan, `docker compose run --rm s3-init aws --endpoint-url http://s3:9000 s3api list-buckets`, exécute donc le script en lui passant des arguments qu'il ignore. Elle n'appelle pas `aws` directement, et le contrôle `get-object-lock-configuration` attendu n'a pas de forme exécutable. Le README donne la bonne forme (`--entrypoint aws`), mais le plan, qui sert de liste de validations pour D8, reste faux.
- **Correction attendue** : dans le plan, Task 3 « Expected », utiliser `docker compose run --rm --entrypoint aws s3-init --endpoint-url http://s3:9000 s3api list-buckets`, et la même forme pour `get-object-lock-configuration --bucket masters` (et `masters-tiff`). À défaut, consigner l'écart dans la note. Ajouter la commande `get-object-lock-configuration` au README local-dev.
- **Vérification** : relecture du plan et du README ; exécution à l'infra locale (D8).
- **Décision** : A corriger — corrigé par l'orchestrateur

### REV-00-411 — ADR-002 : recette transitoire D-1 décrite dans deux puces

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Architecture-Technique.md:411-412`
- **Référence** : plan, Task 12 Step 3 (ADR-002 : choix RustFS) ; Guide (lisibilité des documents qui font foi).
- **Constat** : la puce « Recette transitoire D-1 » renvoie à « même implémentation S3 légère que le poste de développement ». La puce suivante, réécrite, s'intitule désormais « Poste de développement, tests d'intégration **et recette transitoire D-1** : RustFS 1.1.0 ». La recette est donc décrite deux fois, en des termes différents.
- **Correction attendue** : soit fusionner les deux puces, soit ramener la seconde à « Poste de développement et tests d'intégration ». Dans les deux cas, garder dans la première la bascule sur Ceph RGW à l'itération 09 et y nommer RustFS.
- **Vérification** : relecture du DAT §9.1.
- **Décision** : A corriger — corrigé par l'orchestrateur

### REV-00-412 — Fixture : attente HTTP sans délai maximal

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Fixtures/PlatformContainersFixture.cs:47-48` ; `.github/workflows/ci.yml` (job `backend-integration`, sans `timeout-minutes`)
- **Référence** : plan, Task 12 Step 1 (attente HTTP) ; risque « Ressources du poste insuffisantes (Testcontainers) » du plan.
- **Constat** : la stratégie `UntilHttpRequestIsSucceeded` n'a ni `WithTimeout` ni `WithRetries`. Si le conteneur reste en marche sans jamais répondre en HTTP sur le port 9000, la fixture attend sans fin. C'est le cas d'une image surchargée par `PNMT_TEST_S3_IMAGE` qui écoute sur un autre port, ou d'un RustFS bloqué au démarrage. Le mode par défaut, `Running`, ne couvre que l'arrêt du conteneur. Le job `backend-integration` n'a pas de `timeout-minutes` : il tournerait jusqu'à 6 h. Le comportement est identique à celui de l'attente TCP précédente : ce n'est pas une régression, mais le cas est plus probable avec une attente HTTP.
- **Correction attendue** : passer un modificateur borné, par exemple `UntilHttpRequestIsSucceeded(request => ..., wait => wait.WithTimeout(TimeSpan.FromMinutes(2)))`. À défaut, consigner le choix dans la note.
- **Vérification** : `dotnet build -c Release` sans avertissement ; relecture du code.
- **Décision** : A corriger — corrigé par l'orchestrateur

## Points vérifiés sans remarque

**Plan (Task 12)**
- Les Steps 1 à 4 sont cochés et le livrable correspond à chaque puce. Les `appsettings.Development.json` (Api, Workers) visent déjà `http://localhost:9000` : leur absence de modification est justifiée et consignée.
- Le tableau de l'essai est identique dans le plan, la note et le DAT, et conforme au rapport du workflow `s3-trial`. La décision de l'utilisateur (RustFS 1.1.0, repli SeaweedFS 4.59, production sur Ceph RGW) est retranscrite sans écart.

**Fixture (`PlatformContainersFixture`)**
- Image : constante `rustfs/rustfs:1.1.0`, surchargeable par `PNMT_TEST_S3_IMAGE` (vide ou blanc → image par défaut).
- Identifiants : `RandomNumberGenerator.GetHexString(20/40)` par instance de fixture. Ils sont injectés par `WithEnvironment("RUSTFS_ACCESS_KEY"/"RUSTFS_SECRET_KEY")`, avec les mêmes noms que dans `s3-trial.yml:81`, essai réussi. Les mêmes valeurs alimentent `Pnmt:Storage:AccessKey`/`SecretKey`.
- `GetRequired` et les deux variables d'identifiants sont supprimés. Plus aucune référence à `PNMT_TEST_S3_ACCESS_KEY`/`SECRET_KEY` dans les fichiers actifs, `ci.yml` compris.
- Attente : `ForPort(9000).ForPath("/").ForStatusCodeMatching(_ => true)`. Testcontainers ne retourne qu'après une réponse HTTP reçue, car une connexion refusée compte comme un échec et la sonde est rejouée. Tout statut est accepté, y compris le refus d'une requête non signée.
- `S3HealthCheck` ne fait qu'un `ListBuckets` : aucun bucket n'est nécessaire, et la fixture n'en crée pas (conforme au Step 1).
- Héritage de `MessagingContainersFixture` inchangé ; `DisposeAsync` est conservé. Seul `HealthAndErrorsTests` utilise la fixture : aucune autre fixture n'est touchée. Le commentaire XML est à jour.

**Compose et script**
- Service `s3` : image `${S3_IMAGE:-rustfs/rustfs:1.1.0}` (tag épinglé), `RUSTFS_ACCESS_KEY`/`RUSTFS_SECRET_KEY` alimentés par `${S3_ACCESS_KEY:?}`/`${S3_SECRET_KEY:?}`, port `127.0.0.1:9000:9000`, volume nommé `s3-data:/data`. Le volume `minio-data` est remplacé dans `volumes:` et le port console 9001 est retiré.
- Service `s3-init` : image `amazon/aws-cli:2.44.8` (tag de version ; digest différé avec les autres images, D8, conforme au plan). Identifiants passés en `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY` par `${...:?}`, région `us-east-1` (`create-bucket` sans `LocationConstraint` valide), script monté en lecture seule. `depends_on: service_started` est cohérent avec l'absence de healthcheck sur `s3`, écart consigné.
- `init-buckets.sh` : `set -eu`, fonctions POSIX, `$((...))`, `[ ... ]`. L'attente est bornée à 30 essais espacés de 2 s, et le dernier essai affiche l'erreur réelle. Il crée les 8 buckets standard et les 2 buckets verrouillés, soit les 10 buckets du DAT §9 (liste identique au README et à l'ancien script).
- Idempotence : `head-bucket` évite de recréer un bucket existant, et la configuration de verrouillage est réappliquée à l'identique.
- Syntaxe AWS CLI exacte : `create-bucket --object-lock-enabled-for-bucket` ; `put-object-lock-configuration --object-lock-configuration` avec un JSON `{"ObjectLockEnabled":"Enabled","Rule":{"DefaultRetention":{"Mode":"COMPLIANCE","Days":1}}}` ; `get-object-lock-configuration --query "join(' ', [...])" --output text`, comparé à `Enabled COMPLIANCE`.
- Un bucket préexistant sans verrouillage fait échouer le script : soit `put-object-lock-configuration` est refusé et `set -e` arrête le script, soit le contrôle explicite échoue.
- Hypothèses non vérifiables sans Docker, consignées dans la note (« Hypothèses à valider ») : montage `/data`, commande par défaut de l'image, droits sur le volume, `/bin/sh` dans `amazon/aws-cli`, comportement de l'AWS CLI (et de ses sommes de contrôle par défaut) face à RustFS.

**Documentation**
- DAT §9.1 : résultat de l'essai, choix RustFS, repli SeaweedFS, limites de l'essai (réplication, redémarrage, objets de plus de 20 Mio). R12 complété (projet jeune, repli, essai rejoué à chaque montée de version).
- `conception-technique-solution.md` : §8, limite `ci` rouge levée sous réserve, D7, limites et validations restantes alignées.
- `local-onboarding.md` : §S3, URL locales, secrets de l'API, §5 (aucune variable requise, `PNMT_TEST_S3_IMAGE` facultative), dépannage obsolète retiré.
- README local-dev : migration du `.env` et `--remove-orphans` documentés ; commande de liste correcte (`--entrypoint aws`).
- `CLAUDE.md` : ligne `Category=Integration` conforme au Step 3.
- Références à MinIO restantes : historique uniquement (DAT, contexte et options de l'ADR-002 ; Architecture §stack, options écartées ; sections passées de la note ; plan D7 et Task 12) ou consigne de migration (README, onboarding).

**Sécurité**
- `.env.example` ne contient que des valeurs factices (`pnmt-s3`, `change-me-local`). Le `.env` est ignoré par Git (`.gitignore:11`) et non suivi. Les identifiants de test sont générés à l'exécution, jamais écrits. Aucune donnée personnelle.
