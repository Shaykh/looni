# Iteration 01 - Referentiel et identite

> Statut : **validé (Gate 4, démarrage demandé par l'utilisateur le 2026-12-25)** · Rédigé le 2026-12-24 avec l'aide de l'IA, à relire.

**Goal:** Un administrateur national enregistre un établissement, son administrateur le structure et y habilite des comptes avec une portée, et tout utilisateur se connecte de façon sécurisée, le tout tracé au journal d'audit et démontrable en recette.
**Architecture:** Premiers modules métier du monolithe (`Organization`, `Access`, `Audit`, `Notification` minimal) sur les building blocks de l'itération 00 ; remplacement des politiques « refus systématique » par la résolution réelle du sujet (DAT §12) ; Keycloak pour l'authentification, PostgreSQL pour les portées.
**Tech Stack:** .NET 10, EF Core + Npgsql (migrations), Wolverine, FluentValidation, HybridCache + Valkey, Keycloak 26 (API d'administration REST), MailKit ; React + Vite, TanStack Query, oidc-client-ts, React Hook Form + Zod ; Next.js, Auth.js ; Docker Compose (recette).
**Reference executable:** `realisation/` ; contrats : `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/keycloak/realm-pnmt-dev.json`, `PNMT-CI-Securite.md` (§2, §3, §5 à §11, §13), `PNMT-CI-Specifications-Fonctionnelles-Referentiel-Habilitations.md` (RG-001 à RG-039, US-001 à US-016), `PNMT-CI-Specifications-Fonctionnelles-Pilotage-Preservation.md` (RG-250 à RG-252), DAT §5 à §8.2, §12, §14 à §16, Guide A1 à A14, B1 à B7.

## Analyse de l'iteration 00

**Livré, sur quoi s'appuyer** : solution de 32 projets, règles d'architecture testées, `Result` et problem+json, registre des 35 politiques, publication d'événements par l'Outbox (atomicité prouvée en CI), couverture progressive du contrat, monorepo web et client API généré, CI verte (PostgreSQL, RabbitMQ et RustFS réels).

**Limites volontaires qui deviennent le point de départ**

| Constat de l'itération 00 | Traité en |
|---|---|
| Aucune table métier, aucun `DbContext` de module, aucune migration | Task 5, 6, 7, 8 |
| Les 35 politiques refusent tout (`NotImplementedPolicyRequirement`) | Task 8 (9 politiques) |
| Wolverine ne découvre que les handlers de l'assembly hôte | Task 5 |
| 401/403 sans corps problem+json | Task 5 |
| `actorUserId` reprend le `sub` Keycloak | Task 8 |
| File de rejet non nommée `<file>.dlq` (DAT §6) | Task 12 |
| MFA absente du realm ; claims jamais vérifiés sur un Keycloak réel | Task 4 |
| Frontaux sans authentification ni appel à l'API | Task 14 à 16 |
| Aucun environnement déployé ; images et Compose non éprouvés (D8) | Task 17 |

**Leçons appliquées**
- La CI dispose de Docker : toute preuve qui en dépend est écrite comme test d'intégration joué en CI, sans attendre le poste local.
- Les hypothèses sur un outil tiers (Wolverine, MinIO) ont coûté des reprises : l'inconnue principale de cette itération, la MFA Keycloak, est levée **en premier** (Task 4), avec un critère d'arrêt.
- Les commits de l'itération 00 ne sont que sur `develop` ; `main` et `master` existent toutes deux et en sont restées au cadrage (`f1df48a`). Or `ci.yml` (sur push) et `images.yml` ne visent que `main` et les tags `v*` : voir Q1.

## Objectif

Rendre réels le référentiel organisationnel, les comptes, les rôles avec portée et les affiliations, de sorte que l'itération 02 n'ait plus qu'à demander « ce sujet peut-il agir sur cette unité ? » pour ouvrir le dépôt.

## Perimetre

**Inclus**
- **Référentiel** : établissements, unités, historique, paramétrage, disciplines (US-001 à US-005, US-016).
- **Identité** : MFA, inscription, réinitialisation, blocage après échecs (US-008 à US-010).
- **Habilitations** : comptes de gestion et prestataires, affectations avec portée, révocation, suspension, confirmation manuelle d'affectations (US-006, US-007, US-014 ; US-015 : opération `confirmRoleAssignments` seulement).
- **Affiliations** : automatique, manuelle, implicite, échéance (US-011, US-012) ; profil (US-013).
- **Autorisation** : POL-001 à POL-008 et POL-034, garde et filtre de portée.
- **Audit** : écriture seule.
- **Notification** : module minimal, courriels exigés par US-006, US-011 et US-012.
- **Écrans** : back-office « Référentiel » et « Utilisateurs » ; portail « Mon compte ».
- **Environnement de recette** provisoire (D-1) et jeu de démonstration fictif.

**Exclus**

| Sujet | Itération |
|---|---|
| Consultation du journal d'audit (US-100), import des événements de connexion Keycloak, paramètres généraux (US-099) | 06 |
| Revue semestrielle automatique et suspension après 90 jours (US-015, RG-024, RG-025) | 06 |
| Fédération SSO (US-017) ; centre de notifications (US-103) | 08 |
| Contrôle « un `library-manager` et un `validator` actifs » au dépôt (RG-008) ; types documentaires | 02 |
| Résumé quotidien des notifications (RG-253) et gabarits du circuit | 03 |
| Fermeture de l'accès SFTP d'un prestataire échu (US-014) | 05 |
| Playwright (D11) ; limitation de débit du portail | 02 ; 04 |
| Option « rester connecté » du portail (décision du 2026-12-29) | 04 |

### Choix de cadrage

| # | Décision | Justification |
|---|---|---|
| D1 | **MFA par élévation (« step-up »)** : connexion au niveau 1 (mot de passe), puis, si `/me` renvoie un rôle sensible et que `acr` ≠ `mfa`, le back-office relance l'authentification avec `acr_values=mfa` ; Keycloak impose alors le TOTP, avec enrôlement si nécessaire | Mécanisme documenté par Keycloak (condition *Level of Authentication* + *ACR to LoA Mapping*). Alternative écartée : condition sur le rôle dans le flux Keycloak, qui duplique la liste des rôles sensibles. L'API reste seule juge : contourner le front ne donne aucun droit |
| D2 | **Rôle utilisable** = affectation active en base **et** (rôle non sensible **ou** `acr=mfa`). Refus `auth.mfa-required` si la MFA est le seul obstacle, sinon `access.denied` | Un même compte peut être `depositor` et `validator` : sans second facteur il garde ses droits de déposant (RG-019) |
| D3 | **PostgreSQL fait foi pour les rôles** ; ils sont recopiés vers Keycloak par message durable idempotent. Activation, suspension et désactivation bloquent l'API dès la base, puis Keycloak par le même message | Sécurité §8 ; aucune transaction ne couvre PostgreSQL et Keycloak |
| D4 | **Cache du sujet : 10 s en mémoire locale, 50 s dans Valkey**, invalidé à chaque changement | US-007 exige 60 s au plus. Deux niveaux à 60 s pourraient se cumuler jusqu'à 120 s |
| D5 | **Audit par middleware** : `[Audited]` émet un message local durable `RecordAuditEntry`, dans la transaction de la commande, traité par le module Audit. Audit ne consomme plus les événements d'intégration | Les événements ne portent ni IP, ni agent, ni avant/après ; garder les deux voies créerait des doublons. Le message reste dans PostgreSQL et ne transite pas par RabbitMQ (données personnelles) |
| D6 | **Domaines de courriel dans une table dédiée** `organization.institution_email_domain` (clé primaire = domaine) | Une colonne `text[]` ne permet pas à la base de garantir l'unicité (RG-007) en cas de saisies simultanées |
| D7 | **Portée des rôles `supervisor` et `depositor`** : nulle si issue de l'inscription ; obligatoire si attribuée par un `institution-admin`, sans restreindre le droit lui-même | Sécurité §3.1 se contredit (portée nulle réservée à `national-admin` et `reader`, mais `supervisor` « sans portée »), et RG-020 donne `depositor` à tout inscrit. La portée sert ici à savoir qui peut voir et révoquer l'affectation |
| D8 | **Numéro d'étudiant chiffré par l'application** (AES-GCM, clé en configuration secrète) au lieu de `pgcrypto` | La clé n'apparaît ni dans les requêtes SQL ni dans leurs journaux ; écart au DAT §8, à confirmer par l'AIPD |
| D9 | **Événements de connexion conservés 1 an par Keycloak**, importés dans l'audit en 06 | Satisfait la journalisation (US-009, RG-026) sans perte d'historique ; l'import n'a d'usage qu'avec l'écran d'audit |
| D10 | **Tâches planifiées** : `BackgroundService` du profil `background`, verrou consultatif PostgreSQL | Quatre traitements quotidiens ne justifient pas un ordonnanceur ; le verrou évite la double exécution |
| D11 | **Playwright reporté à l'itération 02** ; en 01, axe dans Vitest et campagne manuelle | Le premier parcours transverse (dépôt) arrive en 02 ; le flux MFA est prouvé par test d'intégration (Task 4). Limite : axe sous jsdom ne contrôle pas les contrastes |
| D12 | **Deux ajouts au contrat** : `updateAffiliation` (nouvelle opération) et `listPublicOrganizations` avancée de 04 à 01 | RG-035, RG-038 et POL-007 prévoient de modifier ou révoquer une affiliation, mais aucune opération ne le permet ; le portail doit lister les établissements pour une demande d'affiliation |

### Hypotheses a valider

| # | Hypothèse | Portée |
|---|---|---|
| H1 | L'année universitaire N/N+1 commence le 1er septembre N ; l'affiliation automatique expire le 31 octobre N+1 (inscription en décembre 2026 → 31/10/2027) | RG-035 est ambiguë |
| H2 | Un `institution-admin` ne voit, sur un compte partagé, que les affectations et affiliations de sa portée ; il ne peut suspendre un compte qui porte un rôle de gestion hors de sa portée | Non précisé |
| H3 | Unicité des noms, sigles et codes sans tenir compte de la casse | RG-001, US-016 |
| H4 | Le lien d'activation d'un compte créé par un administrateur est valable 72 h | Non précisé |
| H5 | Déplacer une unité vers un autre établissement exige les deux dans la portée, donc de fait `national-admin` | RG-004 |
| H6 | Un compte sans rôle ni affiliation dans un établissement est invisible de son `institution-admin` : le titulaire demande d'abord une affiliation | Conséquence de `x-abac` de `listUsers` |
| H7 | La politique de diffusion par défaut d'un établissement ne comporte pas d'embargo (`422`) | RG-006 |

## Livrables

| Livrable | Chemin cible | Resultat attendu |
|---|---|---|
| Contrats v0.3 | `docs/`, `PNMT-CI-*.md` | 91 opérations dont 25 dues en 01 ; 30 événements ; 47 codes d'erreur |
| Realm avec MFA | `docs/keycloak/realm-pnmt-dev.json` | Jeton `acr=mfa` après TOTP, prouvé en CI |
| Modules | `realisation/src/backend/src/Modules/{Organization,Access,Audit,Notification}/` | 25 opérations, migrations, événements, courriels |
| Autorisation | `Pnmt.Infrastructure.Common/Security/`, module `Access` | 9 politiques réelles, garde et filtre de portée |
| Commandes d'exploitation | `Pnmt.Api` : `--migrate`, `--bootstrap-admin`, `--seed-demo` | Installation reproductible sur base vide |
| Back-office | `realisation/src/web/apps/backoffice/` | Connexion, Référentiel, Utilisateurs |
| Portail | `realisation/src/web/apps/portal/` | Connexion, inscription, Mon compte |
| Recette | `realisation/deploy/recette/`, `realisation/docs/deployment/recette.md` | Environnement HTTPS installé depuis des images taguées |
| Cahier et matrice | `realisation/docs/recette/iteration-01.md`, `matrice-tracabilite.md` | Un CT au moins par critère d'acceptation |

## Taches principales

> Chemins abrégés : `BB/` = `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/` ; `M/` = `realisation/src/backend/src/Modules/` ; `T/` = `realisation/src/backend/tests/` ; `W/` = `realisation/src/web/`.
> `[V-BACK]`, `[V-INT]`, `[V-WEB]`, `[V-CONTRAT]` renvoient aux commandes de « Tests et validations ».

### Task 1: Initialiser la trace de realisation de l'iteration 01

**Files:**
- Create: `realisation/docs/implementation-notes/iteration-01.md`
- Modify: `realisation/README.md`

- [x] **Step 1: Créer la note de réalisation**

Sections : Décisions initiales (D1 à D12, H1 à H7 avec leur statut de validation, réponses à Q1 à Q5), Validations attendues, une section « Avancement Task N » par tâche, Etat constate, Limites restantes, Decision de sortie. Consigner la référence de base (`git rev-parse HEAD`) sur la branche `iteration-01/referentiel-identite`, créée par l'utilisateur depuis la branche retenue en Q1.

- [x] **Step 2: Compléter `realisation/README.md`**

Section « Iteration 01 - Referentiel et identite » (contrats cités en tête de ce plan) et ligne de statut « En cours ».

- [x] **Step 3: Vérifier**

Run: `git status --short`
Expected: la note créée et le README modifié, rien d'autre.

### Task 2: Aligner les contrats (v0.3)

Le contrat d'abord (Guide C3) : cette tâche corrige toutes les divergences relevées avant le code.

**Files:**
- Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `PNMT-CI-Securite.md`, `PNMT-CI-Architecture-Technique.md`, `PNMT-CI-Guide-Conception-Technique.md`, `PNMT-CI-Specifications-Fonctionnelles-Referentiel-Habilitations.md`
- Modify: `realisation/contract-coverage.json`, `BB/../Pnmt.SharedKernel/ErrorCodes.cs`, `ErrorCategory.cs`, `BB/Http/ProblemDetailsMapping.cs`, `W/packages/ui/src/errors.fr.ts`, `W/packages/api-client/src/schema.d.ts` (généré)

- [x] **Step 1: OpenAPI v0.3**

| Opération ou schéma | Correction |
|---|---|
| `getOrganizationUnit`, `getInstitutionSettings`, `getUser` | En-tête de réponse `ETag` ; de même sur la réponse des modifications correspondantes |
| `updateUser` | Paramètre `IfMatch` ; réponses 409, 412, 422, 428 |
| `updateOrganizationUnit`, `updateInstitutionSettings` | Réponses 409 et 428 ; 404 sur `updateInstitutionSettings` |
| `createOrganizationUnit` | Réponse 409 (nom déjà pris sous le même parent) |
| `updateDiscipline` | Réponses 409 et 422 ; description : pas d'`If-Match` (référentiel national sans lecture unitaire) |
| `createUser` | Réponse 503 (fournisseur d'identité indisponible) |
| `assignRole` | Réponse 422 ; `revokeRole` : réponse 409 (RG-027) |
| `requestAffiliation` | Réponse 422 ; `decideAffiliationRequest` : 422 ; `listAffiliationRequests` : 403 |
| `OrganizationUnitUpdate` | Ajout de `city` et `website` (établissement racine uniquement) |
| `AffiliationRequest` | Ajout de `institutionName`, `comment`, `endDate`, `reason` ; description de `studentNumber` : renvoyé uniquement à l'`institution-admin` de l'établissement (RG-039) |
| `Affiliation` | Ajout de `id` (absent si `source = role`, affiliation calculée) |
| `MyProfile` | Ajout de `affiliationRequests` (critère US-013) |
| **`updateAffiliation`** (nouvelle) | `PATCH /api/backoffice/v1/users/{userId}/affiliations/{affiliationId}`, POL-007, `x-abac: Etablissement dans la portee`, corps `{ status?, endDate?, revoked?, reason }`, réponses 200 (`Affiliation`), 403, 404, 422 |

- [x] **Step 2: Catalogue d'événements v0.3**

- Nouvel événement **`access.affiliation-request-decided.v1`** (producteur Access, consommateur Notification) : `requestId`, `userId`, `institutionId` (uuid, internal), `decision` (string, internal : `approved`, `rejected`). Aujourd'hui un refus n'émet rien, alors que US-012 exige d'en notifier le demandeur ; le motif n'est pas dans le payload, le consommateur le relit par `IAccessModule`.
- Consommateur `Audit` retiré des événements `access.*` et `rights.*`, avec un renvoi à Sécurité §10 (D5).

- [x] **Step 3: Documents de la racine**

- **Sécurité** : §3.1 portée nulle admise pour `depositor` et `supervisor` (D7) ; §9 `IScopeGuard` renvoie un `Result` (pas d'exception), nom de table `unit_closure` ; §10 audit par middleware (D5), événements Keycloak conservés 1 an puis importés en 06 (D9) ; §6 POL-007 cite `updateAffiliation`.
- **DAT** : §7 et §8.1 types de parents alignés sur RG-002 (aujourd'hui divergents : le DAT autorise un laboratoire sous une filière, RG-002 non) ; table `institution_email_domain` (D6) ; §8 chiffrement (D8) ; §12 cache 10 s + 50 s (D4) et rôle utilisable (D2) ; §19 paquets ajoutés en Task 5 et 12.
- **Guide** : A4 signature unique `await scope.CheckAsync(unitId, ct)` → `Result` ; un handler ne modifie un agrégat qu'après le dernier contrôle (Wolverine enregistre les changements suivis même si le handler renvoie un échec) ; A6 exception `updateDiscipline` ; A7 codes ci-dessous.
- **Spécifications** : contrats de US-012 complétés (`updateAffiliation`, nouvel événement) ; H1 inscrite sous RG-035.

- [x] **Step 4: Codes d'erreur (18 ajouts, total 47)**

| HTTP | Codes |
|---|---|
| 403 | `user.self-change-forbidden` |
| 404 | `organization.not-found`, `discipline.not-found`, `user.not-found`, `user.role-assignment-not-found`, `affiliation.not-found`, `affiliation.request-not-found` |
| 409 | `organization.duplicate`, `organization.has-active-children`, `organization.email-domain-taken`, `discipline.duplicate-code`, `user.duplicate-email`, `user.last-national-admins`, `user.role-already-assigned`, `affiliation.request-pending`, `affiliation.request-already-decided` |
| 422 | `organization.invalid-move` |
| 503 | `identity.unavailable` (nouvelle catégorie `Unavailable`) |

Reporter à l'identique dans Guide A7, `ErrorCodes.cs` et `errors.fr.ts`.

- [x] **Step 5: Couverture**

`contract-coverage.json` : `updateAffiliation` = 1, `listPublicOrganizations` = 1. `currentIteration` reste à 0 jusqu'à la Task 11, pour garder une CI verte entre les groupes.

- [x] **Step 6: Vérifier**

Run: `[V-CONTRAT]`, puis `[V-BACK]` et `[V-WEB]`
Expected: lint sans erreur ; `schema.d.ts` régénéré et stable ; tests de contrat verts avec 91 opérations et 47 codes.

### Task 3: Rediger le cahier de recette

**Files:**
- Create: `realisation/docs/recette/iteration-01.md`, `realisation/docs/recette/matrice-tracabilite.md`

- [x] **Step 1: Cas de test**

Format `CT-01-xxx` de la méthode projet. Au moins un CT par critère d'acceptation de US-001 à US-014 et US-016 (US-015 : confirmation manuelle), plus les refus par rôle, par portée et sans MFA. Type **Auto** (test nommé `USxxx_…`) dès qu'un test d'intégration suffit ; **Manuel** pour l'ergonomie, les courriels, l'enrôlement TOTP sur téléphone, les trois tailles d'écran (QUA-001) et le parcours REC-001 de bout en bout.

- [x] **Step 2: Critères non prouvables en 01**

Les inscrire dans la matrice, statut « Partiel », avec l'itération qui les solde :

| Critère | Prouvé en 01 | Soldé en |
|---|---|---|
| US-001 : visible dans la navigation publique dès un document publié | Présence dans `listPublicOrganizations` | 04 |
| US-002 : nouveau nom affiché sur un document rattaché | Nom à jour dans le référentiel | 02 |
| US-003 : laboratoires proposés dans les thèses | Création et liste filtrée par type | 02 |
| US-005 : circuit appliqué et figé à la soumission | Paramétrage enregistré | 03 |
| US-006 : le validateur ne voit que les documents de son UFR | Garde et filtre de portée (tests) | 03 |
| US-012 : accès aux contenus `institution` | Affiliation active | 03 |
| US-014 : accès SFTP désactivé ; le prestataire ne voit que ses lots | Connexion refusée à échéance | 05 |
| US-015 : revue semestrielle, suspensions | Confirmation manuelle | 06 |
| US-016 : discipline désactivée conservée sur les documents et facettes | Discipline inactive absente de la saisie | 02, 04 |

- [x] **Step 3: Vérifier**

Expected: chaque US du périmètre a au moins un CT ; aucun critère d'acceptation absent de la matrice.

### Task 4: Mettre en place l'identite Keycloak et prouver la MFA

**Files:**
- Modify: `docs/keycloak/realm-pnmt-dev.json`, `docs/keycloak/README.md`, `realisation/infra/local-dev/docker-compose.yml`, `.env.example`
- Create: `docs/keycloak/password-blacklist.txt`, `T/Pnmt.IntegrationTests/Fixtures/KeycloakFixture.cs`, `T/Pnmt.IntegrationTests/Identity/{RealmTests,StepUpTests,AccountSecurityTests}.cs`

- [x] **Step 1: Realm**

- Flux `browser-pnmt` : cookie ; sous-flux LoA 1 (formulaire mot de passe) ; sous-flux LoA 2 (formulaire OTP requis). *Max Age* des deux niveaux = 28800 s (durée maximale de session), sinon `acr` retombe à 0 en cours de session. Attribut `acr.loa.map` : `{"pwd":1,"mfa":2}`.
- Client confidentiel `pnmt-api-admin` : compte de service, rôles `realm-management` limités à `manage-users`, `view-users`, `query-users` ; secret `${PNMT_KC_ADMIN_CLIENT_SECRET}` résolu à l'import.
- `actionTokenGeneratedByUserLifespan` = 1800 (RG-021 : 30 min) ; `actionTokenGeneratedByAdminLifespan` = 259200 (H4).
- `passwordPolicy` complétée par `passwordBlacklist(password-blacklist.txt)` (RG-020 « non compromis ») ; liste issue d'une source sous licence libre, provenance et licence consignées.
- `eventsEnabled`, `eventsExpiration` = 31536000, `adminEventsEnabled` (D9).

- [x] **Step 2: Fixture et tests d'intégration (joués en CI)**

Conteneurs Keycloak 26.8.4 (même image que le Compose, realm du dépôt importé) et Mailpit ; navigation par `HttpClient` avec cookies (formulaires HTML), calcul TOTP dans le test.
- `RealmTests` : jeton d'un compte vérifié contenant `sub`, `email`, `email_verified`, `resource_access.pnmt-api.roles`, `acr`, audience `pnmt-api` ; les substitutions natives `${client_id}` ne sont pas altérées par l'import.
- `StepUpTests` : sans `acr_values`, `acr` ≠ `mfa` et aucun OTP demandé ; avec `acr_values=mfa`, enrôlement TOTP imposé puis `acr=mfa` ; `acr` conservé après rafraîchissement du jeton ; session déjà ouverte : seul l'OTP est demandé.
- `AccountSecurityTests` : mot de passe de 8 caractères ou de la liste refusé ; blocage après 5 échecs et événement enregistré ; message de réinitialisation identique pour un courriel connu et inconnu ; lien déjà utilisé refusé.

- [x] **Step 3: Vérifier**

Run: `[V-INT]` filtré sur `FullyQualifiedName~Identity`
Expected: tous les tests passent en CI.

> **Critère d'arrêt** : si `acr=mfa` n'est pas obtenu dès le premier enrôlement, ou s'il est perdu au rafraîchissement, s'arrêter et présenter les constats à l'orchestrateur. Repli : flux conditionné par un rôle composite `mfa-required` porté par les cinq rôles sensibles.

> **Point d'arrêt — groupe 1 (tâches 1 à 4)**

### Task 5: Completer le socle applicatif

**Files:**
- Modify: `BB/Messaging/MessagingSetup.cs`, `BB/Http/GlobalExceptionHandler.cs`, `BB/Security/AuthorizationSetup.cs`, `Pnmt.Api/Program.cs`, `Pnmt.Workers/Program.cs`, `Directory.Packages.props`, `.config/dotnet-tools.json`, `T/Pnmt.ContractTests/ContractCoverage.cs`
- Create: `BB/Persistence/{ModuleDbContextSetup,MigrationRunner,UniqueViolation}.cs`, `BB/Http/ProblemAuthorizationResultHandler.cs`, `T/Pnmt.IntegrationTests/Fixtures/ApiFixture.cs`

- [x] **Step 1: Persistance**

- `AddModuleDbContext<T>(schema)` : `AddDbContextWithWolverineIntegration` (comme `MessagingHostFixture`), `snake_case`, historique `__ef_migrations` dans le schéma du module.
- `Pnmt.Api --migrate` : applique les migrations dans l'ordre Organization, Access, Audit, Notification, puis s'arrête. Jamais au démarrage normal. L'extension `citext` est créée par migration, pas seulement par `init.sql`.
- `UniqueViolation` : traduit une violation d'unicité PostgreSQL en `Result` 409, par nom de contrainte.
- Paquets : `Microsoft.EntityFrameworkCore.Design` ; outil local `dotnet-ef`.

- [x] **Step 2: Bus et validation**

- `Discovery.IncludeAssembly` pour les 12 modules, dans les deux hôtes.
- Les files RabbitMQ ne sont écoutées que par le profil `background` des workers. Un événement publié par l'API part vers RabbitMQ même si son handler est présent dans le processus.
- `WolverineFx.FluentValidation` (même version que Wolverine) ; `ValidationException` → 422 `validation.failed` avec `errors` par champ en camelCase.

- [x] **Step 3: HTTP**

- `IAuthorizationMiddlewareResultHandler` : 401 `auth.required`, 403 `access.denied` ou `auth.mfa-required`, en problem+json avec `traceId`.
- CORS limité aux origines configurées (`Pnmt:Cors:Origins`), `ETag` et `Location` exposés.
- Test de couverture étendu aux **codes de réponse** : ceux déclarés par l'endpoint = ceux du contrat, 401 et 500 exceptés (Guide A6, non vérifié jusqu'ici).

- [x] **Step 4: Fixture API**

`ApiFixture` : conteneurs existants, base migrée par `--migrate`, jetons signés par une clé de test (rôles, `acr`, `sub` au choix), remise à zéro des données entre classes.

- [x] **Step 5: Vérifier**

Run: `[V-BACK]` puis `[V-INT]`
Expected: tests verts, dont : 401 sans jeton en problem+json ; commande invalide → 422 ; événement publié par l'API traité **une seule fois**, par le worker ; écart volontaire de code de réponse détecté.

### Task 6: Implementer le journal d'audit (ecriture)

**Files:**
- Create: `BB/Auditing/{AuditedAttribute,IAuditContext,RecordAuditEntry,AuditMiddleware}.cs`
- Create: `M/Audit/Pnmt.Audit/{Domain/AuditEntry.cs,Application/RecordAuditEntryHandler.cs,Infrastructure/AuditDbContext.cs,Infrastructure/Migrations/}`
- Test: `T/Pnmt.IntegrationTests/Audit/AuditTrailTests.cs`

- [x] **Step 1: Middleware**

`[Audited("organization.create-institution")]` sur la commande. Le handler renseigne ressource, unité de portée et avant/après par `IAuditContext` ; le middleware ajoute acteur, rôles, IP, agent, corrélation. Succès : message enregistré dans la transaction de la commande. Refus ou échec métier : message envoyé hors transaction avec `outcome = denied` ou `failed`. File locale durable, un seul traitement par `id`.

- [x] **Step 2: Stockage**

`audit.audit_entry` selon Sécurité §10, partitionnée par mois sur `occurred_at` (clé primaire `id`, `occurred_at`), partition par défaut de sécurité. Un déclencheur refuse `UPDATE` et `DELETE`, quel que soit le rôle PostgreSQL. Jamais de mot de passe, jeton ou numéro d'étudiant dans avant/après.

- [x] **Step 3: Vérifier**

Run: `[V-INT]` filtré sur `~AuditTrailTests`
Expected: succès → une entrée complète ; refus → une entrée `denied` ; commande annulée → aucune entrée `success` ; `UPDATE` et `DELETE` SQL refusés.

### Task 7: Implementer le domaine et la persistance Organization

**Files:**
- Create: `M/Organization/Pnmt.Organization/Domain/{Units,Settings,Disciplines}/`, `Infrastructure/{OrganizationDbContext.cs,Configurations/,Migrations/}`
- Create: `M/Organization/Pnmt.Organization.Contracts/{IOrganizationModule.cs,IntegrationEvents/OrganizationUnitCreatedV1.cs,IntegrationEvents/OrganizationUnitUpdatedV1.cs}`
- Test: `T/Pnmt.Organization.UnitTests/` (nouveau projet)

- [x] **Step 1: Domaine**

- `OrganizationUnit` : table des parents autorisés (RG-002), renommage, déplacement, désactivation et réactivation (parent actif exigé), motif obligatoire et historique (RG-004), pas d'enfant actif à la désactivation (RG-005). Un établissement ne se déplace pas ; une unité ne se déplace pas sous elle-même ni sous un descendant (`organization.invalid-move`).
- `InstitutionSettings` : niveaux d'ordre contigu à partir de 1, au plus un `supervisor_opinion` et en premier, au moins un `validator`, `unitId` appartenant à l'établissement ; téléchargement au moins aussi restrictif que la consultation (`rights.download-less-restrictive`) ; pas d'embargo (H7).
- `Discipline` : code unique, parent existant, pas de cycle.

- [x] **Step 2: Persistance**

Schéma du DAT §8.1 et `institution_email_domain` (D6). Index uniques partiels (actifs seulement) sur `lower(name)` et `lower(acronym)` des établissements, et sur (`parent_id`, `lower(name)`) des unités. `unit_closure` maintenue dans la transaction de création ou de déplacement, sous verrou consultatif de l'arbre ; un déplacement met à jour `institution_id` des descendants. Vue `organization.v_unit_descendants` (DAT §12).

- [x] **Step 3: Façade**

`IOrganizationModule` : unité par identifiant, noms par lot, « A est-il ancêtre de B », établissement par domaine de courriel, établissement actif.

- [x] **Step 4: Vérifier**

Run: `dotnet test realisation/src/backend/Pnmt.sln --filter "FullyQualifiedName~Pnmt.Organization.UnitTests"`
Expected: table complète des couples parent/enfant (autorisés et refusés), transitions et paramétrages couverts.

### Task 8: Implementer le sujet, les politiques et la portee

**Files:**
- Create: `M/Access/Pnmt.Access/Domain/{Users,Roles,Affiliations}/`, `Infrastructure/{AccessDbContext.cs,Configurations/,Migrations/,SubjectResolver.cs}`, `M/Access/Pnmt.Access.Contracts/IAccessModule.cs`
- Create: `BB/Security/{ISubjectResolver,Subject,RolePolicyRequirement,IScopeGuard,IScopeFilter}.cs`
- Modify: `BB/Security/{AuthorizationSetup,ICurrentUser,ClaimsCurrentUser}.cs`, `BB/Messaging/WolverineIntegrationEventPublisher.cs`
- Test: `T/Pnmt.Access.UnitTests/` (nouveau projet), `T/Pnmt.IntegrationTests/Security/`

- [x] **Step 1: Sujet**

- Résolution par `sub` avant l'autorisation : profil, affectations actives, affiliations ; cache D4 (`Microsoft.Extensions.Caching.Hybrid` et `.StackExchangeRedis` ; mémoire seule si Valkey n'est pas configuré).
- **Première connexion** : création du profil avec `reader` et `depositor` (RG-020), idempotente sous accès concurrents. Les comptes de service (sans courriel) n'ont pas de profil. Un courriel non vérifié ne donne aucune affiliation.
- Compte suspendu, désactivé ou échu (`account_end_date`) : aucun rôle, quel que soit le jeton.
- `ICurrentUser` expose `UserId` interne, `UsableRoles` (D2) et `Affiliations` ; l'enveloppe d'événement prend `actorUserId = UserId`.

- [x] **Step 2: Politiques**

| Politique | Rôles (Sécurité §6) |
|---|---|
| POL-001, POL-006 | `national-admin` |
| POL-002, POL-004, POL-005, POL-007, POL-008 | `national-admin`, `institution-admin` |
| POL-003 | Anonyme sur la surface publique ; tout utilisateur authentifié sur le back-office |
| POL-034 | `reader` |

Les 26 autres gardent `NotImplementedPolicyRequirement`.

- [x] **Step 3: Portée**

`IScopeGuard.CheckAsync(unitId, ct)` : `national-admin` toujours ; sinon unité descendante d'une portée d'un rôle utilisable admis par la politique ; échec → `access.out-of-scope`. `IScopeFilter` : prédicat SQL sur `v_unit_descendants`, sans charger les identifiants en mémoire. L'exception de lecture inter-schémas est couverte par un test d'architecture dédié.

- [x] **Step 4: Vérifier**

Run: `[V-BACK]` puis `[V-INT]` filtré sur `~Security`
Expected: pour chaque politique, cas autorisé, rôle refusé et rôle sensible sans MFA (`auth.mfa-required`) ; portée sur l'unité, un descendant, un parent et un autre établissement ; rôle du jeton sans affectation en base ignoré ; révocation effective en 60 s au plus, y compris avec Valkey (conteneur) ; dix premières connexions simultanées → un seul profil.

> **Point d'arrêt — groupe 2 (tâches 5 à 8)**

### Task 9: Exposer le referentiel

**Files:**
- Create: `M/Organization/Pnmt.Organization/Application/{Units,Settings,Disciplines}/` (un fichier par cas d'usage), `Endpoints/{OrganizationUnitEndpoints,InstitutionSettingsEndpoints,DisciplineEndpoints}.cs`
- Test: `T/Pnmt.IntegrationTests/Organization/`

- [x] **Step 1: Opérations (11)**

`createInstitution`, `createOrganizationUnit`, `updateOrganizationUnit`, `listOrganizationUnits`, `getOrganizationUnit`, `getOrganizationUnitHistory`, `getInstitutionSettings`, `updateInstitutionSettings`, `createDiscipline`, `updateDiscipline`, `listDisciplines` ; plus `listPublicOrganizations` (unités actives, sans filtre « document publié » avant 04).

- La création d'un établissement crée son paramétrage par défaut : un niveau `validator`, consultation et téléchargement `authenticated`, fiche publique (Sécurité §4).
- `updateOrganizationUnit` sur un établissement exige `national-admin` (POL-001) dans le handler ; un déplacement contrôle la portée de l'unité **et** du nouveau parent (H5).
- L'historique affiche le nom de l'auteur, obtenu par `IAccessModule`.
- Les surfaces publiques ne renvoient que l'actif ; `listDisciplines` marque `active` pour les écrans d'administration authentifiés.

- [x] **Step 2: Événements et audit**

`organization.unit-created.v1`, `organization.unit-updated.v1` ; `[Audited]` sur toutes les écritures.

Ajout du 2026-12-25 (décision de l'utilisateur) : un 403 prononcé par la politique d'endpoint sur une opération d'écriture produit une entrée d'audit `denied` (critère 6) ; pas les 401. Mécanisme dans le socle, valable pour les tâches 10 et 11, avec un test : rôle insuffisant et MFA absente.

- [x] **Step 3: Vérifier**

Run: `[V-INT]` filtré sur `~IntegrationTests.Organization`
Expected: un test par critère de US-001 à US-005 et US-016 prouvable en 01 ; 412 et 428 ; deux créations simultanées du même sigle ou du même domaine → une seule réussit, l'autre reçoit 409.

### Task 10: Exposer les comptes et les roles

**Files:**
- Create: `BB/Identity/IIdentityProvider.cs`, `M/Access/Pnmt.Access/Infrastructure/Keycloak/KeycloakIdentityProvider.cs`, `M/Access/Pnmt.Access/Application/{Users,Roles}/`, `Endpoints/{UserEndpoints,RoleAssignmentEndpoints}.cs`
- Create: `M/Access/Pnmt.Access.Contracts/IntegrationEvents/{RoleAssignedV1,RoleRevokedV1}.cs`, `Pnmt.Api/Commands/BootstrapAdminCommand.cs`
- Test: `T/Pnmt.IntegrationTests/Access/{Users,Roles}Tests.cs`, `T/Pnmt.IntegrationTests/Identity/IdentityProviderTests.cs`

- [x] **Step 1: Client d'administration Keycloak**

Appels REST typés écrits à la main (création, activation et désactivation, rôles, courriel d'actions, fin de sessions) avec le compte de service `pnmt-api-admin` et `AddStandardResilienceHandler` (pas de reprise automatique sur la création). Indisponible → `identity.unavailable`. L'UUID du client `pnmt-api`, fixé dans le realm (`docs/keycloak/README.md`), est lu en configuration : le compte de service n'a pas le droit de le rechercher (REV-01-004). Désactiver dans le realm les actions `webauthn-register` et `CONFIGURE_RECOVERY_AUTHN_CODES`, avec un test (REV-01-008).

- [x] **Step 2: Opérations (7)**

`listUsers`, `createUser`, `getUser`, `updateUser`, `assignRole`, `revokeRole`, `confirmRoleAssignments`.

- `createUser` : contrôles en base, création dans Keycloak, puis en base ; si la base échoue, suppression du compte Keycloak créé. Courriel d'activation Keycloak : vérification du courriel, mot de passe, et TOTP pour un rôle sensible.
- Rôles attribuables selon RG-017 et portée selon D7 ; prestataire : entreprise et date de fin obligatoires (RG-023) ; jamais son propre compte (RG-018).
- RG-027 : révocation, suspension ou date de fin qui laisserait moins de deux `national-admin` actifs → `user.last-national-admins`, sous verrou consultatif.
- Suspension selon H2 ; elle met fin aux sessions Keycloak.
- Ajout du 2026-12-25 (décision de l'utilisateur) : les rôles `reader` et `depositor` donnés à la première connexion produisent une entrée d'audit, dans la même transaction et une seule fois sous accès concurrents ; pas d'événement.
- `confirmRoleAssignments` : tout ou rien ; une affectation hors portée ou personnelle → 403, rien n'est confirmé.

- [x] **Step 3: Premier administrateur**

`Pnmt.Api --bootstrap-admin` lit le courriel dans `PNMT_BOOTSTRAP_ADMIN_EMAIL`, crée le premier `national-admin` et refuse s'il en existe déjà un. L'action est auditée. La règle RG-027 s'applique dès que deux administrateurs existent.

- [x] **Step 4: Vérifier**

Run: `[V-INT]` filtré sur `~IntegrationTests.Access|~IdentityProviderTests`
Expected: un test par critère de US-006, US-007 et US-014 prouvable en 01 ; panne de base simulée → aucun compte orphelin dans Keycloak ; deux révocations simultanées de `national-admin` → une seule passe au plus et il en reste deux ; contre un Keycloak réel : création, courriel reçu dans Mailpit, suspension → connexion refusée.

### Task 11: Exposer les affiliations et le profil

**Files:**
- Create: `M/Access/Pnmt.Access/Application/{Affiliations,Profile}/`, `Endpoints/{MyProfileEndpoints,AffiliationEndpoints}.cs`, `Infrastructure/StudentNumberProtector.cs`
- Create: `M/Access/Pnmt.Access.Contracts/IntegrationEvents/{AffiliationRequestedV1,AffiliationRequestDecidedV1,AffiliationChangedV1}.cs`
- Modify: `realisation/contract-coverage.json` (`currentIteration` = 1)
- Test: `T/Pnmt.IntegrationTests/Access/AffiliationTests.cs`, `ProfileTests.cs`

- [x] **Step 1: Opérations (6)**

`getMyProfile`, `updateMyProfile`, `requestAffiliation`, `listAffiliationRequests`, `decideAffiliationRequest`, `updateAffiliation`.

- **Automatique** (RG-035) : à chaque nouvelle authentification (changement de `auth_time`), si le courriel est vérifié et son domaine déclaré ; échéance H1 ; le statut modifié par un administrateur est conservé ; une affiliation **révoquée** n'est pas recréée automatiquement.
- **Manuelle** (RG-036) : une seule demande en attente par établissement (index unique partiel) ; approbation avec date de fin future et à 5 ans au plus ; refus avec motif obligatoire.
- **Implicite** (RG-037) : calculée depuis les rôles de gestion, jamais stockée.
- Numéro d'étudiant (RG-039) : chiffré (D8), déchiffré uniquement pour l'`institution-admin` de l'établissement.
- `guestGrants` reste vide jusqu'à l'itération 03.

- [x] **Step 2: Vérifier**

Run: `[V-BACK]` puis `[V-INT]`
Expected: un test par critère de US-008, US-011, US-012 et US-013 ; numéro d'étudiant absent de la réponse faite à un `national-admin` et illisible en base ; test de couverture vert avec **25 opérations** dues.

> **Point d'arrêt — groupe 3 (tâches 9 à 11)**

### Task 12: Envoyer les notifications d'habilitation

**Files:**
- Create: `M/Notification/Pnmt.Notification/{Domain,Application,Infrastructure,Templates}/`, `BB/Messaging/IIntegrationCommandPublisher.cs`
- Modify: `BB/Messaging/MessagingSetup.cs`, `Pnmt.Workers/Program.cs`
- Test: `T/Pnmt.IntegrationTests/Notification/`

- [x] **Step 1: Consommation et envoi**

Files quorum `pnmt.notification.<sujet>` avec `<file>.dlq` (profil `background`). Chaque événement produit une commande `notification.send.v1` **par destinataire** (catalogue §6), pour qu'une reprise ne renvoie pas les courriels déjà partis. Envoi SMTP par MailKit (MIT). `notification.notification` conserve destinataire (identifiant), gabarit, état et date, sans corps de message.

- [x] **Step 2: Gabarits (RG-250, RG-251)**

| Gabarit | Déclencheur | Destinataires | Obligatoire |
|---|---|---|---|
| `access.role-changed` | `access.role-assigned.v1`, `access.role-revoked.v1` | Titulaire | Oui |
| `access.affiliation-requested` | `access.affiliation-requested.v1` | `institution-admin` de l'établissement | Non (préférence) |
| `access.affiliation-decided` | `access.affiliation-request-decided.v1` | Demandeur, avec motif en cas de refus | Oui |
| `access.affiliation-expiring` | `access.affiliation-expiring.v1` (Task 13) | Titulaire | Oui |
| `access.provider-account-expiring` | `access.provider-account-expiring.v1` (Task 13, ajout du 2026-12-28) | Titulaire | Oui |

Pas de courriel pour les rôles `reader` et `depositor` créés à l'inscription.

- [x] **Step 3: Vérifier**

Run: `[V-INT]` filtré sur `~IntegrationTests.Notification`
Expected: courriels reçus dans Mailpit (destinataires, motif, lien) ; message rejoué → un seul courriel ; SMTP indisponible → reprises puis `.dlq` ; aucune adresse dans les journaux.

### Task 13: Planifier les traitements d'echeance

**Files:**
- Create: `BB/Scheduling/DailyJob.cs`, `M/Access/Pnmt.Access/Application/Jobs/`, `M/Audit/Pnmt.Audit/Application/Jobs/EnsureAuditPartitions.cs`
- Test: `T/Pnmt.IntegrationTests/Access/JobsTests.cs`

- [x] **Step 1: Traitements**

Profil `background`, chaque nuit à 01:00 (heure d'Abidjan) et au démarrage si l'exécution du jour manque, verrou consultatif (D10), rejouables sans effet :
1. comptes prestataires échus désactivés, Keycloak compris (RG-023) ; affectations échues révoquées (`reason = expired`) ;
2. affiliations échues (`change = expired`) et préavis à 30 jours, une seule fois (RG-038) ;
3. numéros d'étudiant effacés 30 jours après la décision (RG-039) ;
4. partitions d'audit des trois mois suivants.

Ajouts du 2026-12-28, décidés par l'utilisateur : (5) préavis au prestataire 30 jours avant la fin de son compte, une seule fois par date (RG-023) ; (6) historique d'envoi des notifications effacé après 6 mois (DAT §7) ; (7) un `national-admin` met fin à la qualité de prestataire en retirant la date de fin du compte une fois le rôle terminé (RG-023) ; (8) le courriel de révocation pour échéance indique la date de fin, sans limite d'ancienneté (RG-250).

Ajout du 2026-12-28 : une désactivation automatique laisse `status_liftable_by_institution` à faux ; seul un `national-admin` peut la lever (RG-018).

- [x] **Step 2: Vérifier**

Run: `[V-INT]` filtré sur `~JobsTests`
Expected: avec une horloge de test, chaque échéance produit son effet une seule fois ; deux workers simultanés → une seule exécution.

> **Point d'arrêt — groupe 4 (tâches 12 et 13)**

### Task 14: Construire le back-office : connexion et referentiel

**Files:**
- Create: `W/apps/backoffice/src/features/{auth,organizations,disciplines}/`, `W/apps/backoffice/public/config.json`
- Modify: `W/apps/backoffice/src/{main.tsx,app/Providers.tsx,app/routes.tsx,messages/fr.ts}`, `package.json`, `W/packages/api-client/src/client.ts` (en-tête `ETag`), `realisation/deploy/docker/backoffice.{Dockerfile,nginx.conf}`

- [x] **Step 1: Authentification**

`oidc-client-ts`, jetons en mémoire (Guide B3), renouvellement silencieux, déconnexion Keycloak. Élévation D1 avant l'affichage de tout écran si un rôle sensible est présent. Adresses de l'API et de Keycloak lues au démarrage dans `/config.json`, car la même image sert tous les environnements ; CSP nginx adaptée. Le menu dépend des rôles de `/me`, sans valeur de contrôle.

- [x] **Step 2: Écrans « Référentiel »**

Arbre des établissements et unités (chargement par niveau, recherche, unités inactives), création, modification, déplacement et désactivation avec motif, historique, paramétrage (niveaux, diffusion par défaut, domaines), disciplines. Types proposés limités aux enfants autorisés. 412 → proposition de recharger ; 422 → message sur le champ ; états vides et erreurs explicites. Domaines de courriel en lecture seule pour un `institution-admin` (RG-006, ajout du 2026-12-28).

- [x] **Step 3: Vérifier**

Run: `[V-WEB]`
Expected: tests des formulaires, de l'élévation MFA (client OIDC simulé), du mapping d'erreurs, et axe sans violation sur chaque écran.

### Task 15: Construire le back-office : utilisateurs

**Files:**
- Create: `W/apps/backoffice/src/features/{users,affiliation-requests}/`
- Modify: `W/apps/backoffice/src/{app/routes.tsx,messages/fr.ts}`

- [x] **Step 1: Écrans**

Liste paginée et filtrée (recherche, rôle, unité, statut), détail, création (champs prestataire conditionnels), attribution avec choix de portée limité à celle de l'acteur, révocation et suspension avec confirmation, confirmation d'affectations par sélection, demandes d'affiliation (approuver avec date de fin, refuser avec motif), modification et révocation d'affiliation. Aucune action proposée sur son propre compte.

Ajout du 2026-12-28 : ne pas proposer les actions réservées au `national-admin` (RG-018, RG-023 ; pour un compte arrêté, `User.statusReservedToNational` l'indique) ; `accountEndDate` à `null` retire la date, absent la laisse inchangée ; expliquer le 403 d'un report au-delà de la date fixée par un `national-admin`.

- [x] **Step 2: Vérifier**

Run: `[V-WEB]`
Expected: tests verts, axe sans violation ; écrans utilisables à 360, 768 et 1920 px (contrôle manuel consigné).

### Task 16: Construire le portail : compte utilisateur

**Files:**
- Create: `W/apps/portal/app/{api/auth/[...nextauth]/route.ts,mon-compte/}`, `W/apps/portal/auth.ts`
- Modify: `W/apps/portal/app/PortalShell.tsx`, `W/apps/portal/messages/fr.ts`, `package.json`

- [x] **Step 1: Session**

Auth.js avec Keycloak, session serveur en cookie `HttpOnly`, jeton jamais envoyé au navigateur (Guide B3), rafraîchissement et déconnexion Keycloak. Liens « Se connecter » et « Créer un compte ». S'il n'existe pas de version stable d'Auth.js compatible avec Next.js 16, **s'arrêter** et remonter les options.

- [x] **Step 2: Mon compte**

Rôles avec portée, affiliations avec échéance, demandes et motif de refus ; proposition de demander une affiliation si aucune ; formulaire de demande ; nom affiché ; préférence de courriels facultatifs, avec mention des notifications obligatoires non désactivables (RG-252) ; lien « Activer la double authentification » vers l'enrôlement TOTP de Keycloak, facultatif pour un lecteur (US-009, ajout du 2026-12-25). Parcours mobile d'abord.

- [x] **Step 3: Vérifier**

Run: `[V-WEB]`
Expected: tests verts, axe sans violation, aucun jeton dans le HTML ni dans les réponses au navigateur.

> **Point d'arrêt — groupe 5 (tâches 14 à 16)**

### Task 17: Livrer l'environnement de recette et le jeu de demonstration

**Files:**
- Create: `realisation/deploy/recette/{docker-compose.yml,.env.example,Caddyfile}`, `realisation/deploy/scripts/smoke-recette.sh`, `realisation/docs/deployment/recette.md`, `Pnmt.Api/Commands/SeedDemoCommand.cs`
- Modify: `realisation/infra/local-dev/README.md`, `realisation/docs/development/local-onboarding.md`, `docs/keycloak/README.md`, `.github/workflows/{ci,images}.yml` (selon Q1), `.gitignore`

- [x] **Step 1: Jeu de démonstration**

`Pnmt.Api --seed-demo`, refusé si `Pnmt:Seed:Enabled` est faux, rejouable : deux établissements fictifs avec leurs unités, une liste courte de disciplines **d'exemple** (pas la nomenclature CAMES, attendue de la MOA), un compte par rôle et par établissement en domaine `.example`, mots de passe lus dans l'environnement. Il remplace le script `seed-users` annoncé par le README Keycloak.

- [x] **Step 2: Composition**

Images `ghcr.io/.../pnmt-*` d'un tag `v0.1.0-rc.N` ; tâche `migrate` avant l'API ; worker `background` ; portail, back-office ; PostgreSQL, RabbitMQ, RustFS, Valkey ; Keycloak en mode production, configuré par `keycloak-config-cli` à partir du realm du dépôt (README Keycloak : pas d'import manuel hors du poste de développement) ; Mailpit en accès restreint. Seul Caddy est exposé, en HTTPS. Tous les secrets sont dans un `.env` non suivi, dont celui de l'administration Keycloak, exigé au démarrage par l'API et par les workers. OpenSearch, ClamAV et SFTP viennent avec les itérations qui les utilisent.

- [x] **Step 3: Documentation et contrôle**

`recette.md` : prérequis, installation, premier administrateur, mise à jour, retour arrière, sauvegarde simple, perte du second facteur (retrait dans la console Keycloak après vérification d'identité, RG-021). `smoke-recette.sh` : santé de l'API, issuer Keycloak, pages d'accueil, 401 problem+json sur `/me`, liste publique des établissements.

- [x] **Step 4: Lever les réserves de l'itération 00**

Construction et démarrage des 4 images, `actionlint`, Compose local, import du realm, épinglage par digest de `atmoz/sftp` et `amazon/aws-cli`. Consigner chaque résultat dans la note.

- [ ] **Step 5: Vérifier** (essayé dans WSL ; reporté sur la machine de recette, RES-01-2)

Run: `bash realisation/deploy/scripts/smoke-recette.sh https://<hote-de-recette>`
Expected: tous les contrôles OK sur un environnement installé depuis zéro en suivant `recette.md`. Le déploiement sur la machine cible est lancé par l'utilisateur.

### Task 18: Mettre a jour la documentation de cloture

**Files:**
- Modify: `CLAUDE.md`, `realisation/README.md`, `planning/README.md`, `realisation/docs/conception-technique-solution.md`, `realisation/docs/development/local-onboarding.md`, `realisation/docs/implementation-notes/iteration-01.md`

- [x] **Step 1: Documents**

Commandes nouvelles (`--migrate`, `--bootstrap-admin`, `--seed-demo`, `dotnet ef`), modules réalisés, données, sécurité effective, limites ; note complétée (Etat constate, Limites restantes) ; taille constatée, pour recaler les estimations du planning.

- [x] **Step 2: Vérifier**

Run: toutes les commandes de « Tests et validations »
Expected: tout passe ; aucun document ne décrit comme livré ce qui ne l'est pas.

### Task 19: Jouer la campagne de recette

**Files:**
- Modify: `realisation/docs/recette/iteration-01.md`, `matrice-tracabilite.md`, `realisation/docs/implementation-notes/iteration-01.md`

- [ ] **Step 1: Campagne** (64 cas automatiques OK ; 14 cas manuels reportés, RES-01-1)

CT manuels joués par l'utilisateur ou la MOA sur la recette, version `v0.1.0-rc.N` ; CT automatiques constatés sur la CI du même commit. Anomalies `ANO-01-xxx` classées, corrigées puis rejouées, ou acceptées explicitement en réserve.

- [x] **Step 2: Synthèse et décision** (close avec réserves, 2026-12-30)

Synthèse (joués, OK, KO, réserves), statut de chaque US dans la matrice, « Decision de sortie » de la note, statut dans `planning/README.md`.

> **Point d'arrêt — groupe 6 (tâches 17 à 19) et fin d'itération**

## Dependances

| # | Dépendance ou question | Nécessaire pour | Statut |
|---|---|---|---|
| Q1 | **Branche d'intégration** : `develop`, `main` ou `master` ? Recommandation : garder `develop` pour l'intégration et une seule branche stable (`main`), supprimer `master`, ajouter `develop` aux déclencheurs de `ci.yml` | Task 1 | **Tranché (2026-12-25)** : `main` par défaut, `develop` pour l'intégration |
| Q2 | **Machine de recette (D-1)** : hébergeur, nom de domaine, accès | Task 17 | **Révisé (2026-12-30)** : pas sur le poste actuel ; machine à désigner (réserve RES-01-2) |
| Q3 | **Accord du client sur l'usage de l'IA (D-7)** | Démarrage | **Levé (2026-12-25)** : accord acquis |
| Q4 | Validation de D7 et D12, qui modifient des contrats déjà validés | Task 2 | Validé avec ce plan |
| Q5 | Docker sur le poste (réserve D8 de l'itération 00) | Task 17 Step 4 | Levé (2026-12-30), essais dans WSL |
| — | Nomenclature officielle des disciplines (RG-009) | Itération 02 | À demander à la MOA ; non bloquant en 01 |
| — | Validation MOA de l'affiliation et de H1 (D-4) | Avant 02 | Atelier prévu au planning |

## Criteres d'acceptation

1. REC-001 est joué et OK : un établissement est enregistré, structuré et doté d'un administrateur, sans intervention technique.
2. Les 25 opérations dues sont implémentées et conformes au contrat (méthode, chemin, politique, codes de réponse).
3. Chacune des 9 politiques est testée : autorisé, refus par rôle, refus sans MFA et, si elle s'applique, refus par portée.
4. Un titulaire de rôle sensible ne peut exercer ce rôle sans second facteur, y compris par appel direct à l'API.
5. Une révocation ou une suspension prend effet en 60 s au plus.
6. Toute écriture du référentiel et des habilitations produit une entrée d'audit, refus compris ; aucune entrée n'est modifiable.
7. Les invariants concurrents tiennent : sigle, domaine de courriel, demande en attente, deux `national-admin` au minimum.
8. Aucune donnée personnelle dans les événements RabbitMQ ni dans les journaux.
9. Les courriels d'activation, d'affiliation et de rôle sont reçus en recette.
10. Les écrans livrés sont en français, sans violation axe, utilisables de 360 à 1920 px.
11. La recette s'installe depuis zéro en suivant `recette.md`.
12. Chaque critère d'acceptation des US du périmètre a un CT ; les partiels sont rattachés à une itération.

## Tests et validations

```
# [V-CONTRAT]
npx @redocly/cli lint docs/api-reference/openapi.yaml
pnpm -C realisation/src/web gen:api        # schema.d.ts a jour, second passage identique
# [V-BACK]
dotnet build  realisation/src/backend/Pnmt.sln -c Release          # 0 avertissement
dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes
dotnet test   realisation/src/backend/Pnmt.sln --filter "Category!=Integration"
# [V-INT] Docker requis : poste ou CI (job backend-integration)
dotnet test   realisation/src/backend/Pnmt.sln --filter "Category=Integration"
# [V-WEB]
pnpm -C realisation/src/web install --frozen-lockfile
pnpm -C realisation/src/web lint && pnpm -C realisation/src/web format:check && pnpm -C realisation/src/web typecheck
pnpm -C realisation/src/web test && pnpm -C realisation/src/web build
# licences (nouveaux paquets)
(cd realisation/src/backend && dotnet tool restore && dotnet nuget-license -i Pnmt.sln -t -a ../../../.github/licenses/nuget-allowed-licenses.json -o Table)
(cd realisation/src/web && pnpm licenses list --json | node ../../../.github/licenses/check-npm-licenses.mjs)
# secrets
git ls-files | grep -E "\.env$"            # attendu : vide
```

Un test d'intégration non exécuté localement n'est réputé passé qu'après une CI verte sur la branche ; chaque point d'arrêt indique ce qui a été prouvé, et où.

**Validation documentaire** : contrats v0.3 cohérents entre eux (OpenAPI, catalogue, Sécurité, DAT, Guide) ; matrice complète ; note de réalisation, `CLAUDE.md` et statuts à jour.

## Risques

| Risque | Impact | Mitigation |
|---|---|---|
| L'élévation MFA ne se comporte pas comme documenté (enrôlement, rafraîchissement) | Toute la sécurité des rôles sensibles | Task 4 en premier, critère d'arrêt, repli décrit |
| **Itération trop large** (6 groupes, 4 modules, 2 frontaux) | Retard, revues superficielles | Groupes livrables séparément. Variable d'ajustement, sur décision de l'utilisateur : Task 15 (confirmation d'affectations), Task 13 (préavis), Task 16 (préférences) |
| Wolverine enregistre des changements malgré un `Result` en échec | Données incohérentes | Règle du Guide (Task 2), test d'échec sans écriture dans chaque module |
| Routage local et RabbitMQ en double pour un même événement | Courriels en double | Test « une seule fois, par le worker » dès la Task 5 |
| Keycloak et PostgreSQL divergent | Compte orphelin ou rôle obsolète dans le jeton | Compensation, messages durables idempotents ; la base décide des droits |
| Tests d'intégration trop longs (Keycloak, Mailpit, Valkey) | Dépassement des 30 min du job | Keycloak réservé aux tests `Identity` ; conteneurs partagés par collection ; durée consignée |
| Référence croisée `Organization` ↔ `Access` | Couplage | Uniquement par `Contracts` ; façades sans dépendance l'une envers l'autre |
| Auth.js ou `keycloak-config-cli` incompatibles avec les versions retenues | Retard Task 16 ou 17 | Vérification avant tout code, arrêt et options |
| Recette sur le poste de développement (Q2) | REC-001 non jouée en conditions réseau réelles ; 8 Go de mémoire dans WSL2 | Installation depuis zéro en suivant `recette.md` ; services limités à ceux de l'itération ; réserve explicite à la clôture |
| Données personnelles réelles saisies en recette | Non-conformité | Jeu fictif, bandeau « données fictives uniquement », consigne dans `recette.md` ; AIPD avant toute donnée réelle |

## Decision de sortie

**Conditions de clôture** : critères 1 à 12 remplis, ou écarts consignés et acceptés par l'utilisateur ; aucune anomalie bloquante, réserves majeures acceptées par la MOA ; deux tours de revue au plus par groupe, points bloquants et majeurs corrigés ou reportés explicitement ; CI verte.

**Conditions de démarrage de l'itération 02** : garde de portée et affiliations utilisables par le module Catalog ; atelier MOA D-4 tenu (champs par type, affiliation, H1) ; nomenclature des disciplines reçue ou report accepté ; plan de l'itération 02 rédigé à partir de l'analyse de celle-ci.

## Execution proposee

| Groupe | Tâches | Contenu | Point d'arrêt |
|---|---|---|---|
| 1 | 1 à 4 | Trace, contrats v0.3, cahier de recette, MFA prouvée | Revue + commit `Iteration 01 : contrats, recette et identite (taches 1 a 4)` |
| 2 | 5 à 8 | Socle, audit, domaine Organization, autorisation | Revue + commit `(taches 5 a 8)` |
| 3 | 9 à 11 | 25 opérations | Revue + commit `(taches 9 a 11)` |
| 4 | 12 et 13 | Notifications, échéances | Revue + commit `(taches 12 a 13)` |
| 5 | 14 à 16 | Back-office, portail | Revue + commit `(taches 14 a 16)` |
| 6 | 17 à 19 | Recette, documentation, campagne | Revue + commit `(taches 17 a 19)` + bilan |

- La Task 1 est faite par l'orchestrateur, qui rédige aussi les tâches 2 et 3 (contrats et recette) ; à partir de la Task 4, `implementeur` exécute et `relecteur` revoit chaque groupe.
- **Parallélisation possible** : 3 et 4 après 2 ; 6 et 7 après 5 ; 9 et 10 après 8 ; 12 et 13 ; 16 avec 14 puis 15. Les fichiers communs (`Directory.Packages.props`, `Pnmt.sln`, `Program.cs`, `pnpm-lock.yaml`) sont modifiés par un seul sous-agent à la fois.
- Les opérations Git et GitHub (branche, commits, push, pull request, tag) sont faites par l'utilisateur ; les messages et la description lui sont fournis à chaque point d'arrêt.
