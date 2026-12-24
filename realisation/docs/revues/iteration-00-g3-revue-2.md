# Iteration 00 - Groupe 3 (taches 7 et 8) - Revue 2

- **Base** : `ab152c0` ; travail non commité de la branche `iteration-00/socle-technique` (`git diff ab152c0` et fichiers non suivis, hors `bin/`, `obj/`, `node_modules/`, `.next/`, `dist/`).
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge). Contre-revue produite avec l'aide de l'IA ; les constats sont à vérifier par l'orchestrateur.
- **Verdict** : **Conforme** (1 mineur nouveau, non bloquant)

## Synthese

Les trois points de la revue 1 sont corrigés selon les décisions de l'orchestrateur, sans régression. La règle `Domain` est désormais une liste blanche évaluée pour chacun des 12 modules. Elle est cohérente mot pour mot entre le DAT §4.3, le Guide A1 (extrait de code identique au test) et `LayerDependencyTests.cs`. Le setup Vitest est factorisé dans `@pnmt/config`, sans dépendance nouvelle ni cycle.

Un point mineur nouveau porte sur une limite non consignée de la liste blanche (REV-00-204).

Commandes rejouées par le relecteur (Docker non utilisé, D8 ; aucun serveur démarré ; `NEXT_TELEMETRY_DISABLED=1`) :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | Réussi, 0 avertissement, 0 erreur |
| `dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes` | Code de sortie 0 |
| `dotnet test ... --filter "Category!=Integration"` | 244 réussis, 0 échec (SharedKernel 5, Integration/Unit 28, Architecture 190, Contract 21) |
| `npx -y pnpm@10.34.10 install --frozen-lockfile` | Réussi (lockfile cohérent) |
| `... lint` / `format:check` / `typecheck` | Réussis ; `packages/config typecheck` exécuté |
| `... test` | 13 réussis (ui 2, api-client 2, portail 8, back-office 1) |
| `... build` | Portail et back-office construits |

## Statut des points de la revue 1

| Point | Décision | Statut | Vérification |
|---|---|---|---|
| REV-00-201 | Liste blanche `Domain` + échantillon `Infrastructure.Common` ; `Application` autorisée sur `Infrastructure.Common` ; Guide A1 aligné | Corrigé | Voir le détail ci-dessous |
| REV-00-202 | Test de `/api/health` | Corrigé | `apps/portal/test/health.test.ts` (environnement `node`) vérifie le statut 200 et le corps `{"status":"ok"}` ; portail : 8 tests |
| REV-00-203 | Setup factorisé dans `packages/config` | Corrigé | Voir le détail ci-dessous |

Détail REV-00-201 :

- `DomainRule` interdit tout type dont l'espace de noms n'est ni `Pnmt.SharedKernel`, ni `Pnmt.<Module>.Domain`, ni `System`, ni `Microsoft.CSharp` (motif à lookahead négatif, `Types(true)` pour inclure les types référencés). La règle est exécutée par une théorie sur les 12 modules, ce qui interdit aussi le `Domain` d'un autre module, ses propres `Application`, `Infrastructure`, `Endpoints` et `Contracts`.
- Une bibliothèque tierce est bien détectée : l'échantillon `DomainUsingWolverine` (Wolverine, paquet tiers) échoue, tout comme EF Core, ASP.NET Core et `Pnmt.Infrastructure.Common` (`DomainUsingInfrastructureCommon`). Le témoin `DomainUsingAllowedTypes` (BCL générique, `DataClassification` du SharedKernel, auto-référence nullable) passe. Les attributs synthétisés par le compilateur ne provoquent donc pas de faux positif.
- `Application` : règle inchangée, avec un témoin `ApplicationUsingInfrastructureCommon` qui prouve l'autorisation. Cette règle est conforme au DAT §4.3 précisé.
- La note de réalisation (« Groupe 3 — revue 1 ») est exacte : 190 tests d'architecture.

Détail REV-00-203 :

- `packages/config/vitest.setup.ts` est exporté sous `@pnmt/config/vitest-setup` et référencé par `apps/portal/vitest.config.ts` et `apps/backoffice/vite.config.ts`. Les anciens fichiers `test/setup.ts` et `src/test-setup.ts` sont supprimés, et aucune référence résiduelle ne subsiste.
- Le setup n'introduit aucune dépendance nouvelle : `@testing-library/react` et `vitest` sont déclarés en `peerDependencies`. Les `devDependencies` (typage) reprennent les versions exactes déjà présentes dans les applications.
- Aucun cycle : `@pnmt/config` ne dépend d'aucun paquet du workspace. Les applications et la racine le consomment en `devDependencies`, et `@pnmt/ui` et `@pnmt/api-client` ne le référencent pas.
- La garde `typeof window !== 'undefined'` rend le setup sûr pour les tests en environnement `node`, comme `health.test.ts`.

## Points

### REV-00-204 — Limites de la liste blanche `Domain` non consignées

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.ArchitectureTests/LayerDependencyTests.cs:57`
- **Référence** : DAT §4.3 (« `Domain` ne dépend que de `SharedKernel` (et de la BCL) ») ; CLAUDE.md (« toute hypothèse est écrite et signalée »).
- **Constat** : la BCL est approchée par le préfixe d'espace de noms `System`. Deux cas échappent donc à la règle :
  - les paquets tiers publiés sous `System.*`, par exemple `System.Reactive`, `System.IO.Abstractions` ou `System.Linq.Dynamic.Core` ;
  - les types de l'espace de noms global : le motif `.+` ne correspond pas à un espace de noms vide.

  L'approximation est raisonnable. Les couches étant des dossiers d'un même projet, le contrôle des `.csproj` ne peut pas la compléter pour `Domain`. Elle n'est toutefois écrite ni dans la note ni dans le Guide A1.
- **Correction attendue** : consigner cette limite dans la note de réalisation (section des corrections du groupe 3), avec la parade retenue (revue des `PackageReference` ajoutées aux projets de module). Une alternative est de restreindre l'autorisation aux types dont l'assembly appartient au framework partagé.
- **Vérification** : la note mentionne la limite et la parade.
- **Décision** : A corriger — corrigé par l'orchestrateur : limite et parade consignées dans la note (Limites restantes)

## Points verifies sans remarque

- Cohérence DAT §4.3, Guide A1 et test : mêmes motifs, même nom de test, même usage de `Types(true)` et de `WithoutRequiringPositiveResults`.
- Ajout au Guide C4 (licences transitives d'outillage) et correction du chemin `gen:api` (B2) : conformes aux arbitrages déjà consignés, sans incidence sur ce groupe.
- Aucun secret, aucune donnée personnelle, aucun fichier `.env` dans les fichiers modifiés ou ajoutés depuis la revue 1.
