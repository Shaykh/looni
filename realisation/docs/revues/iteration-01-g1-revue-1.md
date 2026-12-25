# Iteration 01 - Groupe 1 (taches 1 a 4) - Revue 1

- **Base** : `51cb1053ffa488f04e9f0408720524278b855836` (travail non commité : `git diff 51cb105` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-25. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (1 bloquant, 1 majeur, 5 mineurs)

## Synthèse

Les quatre tâches sont réalisées et chaque ligne des tableaux de la Task 2 se retrouve dans les contrats. Les comptes annoncés sont exacts : 91 opérations dont 25 dues en 01, 30 événements, 47 codes d'erreur identiques dans le Guide, le backend et le web. La matrice couvre tous les critères d'acceptation de US-001 à US-016. L'élévation MFA fonctionne : `acr=mfa` dès l'enrôlement, conservé au rafraîchissement.

**Point bloquant** : le realm livré permet d'obtenir `acr=mfa` avec le seul accès à la boîte aux lettres du titulaire. La note le signale « à arbitrer » ; le défaut est reproduit ici sur un `national-admin`, et une correction simple a été éprouvée.

**Point majeur** : trois réglages de sécurité du realm peuvent être dégradés sans qu'aucun des 20 tests `Identity` n'échoue.

Validations rejouées par le relecteur :

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` | code 0 |
| `dotnet test … --filter "Category!=Integration"` | 245 réussis (5 + 29 + 190 + 21) |
| `dotnet test … --filter "FullyQualifiedName~Identity"` (WSL2, Keycloak 26.8.4, copie jetable) | 20 réussis sur 20 |
| `npx @redocly/cli@2.99.0 lint docs/api-reference/openapi.yaml` | valide, 29 avertissements |
| `pnpm gen:api` (depuis `realisation/src/web`) | `schema.d.ts` inchangé (même SHA-1) |
| `pnpm lint`, `format:check`, `typecheck`, `test`, `build` | code 0 ; 13 tests |
| `git ls-files \| grep -E "\.env$"` | vide |

Sondes ajoutées dans la copie jetable, puis supprimées avec elle : réinitialisation sur un compte enrôlé, droits de `pnmt-api-admin`, retrait du second facteur depuis une session par mot de passe, realm volontairement dégradé.

Non vérifié : CI GitHub Actions, gitleaks (dont `password-blacklist.txt`), démarrage du Compose, parcours dans un navigateur réel, ouverture effective d'un lien après 30 minutes, régénération de la liste de mots de passe depuis sa source.

## Points

### REV-01-001 — La boîte aux lettres suffit à obtenir `acr=mfa`

- **Gravité** : Bloquant
- **Emplacement** : `docs/keycloak/realm-pnmt-dev.json:11` et `:45` (aucun `resetCredentialsFlow` déclaré, le flux intégré s'applique) ; `docs/keycloak/README.md:8` ; `realisation/docs/implementation-notes/iteration-01.md:97`
- **Référence** : RG-019 ; `PNMT-CI-Securite.md` §2 (MFA obligatoire) et §9 (rôle utilisable) ; D1, D2 ; critère d'acceptation 4 du plan
- **Constat** : le sous-flux intégré « Reset - Conditional OTP » fait enregistrer un nouveau TOTP à un compte qui en a déjà un. Reproduit sur un compte `national-admin` enrôlé : lien reçu par courriel, nouveau TOTP, nouveau mot de passe, puis connexion avec `acr_values=mfa` et ce nouveau facteur. Le jeton obtenu porte `acr=mfa` et le rôle `national-admin`. Ni l'ancien mot de passe ni l'ancien second facteur n'ont été demandés. L'API, qui se fie à `acr`, ne peut pas détecter ce cas. Aucun test ni cas de recette ne le couvre.
- **Correction attendue** :
  1. Déclarer dans le realm un flux de réinitialisation propre (choix du compte, envoi du courriel, nouveau mot de passe), sans étape OTP, et le lier par `resetCredentialsFlow`.
  2. Ajouter un test : après réinitialisation d'un compte enrôlé, aucun formulaire d'enrôlement n'apparaît, le compte garde un seul facteur, et `acr_values=mfa` exige le code du facteur d'origine.
  3. Adapter `RealmTests.cs:85`, qui fige `reset credentials`, ainsi que le README et la note.
  4. Consigner la conséquence : la perte du téléphone passe par un administrateur, qui retire le facteur (à prévoir en Task 10).
- **Vérification** : test vert. Correction éprouvée par le relecteur : avec ce sous-flux à `DISABLED`, le lien mène directement au mot de passe, et la connexion suivante demande l'OTP existant.
- **Décision** : A corriger

### REV-01-002 — Des réglages de sécurité du realm peuvent être dégradés sans échec de test

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Identity/StepUpTests.cs:41-46`, `AccountSecurityTests.cs:81-103`, `RealmTests.cs:124-131` ; réglages : `docs/keycloak/realm-pnmt-dev.json:14-15`, `:19`, `:139`, `:146`
- **Référence** : plan, Task 4 Step 1 (*Max Age* = 28800 s, « sinon `acr` retombe à 0 en cours de session ») ; RG-020 (différent du courriel) ; RG-022 (délai de 1 à 15 minutes)
- **Constat** : le relecteur a importé un realm avec `loa-max-age` à 300, sans `notUsername` ni `notEmail`, et avec un blocage de 30 à 60 s. Les **20 tests restent verts**. Les tests d'`acr` s'exécutent en quelques secondes et ne disent rien de la tenue sur 8 heures. Le test de blocage constate l'état « bloqué », pas sa durée.
- **Correction attendue** : vérifier sur le realm importé `loa-max-age` = 28800 pour les deux niveaux (`/authentication/config/{id}`) et sa cohérence avec `ssoSessionMaxLifespan`, ainsi que `failureFactor`, `waitIncrementSeconds` et `maxFailureWaitSeconds`. Ajouter un test qui refuse le courriel comme mot de passe.
- **Vérification** : chacune des trois dégradations ci-dessus fait échouer au moins un test.
- **Décision** : A corriger

### REV-01-003 — Le DAT contredit D7 sur la portée nulle

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Architecture-Technique.md:321`
- **Référence** : D7 ; `PNMT-CI-Securite.md` §3.1 ; plan, « Validation documentaire »
- **Constat** : `scope_unit_id` est encore décrit « null si national/reader », alors que Sécurité §3.1 admet désormais la portée nulle pour `depositor` et `supervisor`. Une contrainte SQL tirée du DAT en Task 8 refuserait le `depositor` créé à l'inscription.
- **Correction attendue** : renvoyer à Sécurité §3.1 et citer les quatre rôles.
- **Vérification** : relecture croisée des deux documents.
- **Décision** : A corriger

### REV-01-004 — `pnmt-api-admin` ne peut pas retrouver l'identifiant du client `pnmt-api`

- **Gravité** : Mineur (sans effet dans ce groupe, mais à traiter avant la Task 10)
- **Emplacement** : `docs/keycloak/realm-pnmt-dev.json:539` ; `docs/keycloak/README.md:9`
- **Référence** : D3 (recopie des rôles vers Keycloak) ; plan, Task 10 Step 1
- **Constat** : attribuer un rôle demande l'UUID du client `pnmt-api`. Avec les trois droits prévus, `GET /clients?clientId=pnmt-api` et `GET /clients/{uuid}/roles` répondent `403`. Une fois l'UUID connu, la recopie fonctionne (`…/role-mappings/clients/{uuid}/available`, puis `POST` : `204`). Le realm ne fixe pas cet UUID, qui change donc à chaque import. Seule l'API interne de la console (`ui-ext/available-roles`) le donne.
- **Correction attendue** : sans élargir les droits, fixer un `id` stable pour `pnmt-api` dans le realm, ou fournir l'UUID par configuration ; consigner le choix. L'attribution d'un rôle `pnmt-api` par ce compte de service mérite un test.
- **Vérification** : un test attribue `validator` avec le seul jeton de `pnmt-api-admin`. La prise en compte d'un `id` fixe à l'import n'a pas été vérifiée par le relecteur.
- **Décision** : A corriger

### REV-01-005 — `revokeRole` n'exclut pas ses propres affectations

- **Gravité** : Mineur
- **Emplacement** : `docs/api-reference/openapi.yaml:785`
- **Référence** : RG-018 ; `PNMT-CI-Securite.md` §6, POL-004 (« jamais sur son propre compte »)
- **Constat** : `x-abac` se limite à « Affectation dans la portee de l'acteur ». `updateUser` et `confirmRoleAssignments` citent bien l'exclusion. `assignRole` ne la cite pas non plus.
- **Correction attendue** : ajouter « jamais son propre compte » à `revokeRole` et à `assignRole`.
- **Vérification** : relecture des quatre opérations, lint, `schema.d.ts` inchangé.
- **Décision** : A corriger

### REV-01-006 — Aucun événement défini quand une affiliation est modifiée

- **Gravité** : Mineur
- **Emplacement** : `docs/events/catalogue-evenements.md:133-134` ; `docs/api-reference/openapi.yaml:799`
- **Référence** : D12 ; RG-035 ; règle de réalisation n° 2
- **Constat** : `updateAffiliation` permet de changer le statut ou la date de fin, mais `access.affiliation-changed.v1` ne connaît que `granted`, `revoked` et `expired`. Le contrat ne dit pas si une modification publie un événement.
- **Correction attendue** : trancher avant la Task 11 : ajouter une valeur (par exemple `updated`), ou écrire que seule la révocation publie l'événement.
- **Vérification** : le catalogue couvre chaque effet de `updateAffiliation`.
- **Décision** : A corriger

### REV-01-007 — L'exemple du Guide A8 ne suit pas la règle du rôle utilisable

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Guide-Conception-Technique.md:297`
- **Référence** : D2 ; `PNMT-CI-Securite.md` §9 ; DAT §12
- **Constat** : l'exemple `RequireActiveRole(Role.Validator).RequireMfa()` pose la MFA comme exigence séparée. Appliqué à une politique qui mêle rôles sensibles et non sensibles, ce modèle refuserait un déposant sans second facteur. C'est le modèle que la Task 8 suivra.
- **Correction attendue** : une seule exigence « rôle utilisable parmi… », qui choisit entre `auth.mfa-required` et `access.denied`.
- **Vérification** : exemple cohérent avec Sécurité §9 et DAT §12.
- **Décision** : A corriger

## Points vérifiés sans remarque

- **Task 1** : note créée avec les sections prévues, décisions et réponses consignées, README complété.
- **OpenAPI** : toutes les corrections du Step 1 sont présentes ; les ajouts hors plan (`403`, `422`, composants 428 et 503) sont justifiés dans la note.
- **Catalogue** : nouvel événement sans donnée personnelle ni motif ; consommateur `Audit` retiré des événements `access.*` et `rights.*`.
- **Documents de la racine** : types de parents du DAT conformes à RG-002 ; D4, D5, D6, D8 et D9 reportées ; H1 inscrite sous RG-035.
- **Codes d'erreur** : 47 codes identiques aux trois endroits, statuts HTTP conformes au plan ; catégorie `Unavailable` → 503 testée.
- **Couverture** : 91 entrées, 25 à l'itération 1, `currentIteration` à 0.
- **Recette** : 69 cas (56 automatiques, 13 manuels), tous présents dans la matrice et inversement. Les critères « Complet » sont prouvables en 01 par les cas cités ; les critères du tableau du Step 2 sont bien « Partiel » ou « Reporté ».
- **Flux de connexion** : structure conforme au plan ; `loa-max-age` = 28800 constaté sur le realm importé.
- **Second facteur** : une session ouverte par mot de passe ne peut ni ajouter ni supprimer un TOTP sur un compte enrôlé (OTP demandé ; suppression par l'API de compte refusée, `405`).
- **`pnmt-api-admin`** : pas de connexion interactive, portée restreinte ; ne peut pas accorder `realm-admin` à un compte (`403`).
- **Secrets et données** : secret d'administration lu dans l'environnement et exigé par le Compose ; comptes de test fictifs, mots de passe aléatoires.
- **Liste de mots de passe** : 46 146 entrées, triées, sans doublon, en minuscules, 12 caractères au moins ; provenance et licence consignées.
- **Écarts de la note** : le rôle par défaut, la tolérance TOTP et la portée `kc-admin-api` sont cohérents avec le realm livré.
