# Iteration 01 - Groupe 3 (taches 9 a 11) - Revue 2

- **Base** : `48a1eec44965d9ef206aad7e200570f0dacb3e6f` (travail non commité : `git diff 48a1eec` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-28. Contre-revue de `iteration-01-g3-revue-1.md`, tour 2 et dernier, produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (0 bloquant, 1 majeur, 4 mineurs)

## Synthèse

Huit des neuf points de la revue 1 sont levés ; REV-01-031 l'est partiellement. Les neuf décisions et leurs cinq précisions sont appliquées dans le code. Deux d'entre elles (2 et 7) peuvent encore être contournées par deux requêtes simultanées. Tous les tests du dépôt passent.

**Point majeur** (REV-01-033) : une requête que l'API ne sait pas lire (JSON mal formé, date ou UUID invalide, mauvais type de contenu) reçoit un 400 ou un 415 **sans corps**, alors que le contrat et le Guide A7 imposent `problem+json` avec un code. Le défaut vient du socle et non des corrections de la revue 1. La revue 1 ne l'avait pas vu.

Les cinq corrections sont localisées. C'était le dernier tour : à l'orchestrateur de les vérifier avec les tests indiqués, et à l'utilisateur d'accepter ou non ce mode de clôture.

### État des points de la revue 1

« Test » : test du dépôt rejoué par le relecteur. « Sonde » : essai ajouté par le relecteur dans sa copie.

| Point | Statut | Preuve |
|---|---|---|
| REV-01-024 | Levé | Test `US014_An_institution_admin_may_only_suspend_a_provider`, affectation échue comprise ; lecture |
| REV-01-025 | Levé | Contrat corrigé, `schema.d.ts` régénéré à l'identique. Tests `ApiContractTests` ; les réponses des tests d'intégration passent par le validateur. Celui-ci a signalé de lui-même REV-01-033 pendant les sondes |
| REV-01-026 | Levé | Test `StartupRequirementsTests` (API, worker, `--bootstrap-admin` refusés ; `--migrate` accepté) |
| REV-01-027 | Levé | Test `US006_Activation_email_waits_for_the_account_to_be_active` ; sonde : cinq recopies simultanées, un seul courriel |
| REV-01-028 | Levé | Test `US007_Postponing_a_national_admin_end_date_is_allowed` |
| REV-01-029 | Levé | Test `US007_A_past_account_end_date_is_refused_on_update` |
| REV-01-030 | Levé | Tests `US006_The_reader_role_takes_no_scope` et `Reader_cannot_be_stored_with_a_scope` |
| REV-01-031 | **Partiel** | Cas ordinaires levés (test `Null_character_is_refused_as_invalid_input`) ; un contournement subsiste : REV-01-036 |
| REV-01-032 | Levé | Tests `KeycloakRetryTests` : `DELETE` de compte repris, création et retrait de rôle non repris |

### État des décisions

| N° | Application | Chemins détournés examinés |
|---|---|---|
| 1 | Appliquée | Décision, modification et révocation, `national-admin` compris (test) |
| 2 | Appliquée, sauf concurrence | Statut seul, date plus tardive, affiliation échue (test et lecture). Connexion simultanée : REV-01-035 |
| 3 | Appliquée | Affectation échue, compte déjà arrêté, durcissement du statut (test) |
| 4 | Appliquée | Même statut renvoyé par l'`institution-admin` : le compte ne devient pas levable (sonde) |
| 5 | Appliquée | Création d'établissement réservée au `national-admin` ; liste absente, vide ou écrite autrement (test) |
| 6 | Appliquée | Renommage d'un pair et d'un `national-admin` affilié (test) |
| 7 | Appliquée, sauf concurrence | Champ absent ou nul, compte échu (test). Attribution simultanée du rôle prestataire : REV-01-034 |
| 8 | Appliquée | Aucun code attendu |
| 9 | Appliquée | Première connexion directement avec second facteur, huit requêtes simultanées (sonde) ; élévation avec sujet en cache (test) |

### Validations rejouées par le relecteur

| Commande | Résultat |
|---|---|
| `dotnet build … -c Release` (Windows, puis WSL2 en copie neuve) | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` (Windows) | code 0 |
| `dotnet test … --filter "Category!=Integration"` (Windows) | 604 réussis sur 604 (5 + 235 + 55 + 56 + 33 + 220) |
| `dotnet test … ` catégorie `Integration` (WSL2, copie neuve, deux lots parallèles) | 236 réussis sur 236 (37 + 199) |
| `npx @redocly/cli lint docs/api-reference/openapi.yaml` | valide, 27 avertissements |
| `openapi-typescript` vers un fichier temporaire | identique au `schema.d.ts` du dépôt |

Ces totaux confirment ceux de la note. La répartition des lots diffère (37 et 199 au lieu de 49 et 187), car le filtre n'est pas le même.

### Sondes du relecteur

Ajoutées à une copie WSL2 distincte, supprimée ensuite.

| Sonde | Résultat observé | Point |
|---|---|---|
| JSON mal formé ; date `31/12/2027` ; `unitId=abc` ; `page=abc` | `400`, corps vide | REV-01-033 |
| Corps en `text/plain` | `415`, corps vide | REV-01-033 |
| Rôle prestataire attribué pendant le retrait de la date de fin | `200` et `201` : prestataire sans date de fin | REV-01-034 |
| Date d'affiliation avancée pendant une connexion | Date remplacée par l'échéance automatique, marque « avancée » conservée | REV-01-035 |
| `{"x":"\ud800","displayName":"a\u0000b"}` | `500 server.error` | REV-01-036 |
| `charset=utf-7`, `charset=foo` | `500 server.error` | REV-01-036 |
| U+0000 sans jeton, ou avec un rôle insuffisant | `401`, `403` : l'autorisation passe avant `InputGuard` | Sans remarque |
| Corps de 5 Mo ; corps de 31 Mo sur Kestrel | `200` ; `413 file.too-large` en `problem+json` | Sans remarque |
| `AddGroup3ReviewRules` sur une base remplie, après retour à la migration précédente | Réussie, valeurs par défaut correctes | Sans remarque |
| Même migration avec un `reader` à portée | Refusée (`ck_role_assignment_reader_scope`) | Voir ci-dessous |

Le dernier cas ne concerne aucune version commitée : `48a1eec` n'offre pas l'attribution de rôle. Seule une base de développement alimentée pendant le groupe 3 peut bloquer la migration ; il faut alors retirer la ligne ou recréer la base.

**Non vérifié** : CI GitHub Actions, gitleaks, licences et vulnérabilités des paquets, lint, tests et build web, Compose local, charge, arrêt brutal d'un hôte. Les mutations décrites dans la note n'ont pas été rejouées.

## Points

### REV-01-033 - Les erreurs de lecture d'une requête n'ont pas de corps

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/src/Pnmt.Api/Program.cs:37-38` (aucun réglage de `RouteHandlerOptions`) ; toutes les opérations à paramètre typé ou à corps
- **Référence** : `openapi.yaml`, l. 14 (« Les erreurs suivent RFC 9457 avec un `code` stable ») ; Guide A7 (`request.invalid`)
- **Constat** (démontré, hors environnement `Development`) : ASP.NET Core répond lui-même 400 ou 415, sans corps ni type de contenu. `GlobalExceptionHandler` sait traduire ces erreurs, mais n'est jamais appelé. Un `type` d'unité inconnu répond correctement, car le code lève l'exception lui-même.
- **Scénario** : `createUser` avec `accountEndDate: "31/12/2027"`. Le front, faute de `code`, retombe sur `server.error` et affiche une panne au lieu d'une saisie invalide.
- **Pourquoi les tests ne l'ont pas vu** : le validateur de contrat détecte bien l'écart, mais aucun test n'envoie de requête illisible.
- **Correction attendue** : `Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true)`, pour passer par le gestionnaire global. Vérifier que ces refus ne sont pas journalisés avec la valeur reçue.
- **Vérification** : test d'intégration avec JSON mal formé, date invalide, UUID invalide et `text/plain` : 400 ou 415, `problem+json`, `request.invalid`.
- **Décision** : A corriger

### REV-01-034 - Un prestataire peut se retrouver sans date de fin

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Application/Roles/AssignRoleHandler.cs:41-58` ; `Application/Users/UpdateUserHandler.cs:174-177`
- **Référence** : RG-023, décision 7 (« ne se retire jamais »)
- **Constat** (démontré en retenant l'insertion par un verrou de table) : `assignRole` lit la date de fin sans verrou et ne modifie pas le compte ; `updateUser` ne voit pas l'affectation non validée. Les deux requêtes réussissent. Par lecture, l'effacement de l'entreprise a la même faille.
- **Scénario** : deux `national-admin` traitent le même compte au même instant ; l'un attribue le rôle, l'autre retire la date. Le prestataire garde ses droits sans échéance.
- **Correction attendue** : prendre dans `assignRole`, avant toute lecture, le verrou déjà pris par `updateUser` (au moins pour `digitization-provider`), ou un verrou par compte commun aux deux.
- **Vérification** : test des deux requêtes simultanées : une seule réussit.
- **Décision** : A corriger

### REV-01-035 - Une connexion simultanée efface la date d'affiliation avancée

- **Gravité** : Mineur
- **Emplacement** : `Application/Affiliations/ApplyAutomaticAffiliationHandler.cs:38-54` ; `Infrastructure/AffiliationStore.cs:20-25` ; `Infrastructure/Configurations/AffiliationConfiguration.cs` (aucun jeton de concurrence)
- **Référence** : RG-035, décision 2
- **Constat** (démontré, l'écriture de l'administrateur étant simulée en SQL) : la connexion lit l'affiliation, l'administrateur avance la date, puis la connexion écrit l'échéance automatique. La date avancée est perdue. La marque « avancée » reste vraie : la connexion suivante ne corrige rien.
- **Scénario** : en septembre, un `institution-admin` met fin à l'affiliation d'un étudiant au moment où celui-ci se connecte. L'accès court jusqu'au 31 octobre de l'année suivante. Cela suppose une affiliation à renouveler et quelques millisecondes d'écart.
- **Correction attendue** : verrouiller l'affiliation avant de la lire dans les deux handlers (`SELECT … FOR UPDATE` ou verrou consultatif par compte). Un simple jeton de version ferait échouer la connexion.
- **Vérification** : test des deux écritures simultanées : la date de l'administrateur est conservée.
- **Décision** : A corriger

### REV-01-036 - `InputGuard` peut être contourné, et un jeu de caractères inconnu donne 500

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Http/InputGuard.cs:60` et `:68-71`
- **Référence** : REV-01-031 ; Guide A7
- **Constat** (démontré) :
  - Un caractère de substitution isolé (`\ud800`), placé avant U+0000 dans un champ inconnu, interrompt l'examen. Le commentaire suppose que la liaison refusera le corps, mais elle ignore les champs inconnus : U+0000 atteint PostgreSQL, d'où un 500.
  - `charset=utf-7` ou `charset=foo` donne aussi 500. Par lecture, `utf-7` échoue dans `InputGuard` (exception non prévue) et `foo` dans la liaison.

  Aucune donnée n'est perdue ; l'appelant doit être authentifié et construire la requête exprès.
- **Correction attendue** : traiter une chaîne indécodable comme une saisie refusée, au lieu d'abandonner l'examen ; répondre 415 à un jeu de caractères non pris en charge.
- **Vérification** : compléter `Null_character_is_refused_as_invalid_input` avec ces trois corps ; aucun 500.
- **Décision** : A corriger

### REV-01-037 - Le front ne peut pas savoir qu'un arrêt est réservé au `national-admin`

- **Gravité** : Mineur
- **Emplacement** : `docs/api-reference/openapi.yaml:2868-2880` (schéma `User`) ; `planning/iteration-01-referentiel-identite.md`, tâche 15, ajout du 2026-12-28 ; `UpdateUserHandler.cs`, méthode `Apply`
- **Référence** : RG-018, décision 4 ; Sécurité §10
- **Constat** (par lecture) : la tâche 15 demande de ne pas proposer les actions réservées, dont la réactivation d'un compte arrêté par un `national-admin`. Or `User` n'indique pas l'origine de l'arrêt. De même, quand un `national-admin` reprend un arrêt à son compte, l'audit montre un statut identique avant et après : ce changement de droit n'y apparaît pas.
- **Correction attendue** : avant la tâche 15, ajouter l'information au contrat (par exemple un booléen facultatif) et à l'audit. À défaut, préciser dans le plan que le bouton reste affiché et que le 403 est expliqué.
- **Vérification** : champ présent dans `getUser` et `listUsers`, ou plan modifié ; entrée d'audit distincte lors de la reprise.
- **Décision** : A corriger

## À joindre à la question en attente

La question en attente porte sur la prolongation d'une date **passée** par un `institution-admin`. Elle vaut aussi pour une date **à venir** : il peut porter au 31/12/9999 la date fixée par un `national-admin` sur un compte ordinaire (démontré, `200`). C'est l'équivalent d'un retrait, que RG-018 réserve au `national-admin`. Non compté comme défaut ; à trancher en même temps.

## Points vérifiés sans remarque

- **Validateur de contrat des tests** : champ non prévu, champ requis absent, type, énumération, format, type de contenu, code HTTP non déclaré et mot-clé inconnu sont signalés. Limites :
  - il ne contrôle ni les en-têtes, ni les erreurs d'une route absente du contrat ;
  - il accepte 400, 401, 415 et 500 même non déclarés, s'ils suivent le schéma `Problem` ;
  - l'absence d'un champ facultatif ne se voit pas ;
  - sur les 25 opérations, seuls `before` et `after` de l'historique n'ont aucun type au contrat.
- **`InputGuard`** : placé après l'autorisation ; le corps est relu correctement par la liaison ; UTF-16 pris en charge ; aucune valeur renvoyée ni journalisée.
- **Activation en attente** : verrou par compte, retrait dans la transaction de la recopie, `ETag` du compte inchangé.
- **Suppression Keycloak** : reprise limitée à la requête marquée idempotente ; 404 traité comme un succès ; délai de 40 secondes conservé.
- **`mfa_login_at`** : écriture conditionnelle, faite une seule fois, sans invalider le cache ; le changement d'`ETag` est documenté.
- **Contrat, règles, recette, matrice et note** : cohérents entre eux et avec le code sur les neuf décisions. Seul écart : la règle générale des erreurs (REV-01-033).
- **Secrets et données personnelles** : aucun relevé dans les fichiers relus ; données d'essai fictives.
