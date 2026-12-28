# Iteration 01 - Groupe 3 (taches 9 a 11) - Revue 1

- **Base** : `48a1eec` (travail non commité : `git diff 48a1eec` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-25. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (0 bloquant, 3 majeurs, 6 mineurs)

## Synthèse

Les étapes des tâches 9 à 11 sont réalisées, les 25 opérations sont exposées et toutes les validations rejouées passent. Je n'ai trouvé ni moyen de s'attribuer un rôle, ni lecture hors portée, ni contournement du seuil de RG-027, ni fuite du numéro d'étudiant.

**Points majeurs**

1. Un `institution-admin` peut prolonger de vingt ans, changer d'entreprise ou réactiver le compte d'un prestataire, y compris après une désactivation par un `national-admin`.
2. Quatre refus 422 ne respectent pas le schéma du contrat, et aucun test ne compare les réponses JSON aux schémas.
3. L'API démarre sans configuration Keycloak complète, alors que les workers le refusent pour une raison qui vaut aussi pour elle.

Chaque constat indique s'il est **démontré** (sonde exécutée) ou **déduit par lecture**.

**Validations rejouées par le relecteur**

| Commande | Résultat |
|---|---|
| `dotnet build … -c Release` (Windows, puis WSL2 copie neuve) | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` (Windows) | code 0 |
| `dotnet test … --filter "Category!=Integration"` (Windows) | 591 réussis sur 591 |
| `dotnet test … ` catégorie `Integration` (WSL2, copie neuve, en deux lots) | 220 réussis sur 220 (46 + 174) |
| `npx @redocly/cli lint docs/api-reference/openapi.yaml` | valide, 27 avertissements |
| `openapi-typescript` vers un fichier temporaire | identique au `schema.d.ts` du dépôt |
| `dotnet nuget-license` avec la liste blanche | code 0 |

Les nombres 591 et 220 confirment ceux de la note.

**Sondes du relecteur**, ajoutées après ces essais à la seule copie WSL2, supprimée ensuite :

| Sonde | Résultat observé | Point |
|---|---|---|
| `institution-admin` modifiant un prestataire de sa portée | `200` : entreprise changée, fin portée à 2046, compte désactivé par un national puis réactivé | REV-01-024 |
| 401 réponses capturées pendant les 99 tests Access et Organization, validées contre `openapi.yaml` (champs requis, null, énumérations, dates, champs en trop, `ETag`) | Les 25 opérations sont représentées. Aucun écart sur les réponses 2xx ; 4 réponses 422 non conformes | REV-01-025 |
| Compte suspendu avant la recopie, puis réactivé | Compte actif dans le fournisseur simulé, 0 courriel d'activation | REV-01-027 |
| Report de la date de fin d'un `national-admin` déjà borné | `409 user.last-national-admins` | REV-01-028 |
| `accountEndDate` passée dans `updateUser` | `200` | REV-01-029 |
| `reader` attribué avec une portée | `201` | REV-01-030 |
| Caractère U+0000 dans quatre champs | `500` quatre fois | REV-01-031 |
| Retraits croisés simultanés entre `national-admin` | `409`, `412`, `200` ; il en reste deux | Sans remarque |
| Recopies simultanées d'un même compte | Une seule à la fois | Sans remarque |
| Courriels, numéro d'étudiant et commentaire cherchés dans 145 912 caractères de journaux | Aucun | Sans remarque |
| Keycloak réel, session par mot de passe seul : `delete_credential` et `CONFIGURE_TOTP` par `kc_action` | Le code à usage unique est demandé, avec ou sans `acr_values=mfa` | Sans remarque |
| Même session, `DELETE` sur l'API REST du compte Keycloak | `405` ; le TOTP est toujours présent | Sans remarque |

**Non vérifié** : CI GitHub Actions, gitleaks, vulnérabilités et licences npm, lint, tests et build web, Compose local, charge, arrêt brutal d'un hôte. Les mutations décrites dans la note n'ont pas été rejouées. Dans la capture, 27 réponses émises par le gestionnaire d'exceptions (24 en 422, 2 en 500, 1 en 400) n'ont pas pu être rattachées à une opération ; elles portent toutes `errors` ou un code du catalogue.

## Points

### REV-01-024 - Un institution-admin gère le compte d'un prestataire

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Application/Users/UpdateUserHandler.cs:94-99` et `:119-124`
- **Référence** : RG-017, RG-023, US-014 (« en tant qu'administratrice nationale ») ; Sécurité §6, POL-004 (« rôle attribuable ») ; `openapi.yaml`, `x-abac` de `updateUser`
- **Constat** (démontré) : le contrôle ne protège que les comptes `institution-admin`. Un `institution-admin` ne peut ni attribuer ni révoquer `digitization-provider`, mais il peut repousser la fin du marché, changer l'entreprise et réactiver le compte. La désactivation à l'échéance, prévue en tâche 13, serait donc contournable. Classé Majeur et non Bloquant : l'action reste dans la portée de l'acteur et le `x-abac` du contrat ne l'interdit pas explicitement.
- **Correction attendue** : réserver à `national-admin` la date de fin, l'entreprise et la réactivation d'un compte portant `digitization-provider`. Compléter d'abord RG-018 ou RG-023, POL-004 et le `x-abac`. La suspension par un `institution-admin`, mesure de protection, est à trancher (arbitrage 1).
- **Vérification** : test avec un `institution-admin` de la portée : 403 `user.role-not-assignable` pour chacun des trois changements, compte inchangé, refus tracé ; `national-admin` accepté.
- **Décision** : A corriger

### REV-01-025 - Réponses 422 non conformes et conformité JSON non testée

- **Gravité** : Majeur
- **Emplacement** : `docs/api-reference/openapi.yaml:2296-2300` et `:2327-2337` ; opérations `updateOrganizationUnit` (l. 488), `createOrganizationUnit` (l. 517), `updateInstitutionSettings` (l. 580) ; `realisation/src/backend/tests/Pnmt.ContractTests/OpenApiCoverageTests.cs`
- **Référence** : contrat, `ValidationProblem` (`errors` requis) ; Guide A7
- **Constat** (démontré) : `organization.invalid-move`, `organization.invalid-parent-type` et `rights.download-less-restrictive` sont renvoyés en 422 sans `errors`, alors que toute réponse 422 du contrat l'exige. Un front typé d'après `schema.d.ts` lirait un champ absent. Le code suit le Guide A7 : l'erreur est dans le contrat, d'où Majeur et non Bloquant. `OpenApiCoverageTests` compare routes, politiques et codes HTTP, jamais les corps ; l'écart ne pouvait pas être détecté.
- **Correction attendue** : corriger le contrat pour admettre un 422 sans `errors` (par exemple `errors` facultatif), régénérer `schema.d.ts`, puis valider dans les tests d'intégration chaque réponse de l'API contre le schéma de son opération.
- **Vérification** : le test générique échoue sur le contrat actuel, passe après correction, et échoue si un champ d'un DTO est renommé.
- **Décision** : A corriger

### REV-01-026 - L'API démarre sans configuration du fournisseur d'identité

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/src/Pnmt.Api/Program.cs:99-103` ; à comparer à `realisation/src/backend/src/Pnmt.Workers/Program.cs:61` et `AccessModule.cs:65-79`
- **Référence** : plan D3 et tâche 10 ; commentaire de `RequireIdentityProvider` (« tout hôte qui partage la messagerie »)
- **Constat** (déduit par lecture) : l'API n'appelle que `RequireStudentNumberKey`. C'est pourtant elle qui traite en premier les recopies. Avec un secret Keycloak absent, elle démarre, répond 503 aux créations, et les recopies de suspension finissent en file d'erreurs après environ 11 minutes. L'accès à l'API reste coupé par la base, mais le compte Keycloak reste actif et ses sessions ouvertes.
- **Correction attendue** : appeler `RequireIdentityProvider` au démarrage de l'API servie. `--migrate` doit rester possible sans cette configuration. Donner aux fixtures des valeurs fictives.
- **Vérification** : étendre `StartupRequirementsTests` : démarrage de l'API refusé sans `AdminClientSecret`, `--migrate` accepté.
- **Décision** : A corriger

### REV-01-027 - Courriel d'activation perdu si le compte est suspendu avant la recopie

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Application/Identity/SyncIdentityAccountHandler.cs:29-42`
- **Référence** : plan, tâche 10, étape 2 (courriel d'activation) ; US-006
- **Constat** (démontré avec le fournisseur simulé) : si le compte est suspendu quand le message de création est traité, l'intention d'envoi disparaît. La réactivation ne la reprend pas et aucune opération ne permet de renvoyer le courriel. Le cas suppose une suspension très rapide ou une panne de Keycloak.
- **Correction attendue** : conserver l'activation en attente jusqu'à son envoi, ou documenter la procédure par la console Keycloak dans la note.
- **Vérification** : création, suspension avant recopie, réactivation : un courriel envoyé, un seul.
- **Décision** : A corriger

### REV-01-028 - RG-027 refuse de reporter une échéance déjà posée

- **Gravité** : Mineur
- **Emplacement** : `UpdateUserHandler.cs:107-117`
- **Référence** : RG-027
- **Constat** (démontré) : toute modification de date compte comme une restriction. Un `national-admin` déjà borné n'est pas compté parmi les permanents ; repousser son échéance ne réduit donc rien, mais donne 409 s'il reste moins de deux permanents. L'échéance ne peut plus qu'arriver.
- **Correction attendue** : ne contrôler que la pose d'une première date ou son avancement.
- **Vérification** : report accepté, première date et avancement refusés dans la même situation.
- **Décision** : A corriger

### REV-01-029 - Date de fin de compte passée acceptée en modification

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Application/Users/UpdateUserValidator.cs:16-24` ; règle présente dans `CreateUserHandler.cs:100-102`
- **Référence** : RG-023 ; cohérence avec `createUser`
- **Constat** (démontré) : `updateUser` accepte une date vieille de deux ans. Le compte affiche `active` mais n'a plus aucun droit, sans passer par une désactivation explicite.
- **Correction attendue** : appliquer la règle de la création (422 `validation.failed`, champ `accountEndDate`) lorsque la date change.
- **Vérification** : test hier et aujourd'hui refusés, demain accepté.
- **Décision** : A corriger

### REV-01-030 - Le rôle `reader` accepte une portée

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Application/Roles/ActorRights.cs:64-67`
- **Référence** : Sécurité §2 (`reader`, portée « — ») et §3.1
- **Constat** (démontré) : un `national-admin` peut attribuer `reader` sur une unité. Cela n'ouvre aucun droit au titulaire, mais une affectation avec portée rattache le compte à l'établissement (visibilité par portée, déduit par lecture).
- **Correction attendue** : refuser la portée pour `reader`, comme pour `national-admin`.
- **Vérification** : test 422 sur `scopeUnitId`.
- **Décision** : A corriger

### REV-01-031 - Le caractère U+0000 provoque une erreur 500

- **Gravité** : Mineur
- **Emplacement** : validateurs de `createUser`, `updateMyProfile` et `requestAffiliation` ; filtre `q` de `listUsers`
- **Référence** : Guide A7 (`validation.failed`)
- **Constat** (démontré) : PostgreSQL refuse ce caractère dans un texte ; la requête finit en 500 `server.error`. Aucune donnée n'est perdue, mais une saisie invalide apparaît comme une panne.
- **Correction attendue** : traitement commun dans le socle, pour les corps et les paramètres de requête, plutôt que champ par champ.
- **Vérification** : 400 ou 422 sur un corps et sur `q`.
- **Décision** : A corriger

### REV-01-032 - Suppression de compensation tentée une seule fois

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/AccessModule.cs:102-105` ; `Infrastructure/AccessCommandRunner.cs:79-95`
- **Référence** : plan, tâche 10, étape 1 (« pas de reprise automatique sur la création »)
- **Constat** (déduit par lecture) : `DisableForUnsafeHttpMethods` retire aussi la reprise du `DELETE`, qui est idempotent. Une coupure brève laisse un compte orphelin, à supprimer à la main, alors que 40 secondes sont prévues pour la compensation.
- **Correction attendue** : autoriser la reprise du seul `DELETE` de compte, en traitant 404 comme un succès.
- **Vérification** : premier `DELETE` en 503, second accepté : aucun orphelin, aucun journal critique.
- **Décision** : A corriger

## Arbitrages à rendre par l'utilisateur

Ces sujets ne sont pas des défauts : les règles actuelles ne tranchent pas.

1. **Suspension d'un prestataire** par l'`institution-admin` du commanditaire : l'autoriser, comme mesure de protection, ou la réserver à `national-admin` (lié à REV-01-024). Recommandation : l'autoriser, la réactivation restant nationale.
2. **Réactivation d'un compte suspendu par un `national-admin`** : un `institution-admin` peut aujourd'hui l'annuler pour tout compte de sa portée, hors `institution-admin`.
3. **Domaines de courriel** : un `institution-admin` peut déclarer tout domaine libre, y compris public ou appartenant à un tiers. Les titulaires vérifiés de ce domaine sont affiliés à leur connexion suivante, puis visibles et suspendables par lui. Démontré avec un domaine fictif. Recommandation : liste de domaines publics interdits, ou déclaration réservée à `national-admin`.
4. **Nom affiché** : un `institution-admin` peut renommer un `national-admin` affilié à son établissement (démontré), ou un autre `institution-admin` (admis par la note).
5. **Date de fin de compte** : elle ne peut jamais être retirée, le contrat n'admettant pas `null`. Un `national-admin` borné par erreur ne redevient jamais permanent.
6. **409 sur un courriel existant** : il révèle à un `institution-admin` l'existence d'un compte hors de sa portée.
7. **« Déjà connecté » pour RG-027** : une connexion par mot de passe seul suffit, sans preuve que le TOTP est enrôlé.
8. **Sujets déjà signalés dans la note** : secret d'administration Keycloak donné à tous les profils de worker ; administrateur décidant de sa propre demande d'affiliation.

## Points vérifiés sans remarque

- **Contrat** : 25 opérations présentes avec leur politique et leurs codes HTTP ; corps 2xx conformes ; `ETag`, 412 et 428 ; `rootsOnly` sur les deux listes d'unités.
- **Droits** : RG-017 à l'attribution et à la révocation ; RG-018 sur soi-même et sur un pair `institution-admin` ; comptes hors portée en 404 ; unités hors portée non révélées.
- **RG-027** : verrou pris avant toute lecture sur la révocation, la modification et le bootstrap ; bootstrap simultané testé ; seuls les comptes déjà connectés comptent.
- **Création** : compensation testée à l'échec du commit et sur annulation ; échec de la compensation journalisé avec le seul identifiant externe ; compte présent seulement dans Keycloak ni adopté ni supprimé.
- **Recopie** : état relu sous verrou, donc insensible à l'ordre des messages ; reprise par un worker testée.
- **Affiliations** : courriel non vérifié ignoré ; affiliation révoquée non recréée ; une seule demande en attente ; décisions simultanées sous verrou.
- **Numéro d'étudiant** : AES-256-GCM, nonce aléatoire, donnée associée liée à la demande ; absent des réponses au demandeur et au `national-admin`, des événements et de l'audit.
- **Audit** : 403 de politique tracés sur les écritures, second facteur manquant compris ; ni 401 ni lectures ; tous les endpoints d'écriture du back-office sont déclarés, avec un test qui l'impose.
- **Realm** : le TOTP enrôlé n'a pu être ni remplacé ni supprimé depuis une session par mot de passe seul.
- **Tests** : ils prouvent en général ce qu'ils annoncent. CT-01-025 (portée du validateur) n'est prouvé que hors API, ce que la note indique déjà.
- **Recette** : les tests cités existent, sauf CT-01-033, 058, 069 et 070, qui relèvent des notifications et des échéances (tâches 12 et 13).
- **Secrets et données personnelles** : aucun trouvé dans les fichiers relus ; les données d'essai sont fictives.
