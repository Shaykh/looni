# Iteration 00 - Task 11 - Revue 2

- **Base** : HEAD (`3657175`), travail non commité : `git diff HEAD` (plan, note) et fichiers non suivis `.github/workflows/s3-trial.yml`, `realisation/tools/s3-trial/{S3Trial.csproj,Program.cs,candidates.md}`
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-24. Contre-revue (tour 2, dernier tour) produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (1 mineur)

## Synthèse

Les sept points de la revue 1 sont corrigés selon leur décision. Le point bloquant REV-00-401 est levé. Sur 5b à 5e, un PASS exige trois conditions : un contrôle positif de même forme réussi, puis un refus `403 AccessDenied`, puis une relecture qui montre l'objet intact. Tout autre refus donne ERROR « refus a analyser ». Une opération acceptée donne FAIL. Un contrôle positif en échec donne ERROR, et la tentative négative n'est alors pas jouée. Aucun autre chemin ne mène à PASS.

Les écarts déclarés par l'implémenteur sont acceptables (détail plus bas), sauf un manque de traçabilité sur 5f, objet du seul point restant (REV-00-408, mineur). Aucune régression de sécurité dans le workflow.

Validations rejouées par le relecteur (poste Windows, sans Docker) :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/tools/s3-trial -c Release` | 0 avertissement, 0 erreur |
| `yaml.safe_load` du workflow | OK ; déclencheurs `workflow_dispatch`, `pull_request` ; bloc `concurrency` lu |
| `bash -n` sur les 6 scripts `run` extraits (octets LF) | OK pour les 6 |
| Fins de ligne (`file`, `git check-attr`) | LF, `eol=lf` |
| Expressions `${{ }}` | uniquement dans `concurrency`, `name`, `env` du job et `name` d'artefact ; aucune dans un `run` |

Non rejoué : expressions `jq` (absent du poste et de WSL ; relues à la main, voir plus bas), `actionlint`, exécution réelle du workflow. La première exécution sur GitHub servira de vérification de `jq` et du mode `wait`.

## Points

### REV-00-408 — 5f : contenu multipart non relu dans le bucket verrouillé, et écart non consigné

- **Gravité** : Mineur
- **Emplacement** : `realisation/tools/s3-trial/Program.cs:253-258` ; `realisation/docs/implementation-notes/iteration-00.md:576`
- **Référence** : REV-00-404 (constat : « écriture multipart dans un bucket verrouillé », chemin le plus fragile) ; CLAUDE.md (tout écart est consigné dans la note).
- **Constat** : 5f envoie 20 Mio dans le bucket verrouillé et vérifie la rétention `COMPLIANCE`, mais il ne relit pas l'objet. 2g prouve l'intégrité du multipart dans un bucket **non versionné**, pas dans un bucket versionné et verrouillé, où le chemin d'écriture diffère sur plusieurs serveurs. Or c'est le chemin réel des archives (`PutAsync` vers le bucket WORM). La décision de REV-00-404 ne demandait que la rétention, donc ce n'est pas un écart au plan. En revanche, l'implémenteur déclare cet écart sans l'écrire dans la note : la ligne 576 dit seulement « Contrôles 2g et 5f ».
- **Correction attendue** : dans 5f, ajouter `GetObject` sur `key`/`versionId` et comparer à `largeHash` (environ 4 lignes, même forme que 2g). À défaut, consigner dans la note (ligne 576 ou « Écarts et précisions ») que 5f ne relit pas le contenu, avec la raison.
- **Vérification** : relecture de `Program.cs` (5f compare le SHA-256), ou mention présente dans la note.
- **Décision** : A corriger — corrigé par l'orchestrateur (relecture SHA-256 de la version verrouillée dans 5f, consigné dans la note)

## Points vérifiés sans remarque

### Statut des points de la revue 1

| Point | Statut | Vérification |
|---|---|---|
| REV-00-401 (Bloquant) | **Corrigé** | `RequireRefusedAsync` (`Program.cs:413-429`) : seul `{ StatusCode: Forbidden, ErrorCode: "AccessDenied" }` renvoie un refus ; toute autre `AmazonS3Exception` lève `InconclusiveException` (ERROR) ; une opération acceptée lève `CheckFailedException` (FAIL) ; les exceptions hors S3 remontent en ERROR (`RunAsync`). `PositiveControlAsync` (`:397-410`) transforme tout échec, `CheckFailedException` et dépassement de délai compris, en ERROR avant la tentative négative. Contrôles positifs : 5b supprime une version du bucket standard versionné et vérifie sa disparition (404) ; 5c et 5e font une prolongation `COMPLIANCE` avec la même requête (`RetentionRequest`, même en-tête de bypass), puis relisent `extended > initial` ; 5d supprime avec bypass une version `GOVERNANCE` et vérifie sa disparition. Après le refus : version relue (5b, 5d) et `after >= before` (5c, 5e). 5a et 5f ne sont pas des refus : leur PASS repose sur une relecture positive de la rétention, donc la règle du contrôle positif ne s'y applique pas. |
| REV-00-402 (Majeur) | **Corrigé** | Contrôle 3 (`:132-143`) : relecture de `GetObjectLockConfiguration` et de `GetBucketVersioning` avant 4a, `Enabled` exigé pour les deux, valeurs lues dans le message ; un 404 `ObjectLockConfigurationNotFoundError` donne FAIL. |
| REV-00-403 (Majeur) | **Corrigé** | `WaitUntilReadyAsync` (`:439-469`) : boucle sur un `ListBuckets` signé avec `MaxErrorRetry = 0`, 5 s par tentative, budget de 60 s, dernière erreur conservée. Le workflow mesure le démarrage jusqu'au code de retour du mode `wait` (`s3-trial.yml:101-110`), et le programme principal refait la même attente. Chemin de la DLL cohérent : pas de `Directory.Build.props` parent, sortie `bin/Release/net10.0`. |
| REV-00-404 (Majeur) | **Corrigé** | 2g : 20 Mio (au-delà du seuil multipart de 16 Mio) envoyés par `TransferUtility`, relus et comparés en SHA-256 ; 5f : même envoi dans le bucket verrouillé, rétention vérifiée (reste REV-00-408). Note « Non couvert » mise à jour (« objets de plus de 20 Mio »). |
| REV-00-405 (Mineur) | **Corrigé** | `grep` « `workflow_dispatch` seul » et « lancement manuel » : aucun résultat ; note (l. 479) et `candidates.md` (l. 3) alignées sur les déclencheurs réels. |
| REV-00-406 (Mineur) | **Corrigé** | `compare` : « injoignable » si `.reachable != true`, cause tronquée sous le tableau, « rapport manquant » si le fichier est absent ; mémoire mesurée seulement si `docker inspect` renvoie `true`, sinon « n/d ». |
| REV-00-407 (Mineur) | **Corrigé** | `concurrency` : `${{ github.workflow }}-${{ github.ref }}`, `cancel-in-progress` vrai sur `pull_request` seulement ; expression hors `run`. |

### Écarts déclarés par l'implémenteur

- **Attente de 60 s même sur un 403 de signature ou de clé** : acceptable. La décision de REV-00-403 n'exigeait que l'attente d'un 200 signé. Le coût se limite à 60 s en cas d'erreur de configuration, et la dernière erreur figure dans le message et dans le rapport. Attendre est même plus sûr si un serveur répond `InvalidAccessKeyId` tant que ses identités ne sont pas chargées. Écart consigné (note, l. 581).
- **Positif de 5e = prolongation `COMPLIANCE` avec l'en-tête de bypass** : acceptable. Ce contrôle prouve que la requête de 5e, en-tête compris, est comprise et acceptée. Si un serveur ignore l'en-tête mais refuse le raccourcissement en 403, le résultat PASS est correct : en `COMPLIANCE`, le contournement ne doit pas fonctionner. Consigné (note, l. 574).
- **5f vérifie la rétention sans relire le contenu** : conforme à la décision, mais non consigné (REV-00-408).
- **`jq` non exécuté** : consigné (note, l. 583). Relecture manuelle sans anomalie :
  - `def cell`, avec `gsub` et des échappements valides dans une chaîne entre apostrophes bash ;
  - `if .error then … else empty end`, sans effet quand la clé est absente ;
  - `all(.checks[]; …)` ;
  - `def group($n)`, avec un pipeline dans la branche `else` jusqu'à `end`, `select(.group == $n)` sur des entiers et `any(. == "FAIL")` sur un tableau ;
  - priorité de `//` sur `|` dans `.error // "cause inconnue" | gsub(…)` ;
  - chaînes imbriquées dans une interpolation (jq 1.6 et plus ; `ubuntu-latest` fournit 1.7).

  Risque résiduel faible, levé à la première exécution.

### Absence de régression

- **Sécurité du workflow** : `permissions: contents: read` ; pas de `pull_request_target` ; aucune expression `github.event.*` ni `${{ }}` dans un `run` (le `{{.State.Running}}` de `docker inspect` n'est pas une expression Actions) ; `checkout`, `setup-dotnet` et `upload-artifact` avec les SHA de `ci.yml`, `download-artifact` avec le SHA de la v8.0.2 ; `persist-credentials: false` ; identifiants factices ; port publié sur `127.0.0.1`.
- **Codes de sortie de `S3Trial`** : mode `wait` (0 si disponible, 2 sinon) ; mode principal (0 avec rapport écrit, 1 pour des arguments invalides, 2 si injoignable avec un rapport `reachable: false`). Un `wait` avec une URI invalide retombe sur l'usage (1). En cas d'échec, le workflow enchaîne correctement : étape `Executer` en échec, puis `Mesures`, `Journaux` (`failure()`), artefact et `compare` (`always()`).
- **Robustesse** : chaque contrôle positif travaille sur ses propres objets ; le versionnement du bucket standard n'est activé qu'en 5b, après les contrôles 2 (consigné) ; un objet `GOVERNANCE` explicite remplace bien la règle par défaut `COMPLIANCE` (relu par `ReadRetentionAsync`, mode `Governance`).
- **Données et secrets** : aucune donnée personnelle, aucun secret.
