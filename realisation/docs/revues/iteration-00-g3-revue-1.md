# Iteration 00 - Groupe 3 (taches 7 et 8) - Revue 1

- **Base** : `ab152c0` ; travail non commité de la branche `iteration-00/socle-technique` (`git diff ab152c0` et fichiers non suivis, hors `bin/`, `obj/`, `node_modules/`, `.next/`, `dist/`).
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge). Revue produite avec l'aide de l'IA ; les constats sont à vérifier par l'orchestrateur.
- **Verdict** : **Corrections requises** (1 majeur, 2 mineurs)

## Synthese

Les Tasks 7 et 8 sont réalisées pour l'essentiel. Toutes les commandes de validation passent. Les tests d'architecture et de contrat sont protégés contre les règles portant sur un ensemble vide : présence des 12 modules et des 12 `Contracts`, violations volontaires (`RuleSamples`), endpoints fictifs, garde sur le parseur du catalogue. La lecture du contrat (`x-policy`, anonymat) est éprouvée sur des opérations réelles. Le plan de couverture `contract-coverage.json` est exact : un recalcul indépendant porte sur les 90 opérations et ne trouve aucun écart.

Un écart majeur subsiste. La règle de couche `Domain` n'interdit pas la dépendance vers `Pnmt.Infrastructure.Common`, alors que le DAT §4 limite `Domain` à `SharedKernel` et que le plan interdit toute dépendance vers « Infrastructure » (REV-00-201).

Commandes rejouées par le relecteur (Docker non utilisé, D8) :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | Réussi, 0 avertissement, 0 erreur |
| `dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes` | Code de sortie 0 |
| `dotnet test realisation/src/backend/Pnmt.sln --filter "Category!=Integration"` | 230 réussis, 0 échec (SharedKernel 5, Integration/Unit 28, Contract 21, Architecture 176) |
| `npx -y pnpm@10.34.10 install --frozen-lockfile` (depuis `realisation/src/web`) | Réussi |
| `... lint` / `format:check` / `typecheck` | Réussis (`--max-warnings 0`) |
| `... test` | 12 réussis (ui 2, api-client 2, portail 7, back-office 1) |
| `... build` | Portail et back-office construits ; `/robots.txt` et `/api/health` dynamiques |
| `... gen:api` puis comparaison octet à octet avec une génération indépendante | `schema.d.ts` identique (fichier non suivi : `git diff` inopérant avant commit) |

Aucun serveur n'a été démarré. `NEXT_TELEMETRY_DISABLED=1` a été positionné pendant le build.

## Points

### REV-00-201 — La règle `Domain` laisse passer `Pnmt.Infrastructure.Common`

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.ArchitectureTests/LayerDependencyTests.cs:14-15` ; `RuleSamples.cs:32`
- **Référence** : DAT §4 (« `Domain` ne dépend que de `SharedKernel` ») ; plan Task 7 Step 2 (« `Domain` d'un module ne dépend ni d'`Infrastructure`... ») ; Guide A1.
- **Constat** : `ForbiddenInDomain` vaut `^(Pnmt\..*\.Infrastructure|Microsoft\.AspNetCore|Microsoft\.EntityFrameworkCore|Wolverine)(\..*)?$`. Le motif `Pnmt\..*\.Infrastructure` exige un segment entre `Pnmt.` et `.Infrastructure`. `Pnmt.Infrastructure.Common.*` n'est donc pas interdit. Or ce building block expose `ICurrentUser`, `Policies`, `IIntegrationEventPublisher` et `IObjectStorage`, et il dépend d'ASP.NET Core, d'EF Core et de Wolverine. Un type `Pnmt.Catalog.Domain.X` qui utilise l'un de ces types passe la règle. La dépendance transitive vers ASP.NET n'est détectée que si un type de ces espaces de noms apparaît directement dans la signature. Les dépendances de `Domain` vers `Application` ou `Endpoints` de son module ne sont pas interdites non plus, ni vers les `Contracts` d'un autre module. Aucun échantillon de `RuleSamples` ne couvre ce cas.
- **Correction attendue** : interdire au minimum `Pnmt.Infrastructure.Common` dans `Domain`. L'idéal est d'aligner la règle sur le DAT : seuls les espaces de noms `Pnmt.SharedKernel` et `Pnmt.<Module>.Domain` sont autorisés parmi les types `Pnmt.*`. Ajouter l'échantillon de violation correspondant, par exemple un type de `Samples.Domain` qui utilise `Pnmt.Infrastructure.Common.Security.ICurrentUser`. Pour `Application`, la dépendance vers `Pnmt.Infrastructure.Common` reste nécessaire tant que `ICurrentUser` et `IIntegrationEventPublisher` y résident. Consigner cette interprétation de « jamais d'`Infrastructure` » (DAT §4) dans la note de réalisation, ou signaler l'écart au DAT.
- **Vérification** : un nouveau cas `Domain_rule_detects_violation("DomainUsingInfrastructureCommon")` passe ; `dotnet test --filter "FullyQualifiedName~ArchitectureTests"` est vert ; la note mentionne l'interprétation retenue pour `Application`.
- **Décision** : A corriger — arbitrage : règle `Domain` en liste blanche (SharedKernel, `Domain` du module, BCL) + échantillon de violation `Domain` → `Pnmt.Infrastructure.Common` ; `Application` autorisée à utiliser les abstractions de `Infrastructure.Common` (DAT §4.3 précisé par l'orchestrateur ; Guide A1 à aligner par l'implémenteur)

### REV-00-202 — Route `/api/health` du portail non testée

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/portal/app/api/health/route.ts:1-3` ; `realisation/src/web/apps/portal/test/`
- **Référence** : plan Task 8 Step 4 (« Route `/api/health` → `{"status":"ok"}` ») ; Guide B7.
- **Constat** : la route est conforme à la lecture du code, mais aucun test ne la couvre et la note indique qu'elle n'a pas été appelée en HTTP. La sonde servira au `HEALTHCHECK` de l'image portail (Task 9).
- **Correction attendue** : ajouter un test Vitest en environnement `node` qui appelle `GET()` et vérifie le statut 200 et le corps `{"status":"ok"}`.
- **Vérification** : `pnpm test` dans `apps/portal` affiche 8 tests réussis.
- **Décision** : A corriger

### REV-00-203 — Polyfill `matchMedia` dupliqué entre les deux applications

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/portal/test/setup.ts:1-22` ; `realisation/src/web/apps/backoffice/src/test-setup.ts:1-22`
- **Référence** : Guide B1 (code partagé dans `packages/`).
- **Constat** : les deux fichiers sont identiques (polyfill `matchMedia` pour Mantine et `cleanup`). Les prochains ajustements de l'environnement de test, comme `ResizeObserver` pour Mantine, devront être reportés à deux endroits.
- **Correction attendue** : factoriser dans un module partagé, par exemple `packages/ui/test-setup.ts` exporté ou `packages/config/vitest-setup.ts`, référencé par les deux `setupFiles`. Une alternative est de consigner le choix de conserver la duplication.
- **Vérification** : un seul fichier de configuration est référencé par les deux configurations Vitest ; `pnpm test` reste vert.
- **Décision** : A corriger — factoriser le setup dans `packages/config` (export d'un fichier de setup Vitest) et le référencer depuis les deux applications

## Points verifies sans remarque

- **Plan Task 7** : Steps 1 à 5 réalisés ; fichiers listés présents ; ajouts (utilitaires, `RuleSamples`, `PublicPolicyMetadata`) couverts par les arbitrages de l'orchestrateur ; vérification manuelle `Catalog` → `Workflow` consignée (deux échecs attendus, retrait vérifié).
- **Garde contre les ensembles vides** : `All_twelve_modules_and_contracts_are_loaded` vérifie les 12 modules (types non vides), les 12 `Contracts` et la liste fermée des autres assemblies PNMT. Un 13e module ferait échouer le test. Les règles `Domain`, `Application` et de nommage sont éprouvées sur des violations volontaires ; la règle inter-modules l'a été manuellement, comme le plan le prévoit. Le contrôle des `.csproj` complète l'analyse des types (référence inutilisée).
- **Règles inter-modules** : 132 couples testés, plus stricts que l'exemple du Guide A1 (tout type `Pnmt.*` de l'autre assembly) ; `Contracts` limités à `SharedKernel` et à la BCL (projets, paquets et assemblies référencées) ; `SharedKernel` sans dépendance.
- **Couverture du contrat** : `x-policy` lu via `JsonNodeExtension`, avec une exception si l'extension est absente. L'anonymat est reconnu pour `security: []` ou une exigence `{}`, ce qui couvre les 13 opérations `[{}, {bearer: []}]`. L'héritage de la sécurité globale est traité comme authentifié. Ces cas sont prouvés par `searchDocuments` (anonyme, POL-030) et `createInstitution` (non anonyme). Les règles 1 à 4 sont couvertes par des endpoints fictifs conformes et non conformes : nom inconnu ou absent, méthode, gabarit, politique erronée ou absente, opération anonyme sans `AllowAnonymous` ou sans politique publique, opération due non implémentée, exception. Les messages d'échec listent les écarts.
- **`contract-coverage.json`** : recalcul indépendant (script hors dépôt) à partir des lignes `**Contrats**` des US des cinq spécifications par domaine et de la colonne « US / exigences » de `planning/README.md` §4, selon la règle « itération de la première US qui cite l'opération ». Les 90 opérations sont rattachées, sans écart. Exemples : `listDisciplines` 1, `getPublicStatistics` 4, `downloadManagedFile` 3, `getPageText` 5, `listSimilarDocuments` 8. `exceptions` est vide.
- **Politiques** : `Policies.All` est égal à l'ensemble des `x-policy` du contrat (dans les deux sens, cardinal compris) ; chaque politique est enregistrée dans `AuthorizationOptions`. `PublicPolicyMetadata` est conforme à la Sécurité §9.
- **Événements** : 12 assemblies `Contracts` analysées ; le parseur trouve 38 noms (≥ 29) ; un événement non catalogué est détecté (échantillon).
- **Codes d'erreur** : `ErrorCodes` est égal au tableau A7, sans doublon ; `errors.fr.ts` contient exactement les 29 codes, vérifiés contre le Guide par lecture directe. Les libellés en français accentué sont fidèles aux significations A7.
- **Démarrage de l'API sans dépendance** (`ApiFactory`) : transports et persistance Wolverine désactivés, mode solo, health checks « ready » retirés, valeurs factices sans secret (`unused.invalid`).
- **Plan Task 8** : Steps 1 à 6 réalisés. Node 24, `packageManager` pnpm 10.34.10, `engine-strict`, `save-exact`. Scripts racine présents. TypeScript strict. ESLint avec typescript-eslint, react et jsx-a11y. Prettier avec fins de ligne LF. Aucun fichier en CRLF parmi les nouveaux fichiers.
- **Client API** : `createPnmtClient({ baseUrl, getAccessToken })` sur `openapi-fetch`. L'en-tête `Authorization` n'est ajouté que si un jeton est fourni (test à trois cas). Le middleware `problem+json` produit `ApiError { status, code, title, errors?, traceId? }`, aligné sur les schémas `Problem` et `ValidationProblem` du contrat et sur `ProblemDetailsMapping` (`code`, `traceId`, `errors`). En cas de corps illisible, le repli est `server.error` avec le statut réel. Le test 422 est conforme au plan.
- **Portail** : `lang="fr"` ; titre et description dans les métadonnées. Titre de niveau 1 exact. Champ de recherche `type="search"` désactivé, avec libellé et mention « bientôt disponible ». Pied de page dans un `nav` libellé, avec liens « À propos » et « Mentions légales ». Landmarks `header`, `main` et `footer` (AppShell Mantine). `robots.txt` évalué à l'exécution (`force-dynamic`) : il n'autorise l'indexation que pour la valeur exacte `true`, et `undefined`, `''`, `false`, `TRUE` et `1` sont testés. `poweredByHeader: false`.
- **Back-office** : `lang="fr"`, `noindex`. Routes `/` et `*` via `react-router`. `QueryClientProvider` avec `staleTime` de 30 s (Guide B2). Aucune authentification. Test de la route 404. Organisation par `features/` (Guide B1).
- **Thème et `AppShellLayout`** : couleur primaire, polices système (aucune police distante), rayon ; hypothèse de couleur consignée.
- **Réseau et données** : aucun appel réseau externe dans le code applicatif. L'URL de test `http://api.test` est réservée et le `fetch` est simulé. Aucune donnée personnelle, aucun secret, aucun fichier `.env`.
- **Documents** : note de réalisation à jour (avancement, versions, licences, écarts, arbitrages). Plan et Guide B2 corrigés pour le chemin du contrat. `CLAUDE.md` complété (pnpm 10). Les compteurs de tests de la note correspondent aux exécutions rejouées.
- **Écarts déjà arbitrés** (TypeScript 5.9, ESLint 9, `sharp`, licences transitives soumises à l'utilisateur, i18n sans bibliothèque, télémétrie et `standalone` reportés à la Task 9) : non re-signalés ; aucun argument erroné relevé.
