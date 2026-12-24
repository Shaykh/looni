# Iteration 00 - Groupe 4 (taches 9 et 10) - Revue 1

- **Base** : `4e18e27` (travail non commité : `git diff 4e18e27` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-24. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (1 majeur, 6 mineurs, aucun bloquant)

## Synthèse

Les Steps 1 à 5 de la Task 9 sont réalisés et conformes au plan : 4 Dockerfiles multi-étapes non root avec `HEALTHCHECK`, `ci.yml` aux jobs attendus (filtre par trait, agrégation `ci` qui échoue sur un échec, une annulation ou un saut), `images.yml` qui ne pousse que sur `main` et les tags `v*`, CodeQL désactivé avec sa raison, Dependabot sur les 4 écosystèmes et modèle de pull request identique au Guide C5. Sécurité des workflows correcte : permissions minimales, pas de `pull_request_target`, pas d'expression `github.event.*` dans un `run`, 13 actions épinglées par SHA complet, seul secret `GITHUB_TOKEN`.

La Task 10 est rédigée. L'onboarding et le document « tel que réalisé » sont exacts au regard du code et signalent clairement ce que D8 laisse non prouvé. Les validations rejouables sans Docker passent toutes. Un écart majeur : l'état constaté de la note annonce comme faites des revues du groupe 4 qui n'ont pas encore eu lieu. Les autres points sont des imprécisions documentaires et un durcissement mineur des workflows.

Validations rejouées par le relecteur (poste Windows, sans Docker ni WSL, conformément à D8) :

| Commande | Résultat |
|---|---|
| Analyse YAML (`python yaml.safe_load`) des 3 workflows et de `dependabot.yml` | OK |
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` | sans écart |
| `dotnet test … -c Release --no-build --filter "Category!=Integration"` | 244 réussis (5 + 28 + 21 + 190) |
| `pnpm install --frozen-lockfile`, `lint`, `format:check`, `typecheck`, `test`, `build` (pnpm 10.34.10 via `npx`, depuis `realisation/src/web`) | OK ; 13 tests ; `apps/portal/.next/standalone/apps/portal/server.js` présent |
| `pnpm gen:api` puis `git status` | `schema.d.ts` inchangé |
| `dotnet nuget-license … -a ../../../.github/licenses/nuget-allowed-licenses.json` | code 0 |
| `pnpm licenses list --json \| node …/check-npm-licenses.mjs` | 366 paquets, aucune licence refusée |
| `npx @redocly/cli@2.99.0 lint docs/api-reference/openapi.yaml` | valide (30 avertissements) |
| Sonde `healthcheck` sur une URL injoignable | code 1 |
| `git ls-files \| grep -E "\.env$"` | vide |

Non rejoué (D8, ou interdit) : `docker build`, `actionlint`, `docker run` workers, gitleaks, pipeline GitHub, tests `Category=Integration`.

## Points

### REV-00-301 — L'état constaté annonce des revues du groupe 4 qui n'ont pas eu lieu

- **Gravité** : Majeur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:535`
- **Référence** : plan, Décision de sortie (« deux revues au plus par groupe avec tous les points bloquants et majeurs corrigés ou reportés ») ; D8 (« aucune validation n'est réputée passée sans avoir été exécutée ») ; consigne de revue (l'état constaté ne présente rien comme vérifié qui ne l'a pas été).
- **Constat** : « Revues : 4 groupes × 2 tours (`realisation/docs/revues/`), aucun point bloquant ouvert. » Or `realisation/docs/revues/` ne contient que les revues des groupes 1 à 3. La présente revue est le premier tour du groupe 4. La phrase anticipe un résultat et fausse une condition de clôture.
- **Correction attendue** : écrire l'état réel, par exemple « Groupes 1 à 3 : 2 tours chacun, aucun point bloquant ouvert ; groupe 4 : revue 1 (`iteration-00-g4-revue-1.md`), puis contre-revue », et la mettre à jour après le second tour.
- **Vérification** : `ls realisation/docs/revues/` cohérent avec la phrase de la note.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

### REV-00-302 — Task 10 Step 5 présenté comme réalisé

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:449` ; `planning/iteration-00-socle-technique.md:572`
- **Référence** : plan, Task 10 Step 5 (`dotnet test realisation/src/backend/Pnmt.sln` sans filtre, `pnpm test`, Redocly, `git ls-files`).
- **Constat** : la note indique « Steps 3 à 5 réalisés par l'orchestrateur », mais le Step 5 n'est pas coché au plan, et sa commande `dotnet test` sans filtre inclut les tests d'intégration, non exécutables sans Docker. La liste qui suit ne décrit que les Steps 3 et 4.
- **Correction attendue** : écrire « Steps 3 et 4 réalisés ; Step 5 exécuté hors intégration (`Category!=Integration`, `pnpm test`, Redocly, `git ls-files`), partie intégration renvoyée au tableau D8 ».
- **Vérification** : la note et la case du plan disent la même chose.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

### REV-00-303 — Critère 9 « Vérifié » plus large que la preuve

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:531`
- **Référence** : plan, critère d'acceptation 9 ; D8.
- **Constat** : « aucun secret commité » est déclaré **Vérifié** sur la seule base de `git ls-files` sans `.env`. gitleaks n'a jamais tourné (la note le dit dans le tableau D8 et en Task 9).
- **Correction attendue** : « Vérifié pour les licences ; secrets : absence de `.env` suivi vérifiée, analyse gitleaks de l'historique non exécutée (D8) ».
- **Vérification** : relecture de la ligne 9 du tableau.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

### REV-00-304 — Section « Commandes (vérifiées) » de `CLAUDE.md` : une commande non vérifiée et deux `cd` enchaînés

- **Gravité** : Mineur
- **Emplacement** : `CLAUDE.md:26`, `CLAUDE.md:35`, `CLAUDE.md:44-45`
- **Référence** : plan, Task 10 Step 3 (« commandes réellement vérifiées »).
- **Constat** : (1) le titre annonce des commandes vérifiées. La ligne Docker est bien marquée « non encore validé, D8 », mais pas la ligne `dotnet test … --filter "Category=Integration"`, qui n'a jamais été exécutée. (2) Les deux lignes de licences commencent chacune par `cd realisation/src/...` depuis la racine. Copiées d'un bloc dans le même shell, la seconde échoue, car le premier `cd` a déjà changé de répertoire.
- **Correction attendue** : (1) ajouter « non encore exécuté (D8) » au commentaire de la ligne d'intégration. (2) Lancer chaque contrôle dans un sous-shell (`(cd realisation/src/backend && …)`), ou préciser « depuis la racine, chaque ligne séparément ».
- **Vérification** : relecture ; copier-coller du bloc des licences dans Git Bash depuis la racine.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

### REV-00-305 — Guide C4 : outils d'inventaire des licences différents de ceux livrés

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Guide-Conception-Technique.md:446` ; `.github/workflows/ci.yml` (job `security`, étapes « Licences NuGet » et « Licences npm »)
- **Référence** : `CLAUDE.md` (précédence contrat > guide > code ; une divergence se corrige d'abord dans le document qui fait foi) ; Guide C4.
- **Constat** : le Guide prescrit `dotnet-project-licenses` et `license-checker` pnpm. La CI utilise `nuget-license` (nouveau nom du même outil) et `pnpm licenses list` + `.github/licenses/check-npm-licenses.mjs`. L'objectif du Guide (inventaire automatique en CI, échec sur licence non autorisée) est atteint, mais le texte n'a pas été aligné. Le rattachement de `0BSD` à « BSD » n'y figure pas non plus : il n'est consigné que dans la note.
- **Correction attendue** : mettre à jour le Guide C4 (outils réels, emplacement des listes blanches `.github/licenses/`, `0BSD` rattaché à BSD), ou consigner l'écart et le faire arbitrer.
- **Vérification** : `grep -n "nuget-license\|pnpm licenses" PNMT-CI-Guide-Conception-Technique.md`.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

### REV-00-306 — Jeton conservé dans `.git/config` par `actions/checkout`

- **Gravité** : Mineur
- **Emplacement** : `.github/workflows/ci.yml:26`, `:36`, `:59`, `:81`, `:104` ; `.github/workflows/images.yml:26` ; `.github/workflows/codeql.yml:29`
- **Référence** : D2 (permissions minimales) ; DAT §16 (étape `security`).
- **Constat** : `actions/checkout` garde par défaut le `GITHUB_TOKEN` dans `.git/config` (`persist-credentials: true`). Il reste donc lisible par les étapes suivantes, y compris celles qui exécutent du code tiers (`pnpm install`, `npx @redocly/cli`, restauration NuGet), et dans `images.yml` il porte `packages: write`. Aucune étape n'a besoin de ce jeton côté Git : gitleaks le reçoit par variable d'environnement et `git diff` est local.
- **Correction attendue** : ajouter `with: persist-credentials: false` à chaque `actions/checkout`, en conservant `fetch-depth: 0` dans le job `security`.
- **Vérification** : `grep -c "persist-credentials: false" .github/workflows/*.yml` égal au nombre de checkouts ; `actionlint` au moment de la reprise D8.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

### REV-00-307 — Identifiant de compte personnel dans la note

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:430`
- **Référence** : `CLAUDE.md` (aucune donnée personnelle) ; charte IA ASI (données minimales).
- **Constat** : la note cite l'identifiant GitHub du propriétaire du dépôt pour justifier l'absence de licence gitleaks. L'information utile est seulement « compte personnel (type `User`) », que le commentaire de `ci.yml` exprime déjà sans le nommer.
- **Correction attendue** : remplacer l'identifiant par « propriétaire du dépôt : compte personnel (type `User`) ».
- **Vérification** : la note ne contient plus l'identifiant.
- **Décision** : A corriger (retenu ; corrigé par l'orchestrateur)

## Points vérifiés sans remarque

- **Plan Task 9, Steps 1 à 5** : fichiers attendus présents. La sonde `healthcheck/` et `.github/licenses/` sont des ajouts motivés et consignés. Step 6 non coché et limites consignées (D8, aucun push).
- **`ci.yml`** :
  - déclencheurs `pull_request` et `push` sur `main` ;
  - `permissions: contents: read` au niveau du workflow, `pull-requests: read` limité au job `security` (gitleaks), `permissions: {}` pour `ci` ;
  - `concurrency` par référence avec annulation, `NEXT_TELEMETRY_DISABLED` global, `shell: bash`, donc `pipefail` sur le tube des licences npm ;
  - `backend` et `backend-integration` filtrés par trait (REV-00-107), avec TRX en artefact ;
  - `web` : `gen:api` suivi de `git diff --exit-code` sur `schema.d.ts` ;
  - `security` : vulnérabilités NuGet High/Critical par `jq -e`, `pnpm audit --audit-level high`, licences des deux écosystèmes ;
  - `ci` : `if: always()`, résultats passés par `env` puis testés un à un, de sorte qu'un résultat `failure`, `cancelled` ou `skipped` fait échouer le job.
- **`images.yml`** : `PUSH` vrai uniquement sur `refs/heads/main` ou `refs/tags/v*` ; connexion GHCR conditionnée à `PUSH` ; permissions du job `contents: read` et `packages: write` ; tags `sha-<court>` et version semver ; cache GHA par image. Le nom d'image contient un propriétaire avec une majuscule : `docker/metadata-action` le normalise en principe en minuscules, à constater au premier run.
- **`codeql.yml`** : C# (build manuel) et JS/TS, déclencheurs et permissions conformes, `if: false` commenté avec sa raison.
- **Actions** : 13 références `uses:`, toutes au SHA complet (40 caractères) avec commentaire de version, cohérentes avec le tableau de la note.
- **Dockerfiles** :
  - multi-étapes, utilisateur non root (`$APP_UID`, `node`, `101`), `HEALTHCHECK` sur chaque image, aucun secret, aucun `ARG` sensible ;
  - API en `chiseled-extra` (ICU, `InvariantGlobalization=false`) ;
  - workers en `aspnet:10.0.16-noble` sans valeur par défaut pour `WORKER_PROFILE`, conforme à D5 ;
  - portail en sortie standalone, `HOSTNAME=0.0.0.0`, port 3000, sonde `/api/health` (la route existe) ;
  - back-office servi par `nginx-unprivileged` : repli SPA, CSP, `X-Content-Type-Options` et `Referrer-Policy` au niveau `server` avec `always`, `server_tokens off`.
- **`.dockerignore`** : liste blanche (`**` puis `realisation/src/**` et `realisation/deploy/docker/**`) ; exclut `bin`, `obj`, `node_modules`, `dist`, `.next`, `.env*`. La sonde se construit hors de la portée de `Directory.Build.props`.
- **Listes blanches de licences** : NuGet = MIT, Apache-2.0, BSD-2/3-Clause, ISC, MPL-2.0, PostgreSQL. npm = même liste plus `0BSD`, et les 4 licences d'outillage transitif validées par l'utilisateur, refusées si le paquet est une dépendance directe. Le script échoue sur un inventaire vide et gère les expressions SPDX `OR` et `AND`.
- **Dependabot** : nuget, npm, docker, github-actions, chemins du plan, hebdomadaire, regroupement mineur et correctif.
- **Modèle de pull request** : checklist identique au Guide C5, plus les deux champs demandés.
- **`local-onboarding.md`** : contenu du Step 1 couvert (prérequis, user-secrets, URL, ajout d'endpoint ou de module, dépannage). Les affirmations contrôlées sont exactes : messages d'erreur des hôtes, profils de workers, clés de configuration, `PublicPolicyMetadata`, `currentIteration`, `ArchitectureFixture.cs`, absence de `package.json` à la racine, services du compose sans dépendance vers `minio`. La section 0 liste honnêtement ce qui n'a pas été prouvé.
- **`conception-technique-solution.md`** : vue de la solution, building blocks, conventions, CI, décisions D1 à D8 et limites attendues par le Step 2. L'état non prouvé de D1, D2 et D5 et l'absence d'exécution des workflows sont explicites.
- **Statuts** : `planning/README.md` et `realisation/README.md` indiquent « Terminée avec réserves », avec la date et la raison (D8) ; DAT §4.2 aligné sur `TimeProvider`.
- **Note de réalisation** :
  - Task 9 : versions, choix, écarts et validations, en distinguant l'exécuté du non exécuté ;
  - nouvelles lignes du tableau D8 ;
  - limites restantes : `ci` rouge sans `PNMT_TEST_S3_*`, `main` contre `master`, CodeQL ;
  - décision de sortie présentée comme une proposition soumise à l'utilisateur, avec les conditions de démarrage de l'itération 01 (D-1, D-7, branche par défaut, preuve D1).
- **Données personnelles et secrets** : aucun secret ni `.env` suivi, workflows sans secret autre que `GITHUB_TOKEN`. La seule donnée identifiante relevée fait l'objet de REV-00-307.

Effet de bord du relecteur : la sonde `realisation/deploy/docker/healthcheck/` a été exécutée par `dotnet run`, ce qui a créé ses dossiers `bin/` et `obj/`. Ils sont ignorés par Git et exclus par `.dockerignore`.
