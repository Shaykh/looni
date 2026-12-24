# Iteration 00 - Groupe 2 (taches 4 a 6) - Revue 2

- **Base** : `f61312c` ; travail non commité de la branche `iteration-00/socle-technique` (`git diff f61312c` et fichiers non suivis, hors `bin/` et `obj/`).
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), contre-revue de `iteration-00-g2-revue-1.md`. Revue produite avec l'aide de l'IA ; les constats sont à vérifier par l'orchestrateur.
- **Verdict** : **Conforme** (3 points mineurs résiduels, non bloquants)

## Synthese

Les huit points de la revue 1 sont traités selon leur décision. Aucune régression constatée :

- **REV-00-103** : le refactoring de `ResultHttpExtensions` construit le problem+json à l'exécution (`DeferredProblemResult`), ce qui donne accès à `HttpContext.TraceIdentifier`. Le comportement est inchangé : statut, `type`, `code`, `errors` limité à Validation, `application/problem+json`. Le chemin `IProblemDetailsService` reste emprunté via `TypedResults.Problem(...).ExecuteAsync`. `GlobalExceptionHandler` utilise le même repli.
- **REV-00-101** : le déplacement ne laisse aucune référence résiduelle à l'ancien espace de noms. Les projets `Contracts` référencent toujours `SharedKernel` seul. `SharedKernel` reste sans paquet : `System.Text.Json` fait partie de la BCL.

Commandes rejouées par le relecteur :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | Réussi, 0 avertissement, 0 erreur |
| `dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes` | Code de sortie 0 |
| `dotnet test realisation/src/backend/Pnmt.sln --filter "Category!=Integration"` | 39 réussis, 0 échec (SharedKernel 5, Architecture 6, Integration/Unit 28) |

Tests d'intégration non exécutés (D8, Docker indisponible).

### Statut des points de la revue 1

| Point | Décision | Statut | Vérification |
|---|---|---|---|
| REV-00-101 | Déplacer dans `Pnmt.SharedKernel.Messaging` ; plan Task 6 amendé | Corrigé | `IntegrationEventAttribute.cs` et `DataClassification.cs` sous `Pnmt.SharedKernel/Messaging/` ; aucune définition dans `Infrastructure.Common` ; liste des fichiers de la Task 6 amendée (plan l. 352-353) ; les 12 `Contracts.csproj` → SharedKernel seul |
| REV-00-102 | Trois variables obligatoires, transmises à l'API ; injection dans le conteneur différée | Corrigé | `PlatformContainersFixture.cs:35-37` : échec explicite dès `InitializeAsync` ; clés transmises (l. 28-29) ; ligne D8 de la note (l. 118) alignée (« toutes obligatoires ») |
| REV-00-103 | Repli sur `TraceIdentifier` | Corrigé | `ProblemDetailsMapping.cs:33` (`Activity.Current?.Id ?? traceIdentifier`) ; `ResultHttpExtensions` et `GlobalExceptionHandler` passent le contexte ; tests du repli et du cas avec `Activity` |
| REV-00-104 | Restreindre CA1716 | Corrigé | `.editorconfig` : section `[src/BuildingBlocks/Pnmt.SharedKernel/**.cs]` ; build Release à 0 avertissement ; tableau de la note aligné |
| REV-00-105 | Écarté comme défaut, consigné comme écart | Conforme | Note, Avancement Task 6 (l. 248) |
| REV-00-106 | Vérifier UUID v7 | Corrigé | `EnvelopeTests.cs:21` ; vérifié aussi sans Docker dans `IntegrationEventPublisherTests` |
| REV-00-107 | Tests unitaires sans Docker | Corrigé | `Unit/ProblemDetailsTests` (10 catégories, corps problem+json, `traceId`), `Unit/ETagTests` (absent → 428, illisible → 412, valide), `Unit/IntegrationEventPublisherTests` (camelCase, `"internal"`, optionnels omis, `.vN` absent ou non numérique, absence d'attribut), `WorkerProfilesTests` (vide, inconnu, liste) ; aucun trait `Integration`, donc exécutés par le filtre ; emplacement arbitré et Task 9 amendée (filtre par trait) |
| REV-00-108 | Aligner le Guide A6 ; déplacer la section | Corrigé | Guide l. 199-207 (`IsFailure` → `ToHttpResult`, `expected.Value`, `WithETag` retiré) ; section d'arbitrage au niveau `##`, hors Task 10 |

## Points

### REV-00-109 - Avancement Task 5 périmé après les corrections

- **Gravite** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:206`
- **Reference** : CLAUDE.md (note tenue à jour dans la même tâche).
- **Constat** : la ligne indique toujours « 5 tests réussis (`ResultTests`) » et « `Pnmt.ArchitectureTests` […] vides jusqu'à la Task 7 ». Or `Pnmt.ArchitectureTests` contient désormais `WorkerProfilesTests`, et le filtre exécute 39 tests. La section « Corrections d'alignement » (l. 317) donne le bon chiffre, ce qui rend la note contradictoire.
- **Correction attendue** : mettre à jour la ligne 206 (39 tests, ventilation par projet) ou renvoyer à la l. 317.
- **Verification** : relecture de la note.
- **Decision** : A corriger (corrigé par l'orchestrateur)

### REV-00-110 - `DeferredProblemResult` opaque pour les tests de handlers

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Http/ResultHttpExtensions.cs:27`
- **Reference** : REV-00-103 (refactoring) ; Guide A2 (tests).
- **Constat** : avant le refactoring, l'échec renvoyait un `ProblemHttpResult`, qui implémente `IStatusCodeHttpResult` et `IValueHttpResult<ProblemDetails>`. La classe privée qui le remplace n'expose plus rien. Un futur test unitaire de handler ne pourra lire le statut qu'en exécutant le résultat sur un `HttpContext` factice. Aucun test actuel n'est concerné.
- **Correction attendue** : faire implémenter `IStatusCodeHttpResult` par `DeferredProblemResult` (statut issu de `ProblemDetailsMapping.ToStatusCode(error.Category)`), et éventuellement `IContentTypeHttpResult`. À défaut, consigner dans la note que les échecs se vérifient par exécution du résultat.
- **Verification** : build Release ; `ProblemDetailsTests` inchangés et passants.
- **Decision** : A corriger (corrigé par l'orchestrateur)

### REV-00-111 - Message d'exception en français sans accents dans la fixture S3

- **Gravite** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Fixtures/PlatformContainersFixture.cs:62`
- **Reference** : CLAUDE.md (code en anglais) ; cohérence avec les autres messages techniques (`"The S3 container is not started."` l. 23, `WorkerProfiles`).
- **Constat** : le message est `$"{variable} non definie : voir ADR-002"`. C'est le seul message d'exception technique en français, et il est écrit sans accents.
- **Correction attendue** : écrire le message en anglais, par exemple `$"{variable} is not set (see ADR-002)."`.
- **Verification** : relecture ; build Release.
- **Decision** : A corriger (corrigé par l'orchestrateur)

## Points verifies sans remarque

- **Refactoring HTTP (REV-00-103)** :
  - `ToStatusCode` et `ToProblemDetails` publics et testés ;
  - `Create` réutilisé par `GlobalExceptionHandler` (cas 500 et `BadHttpRequestException`) ;
  - log du 500 avec le `traceId` effectivement renvoyé ;
  - aucune autre personnalisation de `AddProblemDetails` dans `Program.cs` qui écraserait `traceId`.
- **Tests unitaires (REV-00-107)** :
  - `Activity.Current` remis à `null` dans les cas de repli (`AsyncLocal`, sans effet sur les tests parallèles) ;
  - le cas « absence d'`Activity` » couvre `ToHttpResult` et `GlobalExceptionHandler` ;
  - le proxy `DispatchProxy` n'accepte que `PublishAsync` ;
  - pas de fuite du message d'exception dans le corps.
- **Plan** :
  - Task 6, liste des fichiers amendée (SharedKernel/Messaging) ;
  - Task 9, jobs `backend` (`Category!=Integration`) et `backend-integration` (`Category=Integration`) amendés et justifiés ;
  - Steps des Tasks 4 à 6 cochés, sauf Task 5 Step 8 et Task 6 Step 5 (D8), ce qui est cohérent.
- **Guide A6** : exemple compilable dans son principe (deux branches `IResult`) et cohérent avec `Result<uint>`. La règle « `ETag` en réponse des lectures unitaires » (A6) n'est pas touchée : l'exemple porte sur une transition.
- **Note** : sections « Corrections d'alignement post-revue > Groupe 2 » et « Arbitrages » complètes ; écart de placement des tests justifié ; renommage à reconsidérer à l'itération 01.
- **Secrets et données personnelles** : aucun secret ni donnée personnelle introduits par les corrections. Les identifiants S3 de test sont lus dans l'environnement.
