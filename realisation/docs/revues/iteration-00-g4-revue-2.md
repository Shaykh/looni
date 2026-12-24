# Iteration 00 - Groupe 4 (taches 9 et 10) - Revue 2

- **Base** : `4e18e27` (travail non commité : `git diff 4e18e27` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-24. Contre-revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (2 mineurs nouveaux, aucun bloquant ni majeur)

## Synthèse

Les 7 points de la revue 1 (REV-00-301 à 307) sont corrigés, et les corrections sont tracées dans la note (« Corrections d'alignement post-revue » > Groupe 4 — revue 1). Aucune régression constatée. Les workflows restent du YAML valide après l'ajout de `persist-credentials: false`, et aucun job n'a besoin du jeton persisté. Les deux contrôles de licences de `CLAUDE.md` passent lorsqu'on les copie d'un bloc depuis la racine, et le répertoire courant reste inchangé. Il reste deux imprécisions mineures dans la note : la décision de sortie déclare « rempli » un critère que le tableau donne pour partiellement vérifié, et la ligne « Revues » doit être finalisée après cette contre-revue.

Validations rejouées par le relecteur (poste Windows, Git Bash, sans Docker ni WSL, conformément à D8) :

| Commande | Résultat |
|---|---|
| `python yaml.safe_load` sur `ci.yml`, `images.yml`, `codeql.yml` et `dependabot.yml` | OK |
| `grep -c "persist-credentials: false" .github/workflows/*.yml` | ci 5, images 1, codeql 1 : 7 sur 7 checkouts |
| Bloc « licences » de `CLAUDE.md` copié tel quel depuis la racine, les deux lignes dans le même shell | NuGet : code 0 (202 paquets) ; npm : « 366 paquets npm controles, aucune licence non autorisee », code 0 ; `pwd` toujours à la racine |
| Recherche de l'identifiant du propriétaire distant dans `realisation/docs`, `CLAUDE.md`, `planning`, `.github` et le Guide | aucune occurrence |
| `ls realisation/docs/revues/` comparé à la ligne « Revues » de la note | cohérent (g1 à g3 : 2 tours ; g4 : revue 1) |

Remarque d'environnement : pnpm n'est pas installé globalement sur ce poste. Le prérequis `npm i -g pnpm@10` est rappelé dans `CLAUDE.md`. Pour le contrôle npm, le relecteur a utilisé `pnpm@10.34.10` via `npx`, appelé par un script de redirection placé dans le scratchpad. Sans pnpm, la ligne échoue franchement : le script refuse une entrée vide et rend le code 1. Ce n'est donc pas un faux positif.

Non rejoué, car aucune modification de code depuis la revue 1 (seuls des documents et des workflows ont changé) : build, format, tests .NET et web, Redocly. Non rejoué à cause de D8 ou parce que c'est interdit : `docker build`, `actionlint`, gitleaks, pipeline GitHub.

## Statut des points de la revue 1

| Point | Gravité | Statut | Constat de vérification |
|---|---|---|---|
| REV-00-301 | Majeur | Corrigé | Note:549 : « groupes 1 à 3, deux tours chacun […] ; groupe 4, revue 1 […] corrigée, contre-revue à venir ». C'est cohérent avec `realisation/docs/revues/`. La finalisation après ce tour fait l'objet de REV-00-309. |
| REV-00-302 | Mineur | Corrigé | Note:449 : « Steps 3 et 4 réalisés […] (Step 5 : commandes rejouées hors tests d'intégration […] ; `dotnet test` sans filtre différé, D8, case non cochée) ». Au plan, Task 10 Steps 1 à 4 sont cochés et le Step 5 ne l'est pas. Les deux sources concordent. |
| REV-00-303 | Mineur | Corrigé | Note:545, critère 9 : licences vérifiées ; secrets **partiellement vérifié**, gitleaks non exécuté (D8). La décision de sortie n'a pas suivi (REV-00-308). |
| REV-00-304 | Mineur | Corrigé | `CLAUDE.md:35` : « NON ENCORE EXÉCUTÉ (D8) » sur la ligne d'intégration. `CLAUDE.md:44-45` : les deux contrôles tournent en sous-shell. Rejoués avec succès d'un bloc. |
| REV-00-305 | Mineur | Corrigé | Guide C4:446 : `nuget-license`, `pnpm licenses list` + `check-npm-licenses.mjs`, listes blanches dans `.github/licenses/`, `0BSD` rattaché à BSD. Cohérent avec le job `security` de `ci.yml`. |
| REV-00-306 | Mineur | Corrigé | 7 checkouts sur 7 avec `persist-credentials: false`, et `fetch-depth: 0` conservé dans `security`. Aucun besoin du jeton côté Git : gitleaks le reçoit par `env`, `git diff --exit-code` (job `web`) est local, `docker/build-push-action` utilise `context: .` (contexte chemin, pas contexte Git), CodeQL ne s'appuie pas sur `.git/config`, et la connexion GHCR passe par `docker/login-action`. |
| REV-00-307 | Mineur | Corrigé | Note:430 : « propriétaire du dépôt : compte personnel, de type `User` ». L'identifiant n'apparaît plus. |

## Points

### REV-00-308 — La décision de sortie déclare le critère 9 rempli alors que le tableau le donne pour partiellement vérifié

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:563`
- **Référence** : plan, critère d'acceptation 9 et Task 10 Step 4 (« Decision de sortie (conditions remplies) ») ; D8 ; REV-00-303.
- **Constat** : « Les critères 3, 5, 6 et 9 sont remplis ». Or, depuis la correction de REV-00-303, le tableau de l'état constaté (ligne 545) indique pour le critère 9 « secrets : **partiellement vérifié** […] gitleaks non exécuté (D8) ». De même, le critère 6 n'est vérifié que localement : la ligne 541 précise « vérification CI non exécutée ». La décision de sortie est donc plus favorable que l'état constaté. Les conditions de démarrage de l'itération 01 ne citent pas non plus gitleaks, même si le tableau D8 (ligne 122) le mentionne.
- **Correction attendue** : par exemple « Les critères 3 et 5 sont remplis ; 6 et 9 le sont localement (CI non exécutée ; gitleaks non exécuté, D8) ; les critères 1, 2 (partie intégration), 4 et 7 […] ». Option possible : citer « statut `ci` vert, dont gitleaks » dans la condition (1) ou (2).
- **Vérification** : relire la décision de sortie en regard des lignes 6 et 9 du tableau de l'état constaté.
- **Décision** : A corriger (corrigé par l'orchestrateur)

### REV-00-309 — La ligne « Revues » de l'état constaté reste à finaliser après la contre-revue

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:549` ; section « Corrections d'alignement post-revue » (vers la ligne 475)
- **Référence** : REV-00-301 (correction attendue : « la mettre à jour après le second tour ») ; `CLAUDE.md` (décision consignée dans la même tâche).
- **Constat** : la ligne indique encore « contre-revue à venir ». Une fois ce second tour produit, la phrase devient inexacte. Les suites de REV-00-308 et 309 ne sont pas encore tracées.
- **Correction attendue** : écrire « groupe 4 : deux tours (`iteration-00-g4-revue-1.md`, `iteration-00-g4-revue-2.md`), aucun point bloquant ou majeur ouvert ». Ajouter une entrée « Groupe 4 — revue 2 » aux corrections post-revue, sur le modèle de celle du groupe 2 (ligne 464).
- **Vérification** : `ls realisation/docs/revues/` cohérent avec la phrase ; entrée REV-00-308 et 309 présente dans la note.
- **Décision** : A corriger (corrigé par l'orchestrateur)

## Points vérifiés sans remarque

- **Workflows après correction** : structure inchangée en dehors du bloc `with:` ajouté. Pour le job `security`, `persist-credentials` et `fetch-depth` sont regroupés sous un seul `with:`. Permissions, épinglage par SHA, déclencheurs et job d'agrégation `ci` sont identiques à ce que la revue 1 a vérifié.
- **`CLAUDE.md`, section « Commandes (vérifiées à l'itération 00) »** : seules les lignes Docker et intégration sont marquées non validées, et elles portent la mention D8. Les autres ont été exécutées en revue 1 ou dans ce tour.
- **Guide C4** : texte aligné sur les outils livrés, sans changement de la liste des licences autorisées.
- **Cohérence des statuts** : `planning/README.md` (en-tête v0.2, ligne 00, journal) et `realisation/README.md` indiquent « Terminée avec réserves », avec la date et le motif D8. La note propose la clôture sans la prononcer, et la décision revient à l'utilisateur.
- **Document « tel que réalisé »** (`realisation/docs/conception-technique-solution.md`) : CI (ligne 115), compléments et nombre de paquets contrôlés (202 NuGet, 366 npm, confirmés par ce tour), D6 « vérifiée pour NuGet et npm », push et statut `ci` (dont gitleaks) listés comme restant à faire. C'est cohérent avec l'état constaté.
- **Limites restantes** : `ci` rouge sans `PNMT_TEST_S3_*`, `main` contre `master`, CodeQL désactivé ; tout est toujours consigné.
- **Données personnelles et secrets** : aucun identifiant de compte, aucun secret, aucun `.env` ajouté par les corrections.
