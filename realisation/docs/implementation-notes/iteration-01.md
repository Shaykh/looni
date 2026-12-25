# Iteration 01 - Notes de realisation

Trace de réalisation du référentiel et de l'identité (plan : `planning/iteration-01-referentiel-identite.md`). Rédigée avec l'aide de l'IA, à relire.

**Référence de base** : `51cb1053ffa488f04e9f0408720524278b855836` (commit `docs: plan de l'iteration 01 (referentiel et identite)`) · **Branche** : `iteration/01_referentiel_identite`, créée par l'utilisateur depuis `develop` (le plan prévoyait le nom `iteration-01/referentiel-identite` ; sans effet)

## Decisions initiales

La demande de démarrage de l'utilisateur (2026-12-25) vaut validation du plan (Gate 4). Interprétation de l'orchestrateur, à corriger si elle est inexacte.

| # | Décision | Statut |
|---|---|---|
| D1 | MFA par élévation (`acr_values=mfa`) | Validée avec le plan ; à prouver en Task 4 |
| D2 | Rôle utilisable = affectation active **et** (rôle non sensible **ou** `acr=mfa`) | Validée avec le plan |
| D3 | PostgreSQL fait foi pour les rôles, recopie vers Keycloak par message durable | Validée avec le plan |
| D4 | Cache du sujet : 10 s en mémoire, 50 s dans Valkey | Validée avec le plan |
| D5 | Audit par middleware, sans consommation d'événements | Validée avec le plan |
| D6 | Table `organization.institution_email_domain` | Validée avec le plan |
| D7 | Portée de `supervisor` et `depositor` | Validée avec le plan (Q4) |
| D8 | Numéro d'étudiant chiffré par l'application (AES-GCM) | Validée avec le plan ; à confirmer par l'AIPD |
| D9 | Événements de connexion conservés 1 an par Keycloak | Validée avec le plan |
| D10 | Tâches planifiées : `BackgroundService` et verrou consultatif | Validée avec le plan |
| D11 | Playwright reporté à l'itération 02 | Validée avec le plan |
| D12 | `updateAffiliation` ajoutée, `listPublicOrganizations` avancée en 01 | Validée avec le plan (Q4) |

| Hypothèses | Statut |
|---|---|
| H1 (échéance de l'affiliation automatique) | Retenue ; à valider par la MOA (atelier D-4) |
| H2 à H7 | Retenues ; à valider par la MOA |

| Question | Réponse |
|---|---|
| Q1 — branche d'intégration | **Tranché (2026-12-25)** : `main` est la branche par défaut. `develop` reste la branche d'intégration (recommandation du plan, la branche de l'itération en part) ; elle est ajoutée aux déclencheurs de `ci.yml` en Task 17. Le sort de `master` relève de l'utilisateur |
| Q2 — machine de recette | **Tranché (2026-12-25)** : le poste actuel (Docker dans WSL2, 8 Go de mémoire). Conséquences à traiter en Task 17 : HTTPS par autorité locale de Caddy, consommation mémoire à mesurer, accès de la MOA à organiser ; la recette n'est pas jouée en conditions réseau réelles |
| Q3 — accord du client sur l'usage de l'IA (D-7) | **Levé (2026-12-25)** : accord acquis, déclaré par l'utilisateur |
| Q4 — D7 et D12 | Validées avec le plan (voir plus haut) |
| Q5 — Docker sur le poste | Constat du 2026-12-25 : Docker 28.5.2 répond dans WSL2, sans conteneur actif. Utilisable pour les tests d'intégration ciblés |

## Validations attendues

Section « Tests et validations » du plan : `[V-CONTRAT]`, `[V-BACK]`, `[V-INT]`, `[V-WEB]`, licences, secrets. Un test d'intégration non exécuté n'est réputé passé qu'après une CI verte sur la branche.

## Avancement Task 1

Note créée ; `realisation/README.md` complété (section de l'itération, statut).

## Avancement Task 2

Rédigée par l'orchestrateur. Contrats v0.3 : 91 opérations (25 dues en 01), 30 événements, 47 codes d'erreur. `currentIteration` reste à 0 jusqu'à la Task 11.

Écarts au plan :

| Écart | Raison |
|---|---|
| `403` ajouté à `getOrganizationUnitHistory`, `getMyProfile`, `updateMyProfile`, `requestAffiliation` ; `422` à `confirmRoleAssignments` | Réponses réelles non déclarées (hors portée, compte suspendu sans rôle `reader`, liste vide) : le test des codes de réponse de la Task 5 les aurait signalées |
| `updateAffiliation` sans `If-Match` | Le plan ne prévoit ni 412 ni 428 et l'affiliation n'a pas de lecture unitaire : exception ajoutée au Guide A6 avec `updateDiscipline` |
| Composants de réponse `PreconditionRequired` et `ServiceUnavailable` créés | Nécessaires aux réponses 428 et 503 |
| DAT §7 non modifié | Seul le §8.1 décrit les types de parents |
| DAT §8.2 : `end_date` et unicité partielle ajoutées à `affiliation_request` | Alignement sur l'OpenAPI et la RG-036 |
| DAT §8 : le mécanisme de chiffrement de `diffusion_authorization.signed_by` reste à fixer en 03 | D8 ne porte que sur le numéro d'étudiant |

Outillage : `pnpm` n'est pas dans le PATH du poste ; `corepack pnpm` seul ne suffit pas, car les scripts imbriqués appellent `pnpm`. Validations web jouées avec un lanceur temporaire hors du dépôt.

Vérifications (2026-12-25, poste local) : lint OpenAPI valide (29 avertissements `operation-4xx-response`) ; `schema.d.ts` régénéré, second passage identique ; build backend 0 avertissement, format conforme, 245 tests hors intégration verts ; web : lint, format, typecheck, 13 tests et build verts.

## Avancement Task 3

Rédigée par l'orchestrateur : `realisation/docs/recette/iteration-01.md` (71 CT : 57 automatiques, 14 manuels) et `matrice-tracabilite.md` (44 critères d'acceptation, US-001 à US-016).

- Chaque critère a au moins un CT, contrôlé par script à partir des spécifications, sauf US-015.2 et US-015.3 (suspensions automatiques), reportés en 06 comme prévu au périmètre.
- Les noms de tests cités sont **prévus** : ils sont alignés sur le code à chaque groupe.
- **US-007.1** : aucune opération de l'itération n'est ouverte à `validator` ; la révocation est prouvée avec `institution-admin`.
- **US-009.3** : le critère prévoit un second facteur « proposé en option » au lecteur, qu'aucune tâche ne réalisait. Décision de l'utilisateur (2026-12-25) : lien dans « Mon compte », ajouté à la Task 16 (Step 2) et au CT de « Mon compte ».

## Avancement Task 4

Livré le 2026-12-25 : realm avec MFA par élévation (`browser-pnmt`, `acr.loa.map`), client `pnmt-api-admin`, durées des liens, liste de mots de passe refusés (46 146 entrées, SecLists 2026.2, MIT), événements conservés 1 an ; `KeycloakFixture` et 20 tests `Identity`.

**Critère d'arrêt non déclenché** : `acr=pwd` avant élévation, `acr=mfa` dès le premier enrôlement TOTP, conservé après deux rafraîchissements successifs. Le repli n'est pas appliqué.

**Preuve locale (WSL2, Keycloak 26.8.4) ; la CI reste à passer.** `Category=Integration` : 26/26 (dont 20 `Identity`, environ 45 s) ; `dotnet build -c Release` : 0 avertissement ; `dotnet format` conforme ; 245 tests hors intégration verts. `docker compose config` monte la liste au bon chemin ; le Compose lui-même n'a pas été démarré.

Écarts au plan :

| Écart | Raison |
|---|---|
| Défaut de l'itération 00 corrigé : `default-roles-pnmt` déclaré dans `roles.realm` | Les rôles `reader` et `depositor` du bloc `defaultRole` étaient ignorés à l'import : un compte inscrit n'avait aucun rôle applicatif (RG-020) |
| `otpPolicyLookAheadWindow: 1` ajouté | L'import donnait 0 (aucune tolérance d'horloge) au lieu de la valeur par défaut de Keycloak |
| Portée `kc-admin-api` déclarée et attribuée à `pnmt-api-admin` | Sans elle, l'API d'administration de Keycloak 26.8 répond `401` au compte de service |
| `query-groups` présent dans le jeton du compte de service | Composition native de `view-users` |
| US-008 : mot de passe demandé après la vérification du courriel, pas sur le formulaire d'inscription | Comportement de Keycloak 26.8 avec `verifyEmail` ; la règle est bien affichée et appliquée. Les CT manuels doivent suivre ce parcours |
| Fichiers de test en plus (`KeycloakTestGroup`, `Poll`, `TestAccount`, `KeycloakBrowser`, `KeycloakPage`, `TotpDevice`) | Règle d'analyse « un type par fichier » |
| Variable ajoutée aussi au README de `local-dev` | Un `.env` existant sans elle empêche `docker compose` de démarrer |

**Points relevés à la Task 4** :

- Réinitialisation : le flux intégré *reset credentials* laissait un compte déjà enrôlé ajouter un nouveau TOTP à partir du seul lien reçu par courriel (RG-019). **Arbitré (2026-12-25) et corrigé** par la revue 1 (REV-01-001, voir « Corrections de revue »).
- Non corrigé, hors plan : Keycloak bloque aussi un compte 60 s après deux échecs espacés de moins d'une seconde (réglage par défaut `quickLoginCheckMilliSeconds`, inchangé).

Non vérifié : parcours dans un navigateur réel et avec une application TOTP sur téléphone, console de compte Keycloak (second facteur optionnel d'un `reader`), envoi réel des événements au-delà de l'échec de connexion, expiration effective d'un lien après 30 minutes (durée lue dans le jeton du lien).

## Corrections de revue

### Groupe 1 — revue 1 (`realisation/docs/revues/iteration-01-g1-revue-1.md`)

| Point | Correction |
|---|---|
| REV-01-001 | **Décision de l'utilisateur (2026-12-25)** : la réinitialisation ne change que le mot de passe ; la perte du second facteur passe par un administrateur. RG-021, Sécurité §11 et recette mises à jour (orchestrateur). Retrait par la console Keycloak en 01 ; une action dans le back-office demanderait une nouvelle opération au contrat, à étudier plus tard. Realm : flux `reset-credentials-pnmt` sans étape OTP, lié par `resetCredentialsFlow`. Tests : `US010_password_reset_never_replaces_an_enrolled_second_factor` (avec et sans `acr_values=mfa` à la demande) et `US010_password_reset_changes_the_password_of_an_account_without_second_factor` ; avec l'ancien flux, le premier échoue sur le formulaire d'enrôlement TOTP. La session issue du lien porte `acr=pwd` ; une action `CONFIGURE_TOTP` depuis elle redemande le mot de passe puis le code |
| REV-01-002 | `RealmTests` vérifie les deux `loa-max-age` (28800) et `ssoSessionMaxLifespan`, puis `failureFactor`, `waitIncrementSeconds`, `maxFailureWaitSeconds` et le blocage non permanent ; `US008_registration_refuses_the_email_as_password` ajouté. Les trois dégradations (jouées sur une copie) font chacune échouer un test |
| REV-01-003 | DAT §8.2 aligné sur Sécurité §3.1 |
| REV-01-004 | `id` fixe pour le client `pnmt-api` dans le realm (`8f0c2b6e-4d1a-4c57-9a3e-2b7d5e91c604`), honoré à l'import par Keycloak 26.8.4 ; droits de `pnmt-api-admin` inchangés. Test `Admin_service_account_can_assign_an_api_role`. La Task 10 devra reprendre cet identifiant (constante ou configuration, à fixer alors) |
| REV-01-005 | `x-abac` de `assignRole` et `revokeRole` complétés |
| REV-01-006 | `access.affiliation-changed.v1` : valeur `updated` ajoutée (statut ou date de fin modifiés) |
| REV-01-007 | Guide A8 : une seule exigence `RequireUsableRole(...)` |

Vérifications après correction (2026-12-25, WSL2, Keycloak 26.8.4 ; la CI reste à passer) : `Identity` 27/27, `Category=Integration` 33/33 ; sous Windows, build Release 0 avertissement, format conforme, 245 tests hors intégration verts.

### Groupe 1 — revue 2 (`realisation/docs/revues/iteration-01-g1-revue-2.md`, verdict Conforme)

Les sept points de la revue 1 sont levés. Trois points mineurs, traités par l'orchestrateur sans nouveau tour :

| Point | Suite |
|---|---|
| REV-01-008 | **Reporté en Task 10**, consigné au plan et dans les limites : une session par mot de passe seul ouvre les pages d'enrôlement WebAuthn et des codes de secours d'un compte enrôlé. Sans effet sur `acr=mfa`, que seul le TOTP donne |
| REV-01-009 | Sécurité §11 : la limite cite aussi le compte dont le facteur vient d'être retiré |
| REV-01-010 | CT-01-040 et CT-01-044, Task 10 du plan et en-têtes de version complétés |

### Correction CI : gitleaks (2026-12-25)

- **Constat** : le job `security` échoue sur la PR, règle `generic-api-key`, `RealmTests.cs` ligne 15 (commit `f6860c8`).
- **Cause** : faux positif. La valeur est l'UUID du client Keycloak `pnmt-api` (REV-01-004), un identifiant sans valeur d'authentification.
- **Correction** : exclusion limitée à cette valeur exacte dans `.gitleaks.toml`. Renommer la constante n'aurait pas suffi : gitleaks analyse aussi les commits déjà poussés.

## Etat constate

## Limites restantes

- Actions Keycloak `webauthn-register` et `CONFIGURE_RECOVERY_AUTHN_CODES` encore actives (REV-01-008), à désactiver en Task 10.
- Recette sur le poste de développement (Q2) : pas de conditions réseau réelles.

## Decision de sortie
