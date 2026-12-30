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

## Avancement Task 5

Livré le 2026-12-25 : socle applicatif (persistance par module, `--migrate`, découverte Wolverine des 12 modules, consommation réservée au profil `background`, validation, 401/403 en problem+json, CORS, couverture des codes de réponse, `ApiFixture`). Rédigé avec l'aide de l'IA, à relire.

**Preuves locales ; la CI reste à passer.** Windows : build Release 0 avertissement, format conforme, 259 tests hors intégration verts. WSL2 (copie hors dépôt) : `Category=Integration` 46/46, `Identity` comprise. Licences NuGet conformes, aucune vulnérabilité High ou Critical. Deux mutations jouées sur la copie font échouer leur test : sans le verrou d'écoute (topologie), sans le filtre de journal (valeur de commande dans les logs).

**Paquets** : `WolverineFx.FluentValidation` 6.68.4 (MIT), `Microsoft.EntityFrameworkCore.Design` 10.0.16 (MIT), outil local `dotnet-ef` 10.0.16 (MIT).

**Créer une migration de module** (depuis `realisation/src/backend`, après un build ; sans base ni secret, grâce à la fabrique dérivée de `ModuleDesignTimeDbContextFactory<T>`) :

```
dotnet tool restore
dotnet ef migrations add <Nom> -p src/Modules/<M>/Pnmt.<M> -s src/Pnmt.Api -c <M>DbContext -o Infrastructure/Migrations
```

`dotnet ef` écrit ces fichiers en CRLF avec BOM : les repasser en LF sans BOM. Ils sont traités comme code généré (`.editorconfig`). Commande jouée sur une copie avec un faux `AuditDbContext` ; la migration compile sans avertissement et `--migrate` rend 1 sur base injoignable.

**Comportements à connaître**

- Schéma `wolverine` : `--migrate` ne le crée pas. L'API ou un worker le crée à son démarrage (`AddResourceSetupOnStartup`, inchangé) ; le rôle PostgreSQL de ces hôtes doit donc avoir les droits DDL sur ce schéma (à traiter en Task 17).
- `--migrate` ne demande que `ConnectionStrings:Pnmt`. Sans aucun contexte de module (état actuel), il rend 0 sans ouvrir de connexion. Ordre : `organization`, `access`, `audit`, `notification`, puis les autres schémas par ordre alphabétique.
- `citext` : non créée ; elle le sera par la première migration qui l'utilise (Access, Task 8).
- Tous les hôtes déclarent les files ; seul un worker de profil `background` les écoute (`DisableAllExternalListeners`). Ce worker a en plus une file système `wolverine.response.*`.
- Inbox durable sur les files écoutées et files locales durables : un message local (futur `RecordAuditEntry`) reste dans PostgreSQL.
- `UniqueViolation.GuardAsync` entoure l'appel du bus, et non le code du handler : après une violation, la transaction PostgreSQL ne peut plus être validée.

**Écarts au plan**

| Écart | Raison |
|---|---|
| Défaut de l'itération 00 corrigé : aucun worker ne démarrait avec la messagerie réelle. Le `ServiceName` `Pnmt.Workers:<profil>` (et `+` entre profils) sert à construire une URI (`UriFormatException`) ; séparateur `-` désormais | Découvert par le test à deux hôtes ; aucun test ne démarrait de worker |
| Journaux : `RedactedFailureAction` et filtre Serilog de la ligne Wolverine `Invocation of {Message} failed!` (`ObservabilitySetup.cs`) | Les deux reprenaient le `ToString()` de la commande, donc ses valeurs (aucune donnée personnelle dans les logs). L'exception remonte toujours à l'appelant ; les échecs des messages de file restent journalisés par type |
| Fichiers en plus : `ModuleDbContextRegistration`, `ModuleDesignTimeDbContextFactory`, `MfaRequiredFailureReason`, `RedactedFailureAction` | Inscription des contextes, `dotnet ef` sans secret, mécanisme `auth.mfa-required`, journaux |
| `.editorconfig` : `Migrations/*.cs` traités comme code généré | Évite que les tâches 6 à 8 le modifient chacune |
| Tests : `Pnmt.IntegrationTests` référence `Pnmt.Workers` (alias `workers`) et `EntityFrameworkCore.Design` ; module fictif dans `Platform/` ; fixtures `ApiProcess`, `ApiTestGroup`, `TestTokenIssuer` ; base et virtual host par classe | Preuve à deux hôtes réels ; isolement des données sans code de purge |
| `ContractOperation` porte les codes de réponse ; assertion de `searchDocuments` complétée ; `MessagingHostFixture` passe une liste de modules vide | Suite de l'extension du test de couverture et de la signature de `UsePnmtMessaging` |
| Aucune origine CORS ajoutée aux `appsettings` | Les adresses des frontaux relèvent des tâches 14, 16 et 17 (`Pnmt__Cors__Origins__0`) |

**Non vérifié** : reprise de l'Inbox après l'arrêt brutal d'un worker, démarrage simultané de l'API et des workers sur une base neuve, images Docker, `dotnet ef database update`.

## Avancement Task 6

Livré le 2026-12-25 : écriture du journal d'audit (`[Audited]`, `IAuditContext`, message local durable `RecordAuditEntry` sur la file `audit`, table `audit.audit_entry` partitionnée par mois).

**Preuves locales ; la CI reste à passer.** Dans une copie du dépôt, sans la Task 7 : build Release 0 avertissement, format conforme, 259 tests hors intégration verts ; WSL2 : `AuditTrailTests` 14/14, avec `Messaging`, `Platform` et `Api` 33/33. Deux mutations (succès publié hors transaction, `ENABLE ALWAYS` retiré) font échouer trois tests. Aucun paquet ajouté.

**Comportements**

- Succès : le message est enregistré dans l'Outbox avec la transaction de la commande (prouvé par un échec au commit). Si son enregistrement échoue, la commande échoue.
- `Result` en échec : transaction de la commande annulée et messages abandonnés (REV-01-011, voir « Corrections de revue »).
- `Result` en échec ou exception : envoi hors transaction, `denied` (catégories `Forbidden`, `Unauthorized`) sinon `failed`. Si cet envoi échoue : journal `Critical` sans donnée personnelle, réponse d'origine conservée.
- Refusée ou en échec : ressource et portée conservées, pas d'avant/après.
- Commande invalide (422) : aucune entrée (interprétation, le plan ne tranche pas).
- Ordre généré : transaction, validation, audit, handler, annulation si échec, sinon enregistrement et commit. Guide A4 aligné.
- Secrets (mot de passe, jeton, secret, clé, numéro d'étudiant) masqués avant la construction du message ; un état qui n'est pas un objet JSON est refusé.
- Idempotence : `ON CONFLICT (id, occurred_at) DO NOTHING`.
- `UPDATE`, `DELETE` et `TRUNCATE` refusés sur la table et chaque partition, y compris pour un superutilisateur avec `session_replication_role = replica`.
- Partitions : défaut, mois d'application de la migration et douze suivants, par la fonction SQL `audit.create_monthly_partition(date)`.

**Écarts au plan**

| Écart | Raison |
|---|---|
| Fichiers en plus dans `BB/Auditing` (contexte, masquage, politique Wolverine, trame try/catch, branchement) | Génération de code Wolverine et masquage |
| `TRUNCATE` refusé aussi ; fonctions SQL `create_monthly_partition` et `protect_table` | Sans déclencheur dédié, `TRUNCATE` viderait le journal |
| Exemple du Guide A4 corrigé : `[Audited]` sur la commande | Conforme au plan et à Sécurité §10 ; sur le handler, l'attribut ne compile pas |

**Limites**

- Les refus 401/403 de la politique d'endpoint n'atteignent pas le bus : non tracés. Décision du 2026-12-25 : tracer les 403 des opérations d'écriture en Task 9.
- Task 13 : la création d'une partition échoue si la partition par défaut contient déjà des lignes du mois.
- Task 17 : rôle PostgreSQL à `INSERT` seul non créé ; un superutilisateur peut encore désactiver les déclencheurs ou supprimer une partition ; adresse IP à configurer derrière un proxy (en-têtes transférés).
- Le retour arrière de la migration supprime le journal : à n'exécuter qu'après archivage.
- Commande auditée consommée depuis une file : une entrée `failed` par tentative.
- Un incident après le commit (envoi des messages) laisserait `success` et `failed` pour la même commande (non testé).
- Un secret dans un champ au nom neutre ou en texte libre n'est pas détecté.

## Avancement Task 7

Livré le 2026-12-25 : domaine (unités, paramétrage, disciplines), schéma `organization` et sa première migration, table de fermeture et vue `v_unit_descendants`, façade `IOrganizationModule`, contrats des deux événements. Aucun cas d'usage, endpoint ni publication (Task 9).

**Preuves locales ; la CI reste à passer.** WSL2, dans une copie sans la Task 6 : 37/37 sur `Organization`, `Platform`, `Messaging` et `Api` ; sans le verrou consultatif, les trois tests de concurrence échouent. Tâches 5 à 7 réunies, contrôle de l'orchestrateur sous Windows : build Release 0 avertissement, format conforme, 493 tests hors intégration verts (dont 234 pour `Pnmt.Organization.UnitTests`).

**Choix, faute de précision au plan ou au contrat**

| Choix | Détail |
|---|---|
| Codes d'erreur sans code dédié | Parent inactif (création, déplacement), réactivation sous parent inactif, motif absent, parent de discipline inconnu ou cyclique : `validation.failed` avec le champ |
| Historique | Une entrée par modification (avant et après complets), pour nom, sigle, parent et activité. Ville et site : ni motif ni entrée |
| Événement `unit-updated` | Un changement de sigle compte comme `name` ; `previousParentId` et `newParentId` ne sont renseignés que pour un déplacement ; `changes` vide si seuls la ville ou le site changent |
| Unicité | Code de discipline unique sans tenir compte de la casse, inactives comprises |
| Façade | « Ancêtre de » inclut l'unité elle-même ; l'établissement d'un domaine n'est renvoyé que s'il est actif, par correspondance exacte |
| Date de fin | Admise avec une désactivation seulement ; par défaut le jour même, ou la date de début si elle est à venir (REV-01-016) |

**Arbitrage de l'orchestrateur** : la règle « `Application` ne dépend pas d'`Infrastructure` » (DAT §4.3, Guide A1) est maintenue. L'exemple du Guide A4, qui injectait le `DbContext` dans le handler, est corrigé : abstraction dans `Application`, implémentation dans `Infrastructure`. S'applique aux tâches 8 à 13. Les façades inter-modules sont des singletons qui ouvrent leur propre portée : en scoped, Wolverine refuse la génération du handler (constaté).

**Écarts**

- Table `document_type` du DAT §8.1 non créée (types documentaires : itération 02).
- `IUnitTree` et `IDisciplineHierarchy` ajoutées dans `Application` (non listées dans les fichiers de la tâche).
- Colonnes `created_at` / `updated_at` sur `institution_settings` et `discipline` (conventions DAT §7) ; la colonne `version` du DAT est `xmin`. `updated_at` est toujours réécrit, pour que l'ETag change quand seuls les domaines changent.
- Libellés d'erreur en français dans `OrganizationErrors` et les agrégats, alors que le Guide A2 demande des ressources.

**Limites**

- Un niveau de validation peut garder l'`unitId` d'une unité déplacée hors de l'établissement ou désactivée.
- La forme de `website` n'est pas contrôlée par le domaine (validateur de la Task 9).

## Avancement Task 8

Livré le 2026-12-25 : modèle et schéma `access` (première migration, `citext`), résolution du sujet avant l'autorisation, première connexion, cache D4, neuf politiques réelles, `IScopeGuard`, `IScopeFilter`, façade `IAccessModule`. Aucun cas d'usage, endpoint, appel à Keycloak ni événement Access (tâches 10 et 11). Rédigé avec l'aide de l'IA, à relire.

**Preuves locales ; la CI reste à passer.** Windows : build Release 0 avertissement, format conforme, 564 tests hors intégration verts (dont 39 pour le nouveau `Pnmt.Access.UnitTests`). WSL2 (copie hors dépôt, SDK 10.0.403) : `~Security` 49/49, puis, après ajout d'un test sur les workers et reconstruction complète, toute la catégorie `Integration` en une passe 115/115 (`Identity` comprise, 1 min 40) : premières exécutions réunies des tâches 5 à 8. Licences NuGet conformes, aucune vulnérabilité signalée.

**Mutations ciblées** (copie WSL ; `Pnmt.Access.UnitTests` et tests d'intégration `Security`) : les sept sont détectées par les deux niveaux.

| Mutation | Échecs unitaires | Échecs d'intégration |
|---|---|---|
| Portée nulle d'un autre rôle traitée comme globale | 1 | 1 |
| Portées de tout rôle utilisable, admis ou non par la politique | 3 | 1 |
| `auth.mfa-required` pour tout compte ayant une affectation | 2 | 3 |
| Rôles du jeton pris en compte dans l'autorisation | 4 | 26 |
| `institution-admin` non sensible | 3 | 1 |
| Garde de portée toujours ouverte | 9 | 7 |
| Durée Valkey portée de 50 à 70 s | 1 | 1 |

**Paquets** : `Microsoft.Extensions.Caching.Hybrid` 10.11.1 et `Microsoft.Extensions.Caching.StackExchangeRedis` 10.0.16 (MIT), dernières versions stables de la majeure 10 ; `StackExchange.Redis` 2.7.27 (MIT) en transitif.

**Configuration** : `ConnectionStrings:Valkey`, facultative (sans elle, cache en mémoire seule) ; `localhost:6379` dans les `appsettings.Development.json` de l'API et des workers. En environnement déployé, à fournir par variable (`ConnectionStrings__Valkey`), mot de passe compris (Task 17).

**Comportements**

- Droits : la base décide. Les rôles du jeton (`ICurrentUser.Roles`) n'accordent rien. Le journal d'audit reçoit `UserId` et `UsableRoles` ; l'enveloppe d'événement `actorUserId = UserId`.
- Cache (clé `pnmt:subject:<sub>`, identifiants, codes et dates seulement) : 10 s en mémoire, 50 s dans Valkey. HybridCache borne la copie en mémoire d'une valeur relue de Valkey au temps qui reste à celle-ci (vérifié dans ses sources 10.11.1 et par test) : sans aucune invalidation, un changement agit en 50 s au plus. Avec invalidation : en général immédiat sur l'instance et 10 s au plus sur les autres, sans garantie (une lecture en cours peut remettre l'ancien droit en cache) ; la garantie reste 60 s, la lecture du sujet étant bornée à 8 s (REV-01-012). Valkey injoignable : lecture en base, échec rapide (`FailFast`), invalidation sans exception.
- Échéances évaluées à chaque requête (`TimeProvider`, date UTC = Abidjan).
- Première connexion : avec un courriel vérifié seulement (REV-01-013), profil, `reader` et `depositor` sous verrou consultatif par `sub`. Courriel déjà porté par un autre `sub` : ni rattachement ni rôle, avertissement (identifiant du compte existant, sans courriel) à chaque requête. Compte de service sans courriel : rien.
- Portée : seuls les rôles utilisables admis par la politique de l'endpoint comptent ; portée nulle globale pour `national-admin` seulement, qui n'en admet aucune autre ; hors requête HTTP, endpoint anonyme ou sans politique de rôle : refus.

**Choix, faute de précision au plan ou au contrat**

| Choix | Détail |
|---|---|
| Date de fin d'une affectation ou d'une affiliation | Dernier jour valide (« jusqu'au », RG-035) |
| `account_end_date` | Plus aucun droit dès ce jour (« à cette date », RG-023, US-014.2) |
| « `national-admin` toujours » (Step 3) | Toujours quelle que soit la portée, mais seulement si la politique l'admet (Sécurité §2) |
| Nom affiché à la première connexion | Claim `name`, à défaut le courriel |
| Contraintes `CHECK` | Codes des rôles, statuts et sources ; portée obligatoire hors `national-admin`, `reader`, `depositor`, `supervisor` (Sécurité §3.1), et interdite pour `national-admin` |
| `IAccessModule` | Noms affichés par lot (besoin de la Task 9) |

**Écarts au plan**

| Écart | Raison |
|---|---|
| Vue `v_unit_descendants` déclarée comme table exclue des migrations, et non par `ToView` | Avec un schéma par défaut, l'instantané EF généré pour `ToView` ne se charge pas (`--migrate` échouait) |
| `ScopeGuard` dans le module Access (interface dans BB) | Il lit l'arbre par `IOrganizationModule`, que BB ne référence pas |
| `updated_at` et `xmin` sur `user_profile` | Conventions DAT §7 et ETag de `updateUser` |
| Table `batch_assignment` du DAT §8.2 non créée | Lots de numérisation : itération 05 |
| Fichiers en plus dans `BB/Security` et `BB/Persistence` (politique, portées, middleware, vue) | Une seule définition des rôles par politique pour l'autorisation et la portée |
| Tests modifiés : `AuditTrailTests` (le compte est en base ; le jeton annonce un rôle en trop, absent du journal), `IntegrationEventPublisherTests`, `ApiFixture` (`StartApi`, `CreateSettingsAsync`) | Acteur et rôles viennent désormais de la base |

**Points arbitrés par l'utilisateur le 2026-12-25** (voir « Groupe 2 — revue 2 »)

- POL-003 (back-office) : un compte suspendu dont le jeton vit encore lit le référentiel, le plan admettant « tout utilisateur authentifié » : conservé.
- Les rôles donnés à la première connexion ne produisent ni entrée d'audit ni `access.role-assigned.v1` (critère d'acceptation 6) : entrée d'audit ajoutée en Task 10, sans événement.

**Limites**

- `last_login_at` n'est pas renseigné.
- Les affiliations implicites (RG-037) et automatiques (RG-035) relèvent de la Task 11 : `ICurrentUser.Affiliations` ne porte que les affiliations enregistrées.
- Non vérifié : Valkey avec mot de passe ou TLS, charge, démarrage des hôtes en environnement `Development` avec le Compose local.

**Pour les tâches 9 à 11**

- Endpoint : `.RequireAuthorization(Policies.PolXxx)` ; handler : `await scope.CheckAsync(unitId, ct)` avant toute modification (`IScopeGuard`).
- Liste : dans `Infrastructure`, `filter.Apply(query, x => x.ScopeUnitId, db.Set<UnitDescendant>())`, après `modelBuilder.MapUnitDescendants()` dans le `DbContext` (puis une migration, sans effet SQL, pour l'instantané).
- Tout changement de compte, d'affectation ou d'affiliation : `ISubjectCache.InvalidateAsync(externalId)` **après** le commit, création de compte comprise.
- `createUser` doit donner `reader` : la première connexion ne complète pas un profil existant.
- Unicité : `UniqueViolation.GuardAsync(..., AccessConstraints.Errors)`.
- Un `Result` en échec annule toute la commande : un handler ne peut pas conserver une écriture (trace d'une tentative, par exemple) en renvoyant un échec. `[Transactional]` est refusé au démarrage sur une commande qui renvoie un `Result`.
- Conflit de version à l'enregistrement : `412 concurrency.stale` sans code dans le module.
- Tout nouveau type d'événement est comparé au catalogue, champ par champ, sans modification du test.

## Avancement Task 9

Livré le 2026-12-25 : référentiel exposé, 12 opérations (`createInstitution`, `createOrganizationUnit`, `updateOrganizationUnit`, `listOrganizationUnits`, `getOrganizationUnit`, `getOrganizationUnitHistory`, `getInstitutionSettings`, `updateInstitutionSettings`, `createDiscipline`, `updateDiscipline`, `listDisciplines`, `listPublicOrganizations`), événements `organization.unit-created.v1` et `unit-updated.v1`, audit de toutes les écritures. `currentIteration` reste à 0.

**Refus 403 des politiques d'endpoint** (décision du 2026-12-25) : `Audits<TCommand>()` sur l'endpoint et `EndpointDenialAudit` (socle), appelé par `ProblemAuthorizationResultHandler`. Entrée `denied` avec acteur, rôles utilisables, IP, agent, corrélation et ressource de la route ; rien sur un 401 ni sur une lecture. Une trace perdue ne change pas la réponse et laisse un journal critique. Un test de contrat exige la déclaration sur tout endpoint d'écriture du back-office.

**Preuves locales, dans une copie sans la Task 10 ; la CI reste à passer.** Build Release 0 avertissement, format conforme, 577 tests hors intégration verts ; WSL2 : `Organization` et `Audit` 66/66, catégorie `Integration` 153/153. Aucun paquet ajouté.

**Comportements**

- Établissement : créé avec son paramétrage par défaut ; sa modification exige `national-admin` (contrôle dans le handler). Un déplacement contrôle la portée de l'unité et du nouveau parent.
- Écritures de l'arbre : verrou, chargement, portée, `If-Match`, écriture. Validation (422) avant 404, 403, puis 428 et 412.
- `unit-updated` : non publié si seuls la ville ou le site changent, ou si rien ne change.
- `listDisciplines` : actives seulement sans authentification ; toutes, avec `active`, pour un utilisateur authentifié.
- `updateDiscipline` : `parentId` et `active` absents conservés ; `parentId` nul détache.
- `PUT` du paramétrage : remplacement complet ; `additionalRequiredFields` absent vidé, `emailDomains` absent inchangé (groupe 3, revue 1).
- Historique : du plus ancien au plus récent, `action` = `organization.update-unit`, auteur inconnu « Système ».
- Listes sans pagination (contrat) ; `type` inconnu : 400.

**Écarts**

| Écart | Raison |
|---|---|
| `IScopeFilter` et `MapUnitDescendants()` non utilisés dans Organization | Aucune liste du référentiel n'est filtrée par portée (POL-003) |
| `Pnmt.Organization` référence `Pnmt.Access.Contracts` | Nom de l'auteur dans l'historique (`IAccessModule`) |
| Abstractions de lecture `IUnitStore`, `IInstitutionSettingsStore`, `IDisciplineStore` | `Application` ne dépend pas d'`Infrastructure` |

**Limites**

- Sans filtre, `listOrganizationUnits` et `listPublicOrganizations` renvoient toutes les unités, sans pagination. **Décision de l'utilisateur (2026-12-25)** : paramètre `rootsOnly` ajouté aux deux (contrat, client web, API, tests), refusé en 422 avec `parentId` ; il sert à l'arbre du back-office (Task 14) et au choix de l'établissement sur le portail (Task 16).
- `licenseCode` sans longueur maximale, ni au contrat ni dans le code.
- Les entrées `denied` de politique n'ont pas d'unité de portée : un journal filtré par portée (itération 06) ne les montrerait pas à un `institution-admin`.

## Avancement Task 10

Livré le 2026-12-25 : `listUsers`, `createUser`, `getUser`, `updateUser`, `assignRole`, `revokeRole`, `confirmRoleAssignments` ; `IIdentityProvider` et son implémentation Keycloak ; recopie durable vers Keycloak ; `access.role-assigned.v1` et `access.role-revoked.v1` ; `Pnmt.Api --bootstrap-admin` ; audit `access.first-sign-in` dans la transaction du profil (décision du 2026-12-25).

**Preuves locales, dans une copie sans la Task 9 ; la CI reste à passer.** Build Release 0 avertissement, format conforme, 573 tests hors intégration verts ; WSL2 : `Integration` 159/159. Mutations détectées : RG-017, RG-018, RG-027 (seuil et verrou), compensation retirée. Paquet ajouté : `Microsoft.Extensions.Http.Resilience` 10.11.1 (MIT) ; aucune reprise des méthodes non sûres, hormis la suppression de compte (groupe 3, revue 1).

**Choix et écarts**

- Création : contrôles, puis Keycloak (compte désactivé, sans rôle), puis base. En cas d'échec, y compris au commit ou sur annulation, le compte créé est supprimé. Un compte présent seulement dans Keycloak n'est ni adopté ni supprimé (409).
- Compte orphelin (suppression impossible) : journal critique avec le seul identifiant externe ; le supprimer dans la console Keycloak puis recréer. Même procédure si Keycloak a créé le compte sans répondre.
- Le rôle `reader` implicite de `createUser` ne publie pas d'événement.
- Suspension et désactivation ne révoquent pas les affectations ; H2 s'applique au statut et à la date de fin de compte.
- Le changement de nom affiché n'est pas recopié dans Keycloak.
- RG-027 compte les autres `national-admin` actifs, sans date de fin de compte ni d'affectation, et **déjà connectés avec second facteur** (groupe 3, revue 1 ; auparavant : connectés au moins une fois). La connexion est datée dans `last_login_at` à chaque changement d'`auth_time`, courriel vérifié ou non, avec ou sans affiliation ; aucune écriture sur une requête ordinaire. Retirer ou suspendre un compte jamais connecté est autorisé. Tests : `US007_A_never_connected_national_admin_does_not_count`, `US007_A_pre_created_account_records_its_authentication`, `US007_Last_two_national_admins_are_protected` (acteurs rendus connectés par `NationalAsync`).
- RG-018 (décision du 2026-12-25) : statut et date de fin du compte d'un `institution-admin` actif réservés à `national-admin` (403 `user.role-not-assignable`, tracé) ; l'entreprise reste modifiable, sauf pour un prestataire ; le nom affiché n'est plus modifiable (groupe 3, revue 1). Test : `US007_An_institution_admin_account_is_managed_by_national_admins_only`.
- Les portées `institution-admin` et `digitization-provider` sont des établissements.
- Une affectation échue et non révoquée bloque la réattribution (409) jusqu'à la Task 13.
- Liste : rôle ou statut inconnu donne une page vide ; taille de page bornée à 100.
- Recopie : reprises de la politique globale (environ 11 min) puis file d'erreurs.
- Bootstrap : code 0 créé, 1 rien de créé, 2 créé avec activation en attente.
- Realm : `requiredActions` déclaré en entier ; `webauthn-register` et `CONFIGURE_RECOVERY_AUTHN_CODES` désactivés (REV-01-008) ; `UPDATE_PASSWORD` en priorité 52 pour demander le mot de passe avant le TOTP (CT-01-023).
- Orchestrateur, à la fusion : `Audits<TCommand>()` posé sur les cinq endpoints d'écriture ; `webauthn-register-passwordless` désactivé aussi, pour la même raison que REV-01-008.
- CT-01-025 : aucune opération de l'itération n'est ouverte au validateur ; la portée est prouvée par la résolution du sujet et la hiérarchie des unités, pas par un appel d'API.
- US-014.2 (désactivation à l'échéance) relève de la Task 13.

## Avancement Task 11

Livré le 2026-12-25 : `getMyProfile`, `updateMyProfile`, `requestAffiliation`, `listAffiliationRequests`, `decideAffiliationRequest`, `updateAffiliation` ; affiliation automatique (RG-035, H1), manuelle (RG-036) et implicite (RG-037) ; numéro d'étudiant chiffré (D8, RG-039) ; événements `access.affiliation-*` ; `currentIteration` = 1 (25 opérations conformes).

**Preuves locales ; la CI reste à passer.** Build Release 0 avertissement, format conforme, 591 tests hors intégration verts ; WSL2 : `Integration` 220/220, copie resynchronisée après l'ajout de `rootsOnly`. Mutations détectées (6) : portée de la décision, numéro d'étudiant révélé hors `institution-admin`, affiliation révoquée recréée, unicité de la demande en attente, RG-018 entre pairs, RG-027 sans le filtre des comptes connectés. Aucun paquet ajouté par la tâche.

**Choix et écarts**

- `auth_time` est retenu dans `last_login_at` (visible par `getUser`) ; seul un `auth_time` strictement plus récent déclenche un traitement. L'écriture change la version du compte : un `updateUser` en cours peut recevoir 412.
- Affiliation automatique échue : renouvelée à l'authentification suivante (même enregistrement, statut conservé, échéance H1), sauf si un administrateur a avancé l'échéance (groupe 3, revue 1). Jamais recréée ni renouvelée si une affiliation de cet établissement, quelle qu'en soit la source, est révoquée.
- Création et renouvellement publient `change = granted`. L'enveloppe de l'événement automatique n'a pas d'`actorUserId` ; l'audit désigne le titulaire.
- Implicite : rôles `institution-admin`, `library-manager` et `validator`, statut `staff`, source `role`, sans `id`, sans condition de second facteur. Présente dans le profil, `getUser` et `ICurrentUser.Affiliations`.
- Révocation terminale : modification ensuite en 404 ; `revoked: false` est sans effet. Date de fin modifiée entre aujourd'hui et cinq ans (borne reprise de RG-036). Modification sans changement : 200 sans événement.
- Approbation : une affiliation manuelle non révoquée du même établissement est réutilisée.
- Motif de refus : dans la demande seulement (ni événement, ni journal, ni audit). Commentaire et numéro d'étudiant absents de l'audit. Le demandeur ne relit pas son numéro.
- Nul ne décide de sa propre demande ni ne modifie sa propre affiliation (RG-035, POL-007 ; groupe 3, revue 1).
- Ajout hors liste de fichiers du plan : `IOrganizationModule.GetInstitutionIdsAsync`. `IAccessModule` non étendu (Task 12).
- Préférences de notification par défaut : courriel et dans l'application activés.
- Clé : `Pnmt__StudentNumber__Keys__1` (32 octets, base64), contrôlée au démarrage de l'API ; `--migrate` et `--bootstrap-admin` n'en ont pas besoin.
- **Recopie vers Keycloak et workers.** Établi sur la source de Wolverine 6.68.4 et par test : API et workers partagent le stockage des messages ; un worker peut reprendre un message local d'un nœud arrêté (ou une reprise planifiée). Sans configuration `Pnmt:Identity`, la recopie finissait en file d'erreurs. Correction : configuration des workers et refus de démarrer sans elle (l'API aussi depuis la revue 1 du groupe 3). Contrepartie : chaque profil de worker reçoit le secret d'administration Keycloak (à fournir au déploiement, Task 17) ; à arbitrer.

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

### Groupe 2 — revue 1 (`realisation/docs/revues/iteration-01-g2-revue-1.md`)

Rédigé avec l'aide de l'IA, à relire.

| Point | Correction |
|---|---|
| REV-01-011 | Annulation réelle, dans le socle (`Messaging/ResultRollbackPolicy`), pour toute commande renvoyant `Result` ou `Result<T>`, auditée ou non. Établi sur la source de Wolverine 6.68.4 : la transaction est ouverte en tête de chaîne, `SaveChanges`, commit et envoi de l'Outbox sont des post-traitements, et Wolverine n'annule que sur exception. Sur échec, `MessageContext.ClearAllAsync()` annule la transaction et vide les messages ; les post-traitements ne sont exécutés que sur succès. L'audit hors transaction et la réponse ne changent pas. Sur une file : acquittement sans rejeu, message marqué traité par la réception durable |
| REV-01-012 | Textes corrigés (garantie : 60 s ; effet immédiat en général) ; lecture du sujet bornée à 8 s (`SubjectStore.LoadTimeout`) ; tests de course et de borne. Protection par numéro de génération non faite (voir limites) |
| REV-01-013 | Profil créé seulement si `email_verified` vaut `true` ; sinon aucun rôle, `access.denied`. Profil existant inchangé |
| REV-01-014 | Contrainte `ck_role_assignment_national_scope`, ajoutée à la migration initiale d'Access (non livrée) |
| REV-01-015 | `DbUpdateConcurrencyException` → `412 concurrency.stale` (`GlobalExceptionHandler`) |
| REV-01-016 | Sans `validTo`, la fin est la plus tardive du jour et du début ; une date fournie antérieure au début reste refusée |
| REV-01-017 | Secteur enregistré sous `public` / `private` (`SectorCodes`) ; colonne inchangée, migration non modifiée. Les autres énumérations stockées, JSONB du paramétrage compris, utilisaient déjà les codes du contrat |
| REV-01-018 | Noms réels des tests reportés dans CT-01-067 et CT-01-068, dossiers `Audit/` et `Security/` cités comme livrés (orchestrateur) |
| REV-01-019 | `EventCatalogueTests` compare les champs sérialisés (camelCase) de chaque type d'événement au catalogue : présence, noms, aucun en trop |
| REV-01-020 | Guide A1 : `AddModuleDbContext`. A2 : libellé français par défaut admis dans les erreurs du domaine, le front affichant d'après le code (validé par l'utilisateur le 2026-12-25). A6 : `ProducesValidationProblem(422)` |

**Vérifications (2026-12-25 ; la CI reste à passer).** Windows : build Release 0 avertissement, `dotnet format --verify-no-changes` conforme, tests hors intégration verts (5 + 235 + 39 + 39 + 220 + 32 = 570). WSL2 (copie neuve, `--no-incremental`) : tests ciblés 105/105, puis toute la catégorie `Integration` 125/125. Licences, vulnérabilités et CI non rejouées ; aucun paquet ajouté ni modifié.

**Preuves par mutation** (copie WSL, corrections retirées, tests inchangés) : chacune fait échouer son test.

| Correction retirée | Échecs |
|---|---|
| 011, politique non enregistrée | les 3 tests de `RollbackOnFailureTests`, le cas `fail` de `Refused_or_failed_command…`, le test de chaîne générée (`deny` et `throw` étaient déjà annulés : rien n'était écrit, ou une exception) |
| 012, borne de lecture | `US007_Subject_load_is_abandoned_before_ten_seconds` (30 s). Le test de course passe aussi sans la borne ; il échoue si la durée Valkey passe à 70 s |
| 013 | `Unverified_email_gives_no_profile_and_does_not_reserve_the_address` |
| 014 | `National_administrator_cannot_be_stored_with_a_scope` |
| 015 | `Second_writer_of_the_same_version_gets_412_concurrency_stale` |
| 016 | `Deactivation_before_a_future_start_ends_on_the_start_date` |
| 017 | `Sector_is_stored_under_its_contract_code` (2 cas) |
| 019, champ renommé | `Serialized_fields_of_every_event_are_those_of_the_catalogue` |

**Limites**

- 011 : l'annulation porte sur la transaction Wolverine, donc sur le `DbContext` de la commande. Une écriture faite par un autre contexte, une autre connexion ou un service externe (Keycloak, S3) n'est pas annulée.
- 011 : un `Result` en échec ne doit plus servir à conserver une écriture ; `[Transactional]` est refusé au démarrage sur ces commandes. Guide A4 et A9 alignés.
- 012 : après une invalidation, une lecture en cours peut servir l'ancien droit jusqu'à 60 s. Un numéro de génération ne couvrirait ni l'écriture du cache après la lecture ni les autres instances : non fait. Une lecture de plus de 8 s échoue (`500`) au lieu d'attendre.
- 013 : un compte dont le courriel n'est pas vérifié n'a aucun accès ; le realm impose `verifyEmail`.
- Fichiers en plus : `Messaging/{ResultRollbackPolicy,DiscardOnFailureFrame,EndOfSuccessBlockFrame,ResultRollback}.cs`, `SectorCodes.cs`, et les essais (`RefusalApiFixture`, `RefusedCommands`, `RollbackOnFailureTests`, `ConcurrentWriteTests`, `RenameForTest`, `RenameForTestHandler`, `WriteGate`). `ApiFixture.QueueDepthAsync(queue)` remplace la méthode de `LedgerApiFixture`.

### Groupe 2 — revue 2 (`realisation/docs/revues/iteration-01-g2-revue-2.md`, verdict Conforme)

Les dix points de la revue 1 sont levés. Trois points mineurs, corrigés par l'orchestrateur sans nouveau tour (donc non revus par le relecteur) :

| Point | Correction |
|---|---|
| REV-01-021 | Une commande dont la chaîne produit plus d'un `Result` est refusée au démarrage (`ResultRollbackPolicy`, devenue publique pour être testée sans Docker) |
| REV-01-022 | Guide A4 : une commande appelée depuis un handler a sa propre transaction et n'est pas annulée avec l'appelante. Commentaire d'`AuditContext` ajusté |
| REV-01-023 | `ResultRollbackPolicyTests` : deux handlers et `[Transactional]` refusés au démarrage, cas normal accepté |

**Vérifications sur l'état final (2026-12-25 ; la CI reste à passer).** Windows : build Release 0 avertissement, format conforme, 573 tests hors intégration verts, licences conformes. WSL2, copie neuve : `Integration` 125/125. Un premier passage a donné 122/125 : les handlers d'essai invalides étaient découverts par l'hôte de `MessagingHostFixture` ; renommés sans le suffixe `Handler`.

**Décisions de l'utilisateur au point d'arrêt du groupe 2 (2026-12-25)** : les quatre recommandations sont validées.

| Sujet | Décision |
|---|---|
| Refus 403 des politiques d'endpoint absents du journal d'audit | Tracer ceux des opérations d'écriture, en Task 9 (critère d'acceptation 6) ; pas les 401, sans acteur identifié |
| Rôles de la première connexion sans entrée d'audit | Ajouter l'entrée d'audit en Task 10, sans événement |
| Compte suspendu lisant le référentiel (POL-003) jusqu'à l'expiration du jeton | Conserver : lecture seule, conforme au plan |
| Guide A2 : libellé français par défaut admis dans les erreurs du domaine | Admis ; le front affiche d'après le code |

**Décisions de l'utilisateur sur le groupe 3 (2026-12-25)** : neuf recommandations validées, inscrites dans les règles, le contrat et la recette avant le code.

| N° | Décision | Où |
|---|---|---|
| 1 | Pas de traitement de sa propre demande d'affiliation ni de modification de sa propre affiliation | RG-035, POL-007 |
| 2 | Date de fin d'une affiliation automatique avancée par un administrateur : respectée | RG-035 |
| 3 | Un `institution-admin` peut suspendre un prestataire de sa portée ; réactivation par un `national-admin` | RG-023 |
| 4 | Il ne réactive pas un compte suspendu par un `national-admin` | RG-018 |
| 5 | Domaines de courriel : `national-admin` seul | RG-006, POL-008, US-005 |
| 6 | Il ne renomme ni un `national-admin` ni un autre `institution-admin` | RG-018 |
| 7 | Un `national-admin` peut retirer une date de fin de compte, sauf pour un prestataire | RG-018, RG-023 |
| 8 | Courriel déjà utilisé : `409` accepté, bien qu'il révèle l'existence du compte | RG-015 |
| 9 | Minimum de deux `national-admin` : comptés après une connexion avec second facteur | RG-027 |

Décision de l'utilisateur du 2026-12-28 : un `institution-admin` ne repousse pas une date de fin de compte fixée par un `national-admin` (RG-018). Précisions de l'orchestrateur, validées par l'utilisateur le même jour : cette date sert de plafond, sinon l'avancer puis la repousser contournerait la règle ; une date déjà en base, d'origine inconnue, compte comme nationale.

Précisions de l'orchestrateur, validées par l'utilisateur le 2026-12-28 : la décision 1 vaut pour tous les rôles, `national-admin` compris ; la désactivation d'un prestataire reste au `national-admin` ; la décision 4 couvre aussi la désactivation ; une date plus tardive fixée par un administrateur rétablit le renouvellement ; `emailDomains` absent signifie « inchangé », liste vide « tous retirés ».

### Groupe 3 — revue 1 (`realisation/docs/revues/iteration-01-g3-revue-1.md`)

Rédigé avec l'aide de l'IA, à relire. Les neuf décisions validées (tableau ci-dessus) sont codées dans le même lot.

| Point | Correction |
|---|---|
| REV-01-024 | Compte portant `digitization-provider` non révoqué, affectation échue comprise : pour un `institution-admin`, date de fin, entreprise et réactivation refusées (403 `user.role-not-assignable`, tracé). Seule la suspension d'un compte actif reste ouverte (décision 3) |
| REV-01-025 | Contrat corrigé par l'orchestrateur. Toute réponse des hôtes d'API des tests d'intégration est validée contre le schéma de son opération (`Fixtures/Contract/`) : corps, type de contenu, champ non prévu refusé, mot-clé de schéma inconnu refusé. 400, 401, 415 et 500 non déclarés sont validés comme `Problem`. Les en-têtes ne sont pas vérifiés. Validateur maison sur YamlDotNet (déjà référencé dans la solution) : aucun paquet nouveau |
| REV-01-026 | `RequireIdentityProvider` au démarrage de l'API servie et de `--bootstrap-admin` (refus avec message, code 1) ; pas pour `--migrate` |
| REV-01-027 | Activation en attente dans la table `access.pending_activation` (séparée pour ne pas changer l'`ETag` du compte), supprimée après l'envoi |
| REV-01-028 | RG-027 ne contrôle que la pose ou l'avancement d'une date de fin |
| REV-01-029 | Date de fin nouvelle refusée si elle n'est pas à venir (422 `accountEndDate`) |
| REV-01-030 | `reader` sans portée (422 `scopeUnitId`) et contrainte `ck_role_assignment_reader_scope` |
| REV-01-031 | `InputGuard` (socle) : U+0000 refusé dans la requête et le corps JSON, à toute profondeur ; 422 si l'opération le déclare, sinon 400 ; aucune valeur journalisée |
| REV-01-032 | Seul le `DELETE` de compte est repris ; 404 = succès |
| Décisions 1, 2 | 403 `user.self-change-forbidden`, contrôlé une fois la demande ou l'affiliation trouvée (une affiliation absente sous son propre identifiant reste 404). Colonne `affiliation.end_date_brought_forward` |
| Décision 4 | Colonne `user_profile.status_liftable_by_institution`, fausse par défaut : lignes antérieures et changements automatiques comptent comme nationaux (la Task 13 doit la laisser fausse). Sur un tel compte arrêté, un `institution-admin` ne change pas le statut, même pour le durcir. Un `national-admin` qui renvoie un statut le reprend à son compte |
| Décision 5 | Comparaison des domaines normalisés, sans ordre ; liste différente : 403 `access.denied`, rien n'est enregistré |
| Décision 6 | Renommage d'un `institution-admin` ou d'un `national-admin` refusé à un `institution-admin` |
| Décision 7 | `accountEndDate` absent ou nul distingués à la désérialisation ; retrait réservé au `national-admin`, interdit pour un prestataire (422). Le retrait déclenche la recopie (l'activation Keycloak dépend de la date). Retirer une date inexistante est sans effet |
| Décision 8 | Aucun code |
| Décision 9 | Colonne `user_profile.mfa_login_at`, datée à la première requête avec `acr=mfa`, indépendamment d'`auth_time`, sans invalider le cache (l'écriture, sans effet ensuite, peut être refaite tant que le cache n'a pas expiré). La date change une fois l'`ETag` du compte. Les comptes existants ne comptent qu'après une nouvelle requête avec second facteur |

Migration ajoutée : `AddGroup3ReviewRules` (les initiales, commitées, ne sont pas réécrites). Tests adaptés sans affaiblissement : déclaration de domaines par un `national-admin` ; `US007_A_never_connected_national_admin_does_not_count` (le compte « jamais connecté » ne peut plus agir, sous peine d'être compté) ; renommage entre pairs désormais refusé. Onboarding : secret d'identité exigé au démarrage de l'API.

**Vérifications (2026-12-28 ; la CI reste à passer).** Windows : build Release `--no-incremental` 0 avertissement, `dotnet format --verify-no-changes` conforme, 604 tests hors intégration verts (5 + 235 + 55 + 56 + 33 + 220). WSL2, copie neuve : build 0 avertissement, les mêmes 604, puis `Integration` 236/236 en deux lots parallèles (49 `Identity`, 187 autres). Un premier passage a donné 233/236 : la date du second facteur relisait le sujet et vidait le cache (deux tests de révocation), et le refus sur soi précédait le 404 d'une affiliation d'autrui ; code corrigé, tests inchangés. Le validateur de contrat n'a signalé aucun autre écart. Licences, vulnérabilités, web et CI non rejoués ; aucun paquet nouveau.

Contrôle de l'orchestrateur sur le même état (2026-12-28) : build 0 avertissement, format conforme, 604 hors intégration, `Integration` 236/236 en copie WSL neuve, web complet (lint, format, types, tests, build, client d'API stable), contrat valide, licences npm et NuGet conformes, gitleaks sans fuite. Vulnérabilités et CI non rejouées.

**Preuves par mutation** (copie WSL, `--no-incremental`, tests inchangés) : chaque correction retirée fait échouer son test.

| Correction retirée | Test en échec |
|---|---|
| Décision 1 (deux handlers) | `RG035_Nobody_decides_or_changes_their_own_affiliation` |
| Décision 2 | `RG035_An_end_date_brought_forward_is_not_renewed` |
| Décision 3, puis REV-01-024 | `US014_An_institution_admin_may_only_suspend_a_provider` |
| Décision 4 | `RG018_An_institution_admin_does_not_lift_a_national_decision` |
| Décision 5 | `US005_Email_domains_are_changed_by_national_admins_only` |
| Décision 6 | `US007_An_institution_admin_account_is_managed_by_national_admins_only` |
| Décision 7 | `RG018_Only_a_national_admin_removes_an_account_end_date` |
| Décision 9 (comptage, puis enregistrement) | `US007_A_national_admin_counts_after_a_second_factor_sign_in` |
| 025, champ d'un DTO renommé | les 4 tests de `DisciplineTests` (`ContractViolationException`) |
| 026 | 2 tests de `StartupRequirementsTests` |
| 027 | `US006_Activation_email_waits_for_the_account_to_be_active` |
| 028 | `US007_Postponing_a_national_admin_end_date_is_allowed` |
| 029 | `US007_A_past_account_end_date_is_refused_on_update` |
| 030 | `US006_The_reader_role_takes_no_scope` |
| 031 | `Null_character_is_refused_as_invalid_input` |
| 032 | `Failed_creation_deletes_the_account_even_after_a_first_refusal` |

**Limites**

- Effets sur la suite : Task 13, désactivation automatique sans marquer l'arrêt comme levable ; Tasks 14 à 16, nouveaux 403, `emailDomains` en lecture seule pour l'`institution-admin`, `null` pour retirer une date ; Task 17, secret d'identité requis par l'API.

### Groupe 3 — revue 2 (`realisation/docs/revues/iteration-01-g3-revue-2.md`)

Rédigé avec l'aide de l'IA, à relire. Dernier tour : la vérification revient à l'orchestrateur.

| Point | Correction | Test |
|---|---|---|
| REV-01-033 | `ThrowOnBadRequest` : les erreurs de liaison passent par `GlobalExceptionHandler` (400 ou 415, `request.invalid`), non journalisées. Si l'en-tête `Accept` exclut le JSON, la réponse est écrite quand même, pour que l'exception (qui reprend la valeur) ne soit pas relancée. Le 415 du routage, sans corps, est complété dans `UsePnmtInputGuard` | `UnreadableRequestTests` (7 cas ; journaux de toutes catégories au niveau `Trace`, sauf les lignes d'hébergement qui reprennent l'URL, écartées aussi au niveau livré) |
| REV-01-034 | `assignRole` prend le verrou `access.national-admins` de `updateUser`, `revokeRole` et du bootstrap, avant toute lecture | `RG023_A_provider_keeps_its_end_date_and_company_under_concurrency` (date, entreprise) |
| REV-01-035 | Verrou des affiliations du compte, pris avant lecture par la connexion, `updateAffiliation` et `decideAffiliationRequest`. Ordre : demande puis compte ; la connexion le prend avant d'écrire la ligne du compte. Aucune commande ne prend les deux verrous dans l'ordre inverse, ni le verrou national avec celui-ci. La connexion attend, elle n'échoue pas | `RG035_A_sign_in_does_not_overwrite_an_end_date_being_brought_forward`, `RG035_An_approval_does_not_overwrite_a_concurrent_update` |
| REV-01-036 | Valeur ou nom indécodable : saisie refusée ; jeu de caractères inconnu : 415 | `Null_character_is_refused_as_invalid_input` |
| REV-01-037 | `statusReservedToNational` : compte non actif, et arrêt non levable ou rôle `digitization-provider` non révoqué (échu compris), `institution-admin` ou `national-admin` actif. Une requête de plus par page. `before` et `after` de l'audit portent `statusLiftableByInstitution` | `RG018_A_stop_reserved_to_national_administrators_is_exposed_and_audited` |

**Plafond de date de fin (décision du 2026-12-28, RG-018).** Colonne `user_profile.national_end_date_ceiling`, fixée par la date qu'un `national-admin` pose ou renvoie (`createUser`, `updateUser`), effacée quand il la retire ; `--bootstrap-admin` ne pose pas de date. Au-delà du plafond : 403 `access.denied`, rien d'enregistré. `before` et `after` de l'audit la portent. Migration ajoutée (`AddNationalEndDateCeiling`), qui fait un plafond de chaque date déjà en base. Tests : `RG018_A_national_end_date_is_a_ceiling_for_institution_admins`, `RG018_Existing_end_dates_become_ceilings` (retour à la migration précédente, lignes ajoutées, reprise).

La simultanéité est réelle : `StatementGate` retient la première écriture par un déclencheur propre au test, le temps que la seconde requête aboutisse ou attende.

**Vérifications (2026-12-28 ; la CI reste à passer).** Windows : build Release `--no-incremental` 0 avertissement, format conforme, 604 tests hors intégration verts (5 + 235 + 55 + 56 + 33 + 220). WSL2, copie neuve : build 0 avertissement, les mêmes 604, `Integration` 250/250 (49 `Identity`, puis 201 autres). Un premier passage en deux lots parallèles a échoué sur 27 tests, tous à l'initialisation de leur fixture (délais dépassés au démarrage des conteneurs, charge de la machine jusqu'à environ 49) ; rejoué en deux lots successifs, sans modifier de délai. Licences, vulnérabilités, web, redocly et CI non rejoués ; aucun paquet ajouté.

Contrôle de l'orchestrateur sur l'état final (2026-12-28), code relu : build 0 avertissement, format conforme, 604 hors intégration, `Integration` 250/250 en copie WSL neuve (deux lots successifs, 37 + 213), web complet, contrat valide, licences npm et NuGet conformes, aucun paquet NuGet vulnérable, gitleaks sans fuite. Ces corrections n'ont pas été revues par un relecteur (deux tours au maximum) ; clôture du groupe 3 acceptée ainsi par l'utilisateur le 2026-12-28.

**Preuves par mutation** (copie WSL, `--no-incremental`, tests inchangés) :

| Correction retirée | Test en échec |
|---|---|
| 033 : `ThrowOnBadRequest` | 7 cas de `UnreadableRequestTests` |
| 033 : exception de liaison journalisée | 6 cas sur 7 (valeur retrouvée dans les journaux) |
| 033 : corps du 415 de routage | le cas `text/plain` |
| 034 : verrou dans `assignRole` | les 2 cas de `RG023_A_provider_keeps_its_end_date_and_company_under_concurrency` |
| 035 : verrou à la connexion | `RG035_A_sign_in_does_not_overwrite_an_end_date_being_brought_forward` |
| 035 : verrou dans la décision | `RG035_An_approval_does_not_overwrite_a_concurrent_update` |
| 035 : verrou dans `updateAffiliation` | les 2 tests précédents |
| 036 : chaîne indécodable, puis jeu de caractères | `Null_character_is_refused_as_invalid_input` |
| 037 : rôle réservé, puis origine auditée | `RG018_A_stop_reserved_to_national_administrators_is_exposed_and_audited` |
| Plafond : contrôle, puis pose à la modification et à la création | `RG018_A_national_end_date_is_a_ceiling_for_institution_admins` |
| Plafond : reprise des lignes | `RG018_Existing_end_dates_become_ceilings` |

### Groupe 4 (tâches 12 et 13) — préparation du contrat (2026-12-28)

Référence de base : `0cd31f0` (groupe 3), CI verte (déclaré par l'utilisateur le 2026-12-28). Ajouts de l'orchestrateur avant le code, à valider par l'utilisateur au point d'arrêt :

| Sujet | Choix |
|---|---|
| Préavis d'échéance | Nouvel événement `access.affiliation-expiring.v1` : le plan fait envoyer ce courriel par une tâche du module Access, qui ne publie pas les commandes de Notification |
| `notification.send.v1` | `variables` limitées aux identifiants, codes et dates ; adresse, noms et motif relus à l'envoi |
| `access.affiliation-changed.v1` | Non consommé en V1 : la matrice RG-250 n'a pas de gabarit |
| Tables | `notification.notification` et `<module>.scheduled_job` décrites au DAT §8.8 |
| Comptes ordinaires échus | Statut inchangé (seul le prestataire est désactivé, RG-023), mais recopie vers Keycloak à l'échéance, pour y fermer aussi la connexion |

Décisions de l'utilisateur (2026-12-28) : préavis au prestataire 30 jours avant la fin de son compte (nouvel événement `access.provider-account-expiring.v1`) et purge de l'historique d'envoi après 6 mois, dans le traitement quotidien. Origine de ces questions : RG-252 rend obligatoire une notification d'« expiration de compte prestataire » que la matrice RG-250 ne prévoit pas ; la durée de 6 mois de l'historique d'envoi (DAT §7) n'a pas de tâche de purge au plan.

Décision de l'utilisateur (2026-12-28) : WSL ne sert plus qu'aux tests d'intégration ciblés, le poste étant saturé ; la campagne complète passe par la CI (plan, Q5). Le groupe 5 ne démarre pas avant une CI verte sur le groupe 4.

### Groupe 4 — corrections de la revue 1 (`realisation/docs/revues/iteration-01-g4-revue-1.md`)

Corrections du 2026-12-28, rédigées avec l'aide de l'IA, à relire. Décisions de l'utilisateur transmises par l'orchestrateur : REV-01-038 option A, REV-01-042 option B. Contrat, règles, DAT, guide et recette mis à jour par l'orchestrateur.

| Point | Correction | Preuve |
|---|---|---|
| 038 | Préavis selon le critère de la désactivation. Un `national-admin` retire la date de fin d'un prestataire sans rôle en cours ; colonne `user_profile.provider_ended_on` (migration `AddProviderEndedOn`), audit avant et après ; une affectation terminée avant ce jour ne compte plus, pour la protection, le préavis, la désactivation et l'annuaire | `US014_Removing_the_end_date_ends_the_provider_status`, `A_provider_whose_role_has_expired_is_still_warned_before_being_disabled` ; mutations M38a, M38b |
| 039 | Abandon sur les seuls codes étendus du Guide A11. MailKit 5.2.0 n'expose pas le code étendu : il est lu en tête de `ResponseText`, avec ou sans annonce d'`ENHANCEDSTATUSCODES` (vérifié par test dans les deux cas) | `SmtpRefusalTests` (sans conteneur), `Unavailable_smtp_is_retried_then_dead_lettered` (`550 5.7.1`, `550`) ; M39 |
| 040 | Test des traitements jusqu'aux courriels reçus | `Expired_role_email_gives_the_end_date` ; M40 |
| 041 | Envoi non `sent` et aucun courriel vérifiés avant le dernier worker ; assertion de journal sans effet retirée | M41 (API en consommation) |
| 042 | `RoleRevokedV1.EndDate` facultatif, rempli pour `expired` ; le courriel indique « Dernier jour de validité », sans limite d'ancienneté, compte désactivé compris | `Expired_role_email_gives_the_end_date`, `A_revocation_without_end_date_is_still_read` ; M42 |
| 043 | Reprises 15 min, 1 h, 4 h ; remise à zéro au succès et à chaque échéance ; `Busy` à 15 min sans compter ; jamais au-delà de 01:00 suivante | `Retries_of_a_failing_job_are_spaced_and_never_pass_the_next_deadline` (horloge factice) ; M43 |
| 044 | Hors `Development` et `Test`, seuls `StartTls` et `SslOnConnect` ; identifiant avec `None` refusé partout | `Background_worker_does_not_start_without_encryption`, `Background_worker_starts_with_an_accepted_connection_security` ; M44 |

Tests ajustés parce que la règle ou le support a changé :

- `A_provider_stays_protected_once_its_expired_role_is_revoked` n'attend plus `422` au retrait de la date par le `national-admin` (RG-023 modifiée) ; le retrait est couvert par le test US014 ci-dessus.
- `No_provider_notice_for_…` ne porte plus le rôle échu, qui reçoit désormais le préavis.
- `Unavailable_smtp_is_retried_then_dead_lettered` lit la file de rejet au lieu de la compter : le compte du courtier retarde sur la file, que les cas partagent.

**Vérifications** : Windows, build Release 0 avertissement, format conforme, 618 tests hors intégration. WSL, copie neuve, tests ciblés (`Notification`, `Access`, `ExpiredProviderTests`, `HostTopologyTests`, `MigrationTests`) : 164/164, et contrat 33/33. Mutations : 8 sur 8 détectées (M38a, M38b, M39 à M44), chacune sur la copie WSL seule. **La campagne `Integration` complète et la CI restent à passer.** Non rejoués : web, `schema.d.ts`, lint du contrat, licences (aucun paquet ajouté), serveur SMTP réel.

Complément de l'orchestrateur : un prestataire **suspendu** reçoit aussi le préavis, puisqu'il est désactivé à sa date de fin (RG-023 précisée) ; test `A_suspended_provider_is_noticed_like_an_active_one`. Seul un compte déjà désactivé n'en reçoit pas.

### Groupe 4 — clôture (revue 2, `realisation/docs/revues/iteration-01-g4-revue-2.md`, 2026-12-28)

Verdict **Conforme** : REV-01-038 à 045 corrigés, aucune régression. Deux points mineurs corrigés ensuite par l'orchestrateur, sans troisième tour : REV-01-046 (trois textes décrivaient l'ancienne règle) et REV-01-047 (courriel de préavis : « Dernier jour de validité du compte », exact aussi pour un compte suspendu).

Contrôles sur l'état final : build Release 0 avertissement, format conforme, 618 tests hors intégration, licences conformes, aucun paquet vulnérable, gitleaks sans fuite ; WSL ciblé `Notification` et `Access.JobsTests` 79/79. Avant les deux corrections de texte, le relecteur a obtenu 151/151 sur la sélection ciblée plus large. **La campagne `Integration` complète reste à prouver en CI**, avec la limite de connexions PostgreSQL portée à 300 dans les tests.

À prévoir : à la première exécution sur une base déjà remplie, chaque rôle échu, même ancien, déclenche un courriel la même nuit (décision RG-250).

## Avancement Task 12

Livré le 2026-12-28 (rédigé avec l'aide de l'IA, à relire) : files `pnmt.notification.*` avec `.dlq`, commande `notification.send.v1` par destinataire, table `notification.notification`, envoi SMTP, gabarits français en texte brut (dont `access.provider-account-expiring`), commande de purge à 6 mois. Paquet ajouté : MailKit 5.2.0 (MIT ; aucune vulnérabilité signalée par `dotnet list package --vulnerable`, licences conformes).

**Preuves (2026-12-28). La campagne d'intégration complète n'a pas tourné : elle reste à passer en CI** (décision de l'utilisateur : WSL réservé aux tests ciblés).

- Windows : build Release 0 avertissement, format conforme, 604 tests hors intégration verts.
- WSL2, ciblé (`Notification`, `Access`, `Platform`, `Messaging`, `Security.ScopeTests`) : 133/134. L'échec venait d'un test qui laissait une reprise planifiée au suivant (10 essais comptés au lieu de 6) ; test corrigé sans assertion affaiblie, puis `Notification` 22/22. Les autres tests d'intégration n'ont pas été exécutés.
- Mutations détectées (11) : rejeu d'un envoi réglé, préférence ignorée, demandeur prévenu, filtre des administrateurs utilisables, texte du prestataire, borne et lots de la purge, refus définitif retenté, contrôle de démarrage retiré, file non quorum, adresse journalisée. Les deux premières sur `US011` ont été refaites sur une copie reconstruite (la copie de test gardait des binaires d'une mutation précédente).
- Défaut trouvé par les tests et corrigé : les `.dlq` étaient créées en `classic`.

**Choix et hypothèses**

- Une file par sujet : `role-changed`, `affiliation-requested`, `affiliation-decided`, `affiliation-expiring`, `provider-account-expiring`, `send`. Les `.dlq` sont aussi en quorum (Wolverine les crée en `classic` par défaut).
- Variables de la commande : identifiants, codes et dates. Adresse, noms d'unité et motif du refus relus à l'envoi. `IAccessModule` étendu de `GetContactAsync`, `GetInstitutionAdminIdsAsync`, `GetAffiliationDecisionAsync`. Seul `recipientUserId` est porté (pas de `recipientEmail`).
- Gabarits obligatoires : tous sauf `access.affiliation-requested`. Compte inconnu : envoi `skipped`.
- Destinataires institution-admin : rôle non révoqué ni échu sur l'établissement, compte actif dont la fin n'est pas atteinte ; le demandeur est exclu.
- Aucun courriel pour `reader` et `depositor` à l'inscription : la première connexion n'émet aucun événement, donc aucun filtrage.
- Liens : portail `/mon-compte` (y compris le prestataire) ; back-office `/demandes-affiliation`. Ces écrans n'existent pas encore : les tâches 15 et 16 doivent reprendre ces chemins.
- Aucun nom de personne dans les courriels.
- Refus définitif de l'adresse (code étendu désignant la boîte, Guide A11 ; corrigé en revue 1, REV-01-039) ou adresse illisible : `failed`, journal d'erreur sans adresse, pas de reprise ni de `.dlq`. Toute autre erreur, dont un `550` sans code étendu ou en `5.7.x` : politique de reprise puis `.dlq`, exception sans cause jointe (elle pourrait porter l'adresse).
- Écart au Guide A11 : `AddStandardResilienceHandler` ne couvre que HTTP ; pour SMTP, délai maximal (15 s, 30 au plus) et reprises Wolverine.
- Doublon résiduel : arrêt entre l'acceptation par le serveur et la validation en base, ou réponse « 250 » perdue (délai, coupure). Le renvoi porte le même `Message-ID`.
- Purge : toutes les lignes créées depuis plus de 6 mois (borne stricte), par lots de 1000, index `ix_notification_created_at`. Un second envoi supposerait la relivraison du même `eventId` plus de 6 mois après : les reprises durent environ 11 minutes, un message traité est acquitté, et un message en `.dlq` n'a pas été envoyé. Seul le rejeu manuel d'une copie déjà traitée (restauration du broker ou de la base) le permettrait.

**Reste à faire et effets sur la suite**

- Purge planifiée à la fusion avec la tâche 13 (`NotificationHistoryPurgeJob`, voir « Groupe 4 — fusion »).
- Tâche 13 : publie `AffiliationExpiringV1`, `ProviderAccountExpiringV1` ; pour `RoleRevokedV1`, passer `scopeUnitId` à `PublishAsync` pour que le nom d'unité figure dans le courriel.
- Tâche 17 : fournir au worker `background` la configuration `Pnmt:Smtp` et `Pnmt:Notification` (secrets par variables d'environnement).
- Non vérifié : serveur SMTP réel (TLS, authentification), images Docker, deux workers traitant le même message, CI.

## Avancement Task 13

Livré le 2026-12-28 : traitements d'échéance quotidiens du profil `background`, préavis de fin d'un compte prestataire compris (ajout du 2026-12-28). Rédigé avec l'aide de l'IA, à relire.

### Ce qui est livré

- `BB/Scheduling/DailyJob` : 01:00 (Abidjan = UTC), et au démarrage si la dernière échéance manque ; verrou consultatif PostgreSQL ; marque dans `<schéma>.scheduled_job` ; `TimeProvider` partout. Traitement par lots de 100, curseur sur l'identifiant.
- Quatre tâches : `access/expired-accounts`, `access/affiliation-deadlines`, `access/student-number-erasure`, `audit/audit-partitions`.
- Six traitements d'élément, chacun une commande avec sa transaction, son audit (acteur système) et ses messages par l'Outbox : `access.expire-provider-account`, `access.expire-account`, `access.expire-role-assignment`, `access.expire-affiliation`, `access.notify-affiliation-expiry`, `access.erase-student-number`, plus `access.notify-provider-expiry`.
- Migrations ajoutées `AddExpiryTracking` (Access : colonnes `affiliation.expiry_published_for` et `expiry_notice_end_dates`, tables `account_expiry_mark` et `scheduled_job` ; Audit : table `scheduled_job`). Aucune migration existante modifiée, aucun paquet ajouté.
- `Pnmt.Workers/Program.cs` : inscription des tâches pour le seul profil `background`.

### Comportements et choix, faute de précision

| Sujet | Choix |
|---|---|
| « Exécution du jour manquante » | La dernière échéance de 01:00 passée : avant 01:00, c'est celle de la veille |
| Échec | Élément journalisé (identifiant et type d'erreur seuls), les autres continuent ; le jour n'est pas marqué ; reprises après 15 min, 1 h puis 4 h, sans dépasser l'échéance suivante (REV-01-043). Chaque reprise d'un élément qui échoue ajoute une entrée d'audit `failed` |
| Prestataire réactivé par un `national-admin` sans nouvelle date | Désactivé de nouveau à l'exécution suivante |
| Destinataire du préavis prestataire | Même critère que la désactivation (`MakingProvider`), compte actif ou suspendu (REV-01-038) |
| Fenêtre du préavis prestataire | Date de fin après aujourd'hui et à 30 jours au plus |
| Fenêtre du préavis d'affiliation | D'aujourd'hui (dernier jour valide) à 30 jours ; envoyé aussi pour le compte suspendu ou désactivé, les règles n'en disant rien ; une affiliation créée à moins de 30 jours de sa fin est annoncée la nuit suivante |
| Une date, un préavis | Les dates annoncées sont conservées : revenir à une date déjà annoncée n'envoie rien |
| Marques des comptes | Table `access.account_expiry_mark` : marquer ne change pas l'ETag du compte |
| Numéro d'étudiant | En jours calendaires : effacé à l'exécution du 30e jour après celui de la décision ; approbations et refus |
| Affiliations | Toutes sources ; la première exécution sur une base existante publie toutes les échéances passées |
| Partitions | Trois mois suivants ; ni commande ni entrée d'audit (maintenance technique). Mois déjà présent dans la partition par défaut : erreur journalisée, les autres mois sont créés, la tâche reste à faire et se répète (15 min, 1 h, puis toutes les 4 h) jusqu'à intervention |

### Protection d'un prestataire après révocation de son affectation échue

La protection (`IsProviderAsync`, `statusReservedToNational`) reposait sur une affectation non révoquée, échue comprise. Elle compte désormais aussi l'affectation révoquée dont la date de fin est antérieure au jour de la révocation (`ProviderAssignments.MakingProvider`). Une révocation manuelle ne porte que sur une affectation non échue : elle continue de lever la protection. Depuis la revue 1 (REV-01-038), le retrait de la date de fin par un `national-admin`, une fois le rôle terminé, met fin à la qualité de prestataire. Tests : `A_provider_stays_protected_once_its_expired_role_is_revoked`, `A_provider_role_revoked_by_hand_protects_nothing`.

### Brancher une tâche d'un autre module

1. `modelBuilder.MapScheduledJobs()` dans le `DbContext` du module, puis une migration (`<schéma>.scheduled_job`).
2. Une classe dérivée de `DailyJob` : `Schema`, `Name`, et `RunAsync(today, ct)` qui renvoie le nombre d'échecs (0 : le jour est marqué) ; `ForEachAsync` si le travail porte sur des éléments.
3. `services.AddHostedService<...>()` dans une méthode `Add<Module>DailyJobs`, chaînée dans `Pnmt.Workers/Program.cs`.

### Vérifications

Ce qui a réellement tourné le 2026-12-28, sur l'état final du code.

Sous Windows (complet) :

- `dotnet build -c Release --no-incremental` : 0 avertissement, 0 erreur.
- `dotnet format --verify-no-changes` : conforme.
- Tests hors intégration : 604 réussis, 0 échec (5 + 235 + 55 + 33 + 56 + 220).

Sous WSL (tests ciblés seulement, décision de l'utilisateur) :

- `Access.*`, `Audit.*`, `ExpiredProviderTests`, `BootstrapAdminTests`, `HostTopologyTests`, `RollbackOnFailureTests`, `ScopeTests` : 150/150 au premier essai.
- Après renforcement de `A_failed_run_is_retried_by_the_host_which_keeps_running` : `JobsTests` 26/26.

**La campagne d'intégration complète n'a pas été passée sur l'état final : elle reste à passer en CI.** Une campagne complète antérieure avait échoué (`53300: too many clients already`, plus un test de tâche) ; les corrections des fixtures n'ont pas été revérifiées sur l'ensemble. À surveiller après fusion avec la Task 12, qui ajoute des connexions.

Preuves par mutation (règle cassée, le test désigné échoue) : 20 sur 20 détectées.

| Mutation | Test en échec |
|---|---|
| M01 échéance stricte | `US014_Expired_provider_account_is_disabled` |
| M02 arrêt levable par l'établissement | `A_suspended_provider_is_disabled_and_only_a_national_admin_lifts_it` |
| M03 protection perdue à la révocation d'échéance | `A_provider_stays_protected_once_its_expired_role_is_revoked` |
| M04 toute révocation protège | `A_provider_role_revoked_by_hand_protects_nothing` |
| M05 affectation du dernier jour révoquée | `An_expired_assignment_is_revoked_once_and_can_be_granted_again` |
| M06 recopie sans marque | `Another_expired_account_is_copied_to_the_identity_provider_once_per_end_date` |
| M07 préavis prestataire sans marque | `US014_Provider_expiry_notice_is_sent_once` |
| M08 préavis à 31 jours | `US012_Expiry_notice_is_sent_once`, `US014_Provider_expiry_notice_is_sent_once` |
| M09 préavis d'affiliation sans marque | `US012_Expiry_notice_is_sent_once` |
| M10 échéance d'affiliation sans marque | `US012_Expiry_notice_is_sent_once` |
| M11 sans verrou des affiliations | `A_renewal_in_progress_is_waited_for_before_the_expiry_is_read` |
| M12 numéro effacé un jour trop tôt | `The_student_number_is_erased_thirty_days_after_the_decision` |
| M13 un seul lot | `Items_beyond_one_batch_are_all_processed` |
| M14 sans verrou de tâche | `Two_workers_run_a_job_only_once` |
| M15 jour marqué malgré un échec | `A_failed_run_is_retried_…`, `A_failing_item_is_isolated_…` |
| M16 élément en échec bloquant | `A_failing_item_is_isolated_and_retried_without_marking_the_day` |
| M17 pas de rattrapage au démarrage | `A_missed_run_is_caught_up_at_startup` |
| M18 pas de reprise | `A_failed_run_is_retried_by_the_host_which_keeps_running` |
| M19 deux mois de partitions | `Partitions_of_the_next_three_months_are_created` |
| M20 mois bloqué arrêtant les autres | `A_month_already_in_the_default_partition_is_reported_without_blocking_the_others` |

M18 avait d'abord survécu : le test réparait la ligne avant que l'échec ait eu lieu. Il attend désormais l'entrée d'audit `failed`.

Non vérifié : campagne d'intégration complète, CI, licences et vulnérabilités (aucun paquet ajouté), web, lint du contrat, images Docker, charge et plusieurs instances réelles.

### Effets sur les autres tâches

- Task 12 : nouveaux émis `access.role-revoked.v1` (`reason = expired`), `access.affiliation-expiring.v1`, `access.provider-account-expiring.v1` ; gabarits à brancher. Purge de l'historique d'envoi : voir « Brancher une tâche ».
- DAT §8.2 complété à la fusion : les deux colonnes d'`affiliation` et la table `account_expiry_mark`.
- Une affectation `national-admin` à date de fin, échue puis révoquée, ne compte plus dans `AnyNationalAdminAsync` : s'il n'en reste aucune, `--bootstrap-admin` redevient possible.
- Tests : `AccessApiFixture` n'est plus `sealed`.

### Groupe 4 — fusion (2026-12-28, orchestrateur)

Tâches réalisées en parallèle puis réunies (un seul conflit, `Pnmt.Workers/Program.cs`). Ajouts à la fusion : `NotificationHistoryPurgeJob` (purge quotidienne de l'historique d'envoi, DAT §7), migration `AddScheduledJob` du module Notification, test `Background_worker_purges_the_history_every_day`. Guide A11 corrigé pour SMTP ; DAT §8.2 complété.

Contrôles sur l'état fusionné : build Release 0 avertissement, format conforme, 604 tests hors intégration, contrat valide, licences NuGet conformes, aucun paquet vulnérable, gitleaks sans fuite. WSL, copie neuve, tests ciblés : 95/95 (`Notification`, `JobsTests`, `AffiliationTests`, `IdentitySyncRecovery`, `Audit`, `ExpiredProviderTests`, `HostTopologyTests`, `MigrationTests`, `Messaging`). Conteneur PostgreSQL des tests passé à `max_connections=300`, une campagne complète ayant échoué par manque de connexions. **La campagne `Integration` complète reste à passer en CI.**

Limite levée en revue 1 (REV-01-038) : voir « Groupe 4 — corrections de la revue 1 ».

### Groupe 5 (tâches 14 à 16) — préparation (2026-12-29, orchestrateur)

| Sujet | Décision |
|---|---|
| Auth.js (condition d'arrêt de la Task 16) | Non atteinte : `next-auth` 4.24.15, version stable, accepte Next.js 16 et React 19. La version 5 est en bêta, écartée |
| Jetons du portail | Dans le cookie de session chiffré (JWE, `HttpOnly`), illisible par le navigateur ; pas de magasin de sessions côté serveur. Limite : une session ne se révoque pas avant l'échec du rafraîchissement par Keycloak (jeton d'accès de 5 min) |
| Paquets | `oidc-client-ts` 3.5.0, `react-hook-form` 7.94.0, `zod` 4.6.7, `@hookform/resolvers` 7.0.40, `next-auth` 4.24.15, `axe-core` 4.14.1 (tests) ; licences conformes, aucune vulnérabilité connue |
| Textes | Fichiers `messages/fr.ts` conservés (itération 00), sans `i18next` ni `next-intl` |
| CI du groupe 4 | Verte sur `fe54530` (déclaré par l'utilisateur le 2026-12-29) : campagne `Integration` complète prouvée, avec `max_connections=300` |
| Déconnexion | Aucun jeton dans une URL (Guide B3) : l'`id_token` porte nom et courriel. Fermeture par le jeton de rafraîchissement, puis au besoin confirmation par Keycloak |
| Durée de session du portail (REV-01-058) | 8 h au plus, 30 min sans activité, comme le back-office. Décision de l'utilisateur (2026-12-29) : « rester connecté » 30 jours reporté ; rattaché à l'itération 04 (portail public) par l'orchestrateur |
| Messages de validation | Messages par défaut de FluentValidation forcés en français (`MessagingSetup`), sinon anglais dans un conteneur ; le back-office affiche les messages d'un 422, le portail un texte français par champ. Sans nom de propriété : traductions propres au projet des validateurs par défaut utilisés (REV-01-057). Tests `ValidationLanguageTests` |

## Avancement Task 16

Portail : session Keycloak et « Mon compte » (2026-12-29, sous-agent `implementeur`). Aucun paquet ajouté, `pnpm-lock.yaml`, `packages/**` et Dockerfile non modifiés.

### Livré (`realisation/src/web/apps/portal`)

- `auth.ts` (configuration, options `next-auth` 4, rafraîchissement, cookie), `proxy.ts` (rafraîchissement avant rendu), `app/api/auth/[...nextauth]/route.ts`.
- `app/connexion/` (page de connexion et d'erreur, à la place des pages anglaises de `next-auth`), `app/mon-compte/`, `features/{auth,account}/`, en-tête (`PortalShell`), textes (`messages/fr.ts`), `.env.example`.
- `next.config.ts` : `@pnmt/api-client` transpilé ; `logging.serverFunctions: false` (en développement, Next journalise les arguments des Server Actions, donc le numéro d'étudiant).

### Choix

| Sujet | Choix |
|---|---|
| Lecture de la session | `getToken` de `next-auth/jwt` côté serveur (pas `getServerSession`, qui n'expose les jetons que si le rappel `session` les recopie, ce qui les publierait dans `/api/auth/session`) |
| Rafraîchissement | Dans `proxy.ts`, limité à `/mon-compte`, 60 s avant expiration ; une seule demande en cours par jeton (mémoire du processus) |
| Échec du rafraîchissement | Refus de Keycloak (400, 401) : cookies effacés, page rendue déconnectée, sans redirection. Panne (réseau, 5xx) : session conservée, « service indisponible » une fois le jeton échu |
| Durée de session | 8 h (durée SSO maximale du realm) |
| En-tête des pages publiques | État lu par le navigateur (`/api/auth/session`, nom affiché seulement) : les pages publiques restent statiques |
| Déconnexion | Server Action (POST, origine contrôlée par Next) : cookies effacés dans tous les cas, puis fermeture de serveur à serveur (`POST <realm interne>/protocol/openid-connect/logout`, `client_id`, `client_secret`, `refresh_token`, 5 s) et chargement de `/`. 400 (session déjà close) vaut déconnexion. Autre échec : fin de session publique avec `client_id` et `post_logout_redirect_uri` seuls (Keycloak demande confirmation) |
| Inscription, double authentification | Paramètres `prompt=create` et `kc_action=CONFIGURE_TOTP` ajoutés à la demande d'autorisation (mêmes `state` et PKCE) |
| Préférences | Seul `notificationPreferences.email` est proposé (V1 : courriel) |

### Décision : déconnexion (2026-12-29, Guide B3 précisé)

La première version passait `id_token_hint` dans l'URL ; l'`id_token` porte le nom et le courriel. Il n'est plus utilisé : retiré du cookie, du type `JWT` et du rafraîchissement (le cookie raccourcit d'autant). Aucun jeton ne passe dans une URL ni dans une réponse. La Server Action renvoie l'adresse de destination et le navigateur la charge entièrement : l'en-tête relit la session et le cache du routeur (données de `/me`) est vidé. Un refus autre que 400 (401 : secret du client erroné) suit le même repli qu'une panne.

### Vérifications

- `vitest` : 69 tests verts ; `typecheck`, `build` (sans aucune variable), `eslint` et `prettier` sur `apps/portal` verts ; axe sans violation (contraste exclu, D11).
- Serveur construit (`standalone`) avec faux Keycloak et fausse API en Node : connexion PKCE et `state`, adresses publique et interne distinctes, cookie découpé, `/api/auth/session`, HTML, flux RSC et journaux sans jeton, rafraîchissement, panne puis refus sans boucle, déconnexion (fermeture réussie, 400, 503 ; aucun jeton dans une URL ; origine étrangère refusée), `callbackUrl` externe refusée.
- Mutations (annulées) : jetons recopiés dans la session, jeton passé en prop, `callbackUrl` non filtrée, cookie conservé après refus, jeton ajouté à l'URL de déconnexion, 400 non accepté, valeur « //[ » non gérée : tests en échec à chaque fois.

### Limites et manques

- Non vérifié : Keycloak et API réels (formulaire d'inscription, enrôlement TOTP et abandon, fin de session), rendu à 360, 768 et 1920 px, contrastes, parcours au clavier dans un navigateur.
- Le contrat ne dit pas si un second facteur est déjà enrôlé : le lien d'activation est toujours proposé.
- Une session ne se révoque qu'au rafraîchissement suivant (jeton d'accès de 5 min). Avec plusieurs instances, ou si la révocation des jetons de rafraîchissement est activée dans le realm (désactivée aujourd'hui), des requêtes simultanées peuvent déconnecter l'utilisateur.
- Les messages `errors` d'un 422 ne sont pas affichés tels quels (langue non garantie) : texte français par champ.

### À fournir en Task 17

Service `portal` : `NEXTAUTH_URL` (URL publique en HTTPS), `NEXTAUTH_SECRET`, `PNMT_KEYCLOAK_ISSUER`, `PNMT_KEYCLOAK_INTERNAL_URL` (si réseau interne), `PNMT_PORTAL_CLIENT_SECRET`, `PNMT_API_BASE_URL`. Dans le client `pnmt-portal` du realm de recette : redirection `<portail>/api/auth/callback/keycloak`, retour de déconnexion `<portail>/*` (repli avec confirmation), secret connu du déploiement. `PNMT_KEYCLOAK_INTERNAL_URL` suppose un Keycloak qui annonce son adresse publique comme émetteur. Le proxy inverse doit transmettre l'hôte d'origine (`X-Forwarded-Host`), sinon les Server Actions sont refusées. Autoriser des en-têtes de requête d'au moins 16 Ko (session en plusieurs cookies).

## Avancement Task 14

### Livré

- **Connexion** (`features/auth`) : `oidc-client-ts`, code + PKCE, renouvellement silencieux par jeton de rafraîchissement, retour à la page demandée (adresses externes refusées), élévation D1 avant tout écran, écran explicite « accès non autorisé » ou « connexion impossible ».
- **Déconnexion** (Guide B3) : fermeture par `POST` (`client_id`, `refresh_token`), jetons effacés même en échec, puis redirection avec `client_id` et `post_logout_redirect_uri` seulement. `oidc-client-ts` ajoute `id_token_hint` tant qu'un utilisateur est en mémoire : `removeUser()` précède donc `signoutRedirect()`.
- **Configuration** : `/config.json` lu sans cache et validé ; gabarit nginx (`PNMT_CSP_CONNECT_SRC`, seules les variables `PNMT_*` substituées), `Cache-Control: no-store` sur `config.json`, utilisateur 101 conservé.
- **Référentiel** : arbre chargé par niveau (`rootsOnly`, `parentId`), recherche, inactives, création, modification, déplacement, (dés)activation avec motif, historique, paramétrage, disciplines. `If-Match` envoyé ; 412 : rechargement proposé, saisie conservée tant qu'il n'est pas demandé.
- **CORS** : origine `http://localhost:5173` dans `appsettings.Development.json` de `Pnmt.Api` ; section back-office dans `local-onboarding.md`.

### Choix et hypothèses

- Jetons en mémoire ; état et vérificateur PKCE dans `sessionStorage` (ils doivent survivre à la redirection). Rechargement de page : retour par la session Keycloak.
- Pas de boucle : une élévation sans `acr=mfa`, un refus au retour ou un échec de `/me` s'arrêtent sur un écran d'erreur ; en cours de session, un 401 ou `auth.mfa-required` ne relance la connexion qu'une fois par minute (horodatage dans `sessionStorage`).
- **Accès au back-office** : les cinq rôles à second facteur. `library-manager`, `validator` et `digitization-provider` n'ont en itération 01 que la lecture du référentiel. Confirmé par l'utilisateur le 2026-12-29.
- Historique et paramétrage affichés seulement pour les unités de la portée ; un établissement n'est modifié que par un `national-admin` (POL-001).
- Listes de choix d'unités : un appel `listOrganizationUnits` sans filtre de niveau (contrat non paginé).
- Textes dans `messages/fr.ts`, sans `i18next` (décision de préparation du groupe 5).

### Écarts

- `packages/api-client` inchangé : l'`ETag` se lit sur la réponse d'`openapi-fetch` et `If-Match` est un paramètre typé.
- `packages/ui` (`AppShellLayout`) : plus de pied de page vide quand aucun `footer` n'est fourni (le portail en fournit un).
- `Providers` : texte secondaire et erreurs assombris pour atteindre 4,5:1 (constat d'axe en navigateur).

## Avancement Task 15

### Livré

- Liste filtrée et paginée (la recherche reste en mémoire, jamais dans l'adresse du navigateur), détail, création (champs prestataire conditionnels), attribution limitée à la portée, révocation, suspension et désactivation confirmées, confirmation d'affectations par sélection (écran de détail), affiliations (modification, révocation motivée), demandes d'affiliation sur `/demandes-affiliation`.
- Aucune action sur son propre compte ni sa propre demande ; actions réservées au `national-admin` non proposées ; `accountEndDate` n'est envoyé que s'il change (`null` pour le retrait) ; 403 d'un report expliqué.

### Hypothèses et limites

- `User` n'indique pas la qualité de prestataire : déduite du rôle en cours, ou de l'entreprise avec une date de fin.
- `User` n'indique pas le plafond de date national : le report n'est refusé qu'à l'enregistrement.
- Les rôles d'un compte hors de la portée ne sont pas visibles : un refus 403 reste possible sur une action proposée (H2).
- Les messages 422 de l'API sont affichés tels quels : ils sont en français et sans nom de propriété (REV-01-057).

### Preuves (Tasks 14 et 15, 2026-12-29)

- `eslint --max-warnings 0` et `prettier --check` (back-office, `ui`, `api-client`) sans remarque ; `typecheck` et `build` verts ; tests : back-office 56, `ui` 2, `api-client` 2 ; `dotnet build` Release de `Pnmt.Api` : 0 avertissement.
- Mutations (annulées) : élévation supprimée, boucle d'élévation, `If-Match` faux, 412 sans rechargement, 422 non placé, `accountEndDate` envoyé à tort, action réservée proposée, `removeUser` retiré, unité d'un niveau affichée avant sa liste : chaque fois au moins un test échoue.
- Essai dans Edge sans interface, avec la CSP du gabarit nginx et des API et Keycloak **simulés** : connexion, élévation, rechargement, déconnexion ; à 360, 768 et 1920 px, aucun défilement horizontal de page et axe sans violation (contrastes compris) sur les écrans et les dialogues attribution, désactivation et suspension ; focus après navigation, erreur de formulaire, piège et retour de focus des dialogues.
- **Non vérifié** : Keycloak et API réels, image Docker et rendu du gabarit nginx par son point d'entrée, lecteur d'écran, autres navigateurs. À 360 px, les tableaux de rôles et d'affiliations défilent dans leur cadre.
- Tests utiles à la recette : `auth.test.tsx`, `logout.test.ts`, `organizations.test.tsx`, `users.test.tsx`, `revue.test.tsx`, `authService.test.ts` (CT-01-010, 017, 018, 031, 043, 057, 071 restent manuels).

### Groupe 5 — corrections de la revue 1 (portail)

Revue `realisation/docs/revues/iteration-01-g5-revue-1.md`, points du portail (2026-12-29, sous-agent `implementeur`). Aucun paquet ajouté.

| Point | Correction |
|---|---|
| REV-01-051 | Résolveur de couleurs déplacé dans `packages/ui` (`cssVariables.ts`), utilisé par le back-office (`Providers.tsx`) et le portail (`app/PortalProvider.tsx`, composant client). Lien du message d'expiration en couleur du texte, souligné (4,43:1 en vert sur l'alerte rouge) |
| REV-01-054 | `proxy.ts` laisse passer un envoi (`Next-Action`) après un refus, sans toucher aux cookies : la page n'est pas re-rendue et la déconnexion les efface toujours. L'action retente le rafraîchissement d'un jeton échu : refus → `auth.required`, panne → `identity.unavailable`. Message « Votre session a expiré » et lien « Se reconnecter (nouvel onglet) » : la saisie reste en mémoire de la page, sans URL ni stockage ; les cookies sont effacés au prochain affichage |

Preuves : `ui` 9 tests, portail 73 ; `typecheck`, `eslint`, `prettier`, `build` verts. Serveur construit dans Edge sans interface (faux Keycloak, fausse API) : 38 contrôles sur 38, dont axe avec contrastes à 360, 768 et 1920 px sans violation ni débordement, saisie conservée après refus puis envoyée après reconnexion, premier affichage déconnecté, en-tête à jour après déconnexion. Scénario HTTP précédent rejoué sans échec. Mutations annulées (gris par défaut, garde du proxy retirée) : tests en échec.

Limites : survol et focus non mesurés par axe ; contrastes du back-office non rejoués dans un navigateur ; Keycloak réel non essayé. La reconnexion demande à l'utilisateur de revenir sur le premier onglet.

### Groupe 5 — corrections de la revue 1 (back-office)

Revue `realisation/docs/revues/iteration-01-g5-revue-1.md`, points du back-office et REV-01-057 (2026-12-29, sous-agent `implementeur`). Aucun paquet ajouté, contrat inchangé.

| Point | Correction |
|---|---|
| REV-01-048 | Règle commune `Loaded` (`shared/Feedback.tsx`) : une erreur ne remplace l'écran qu'en l'absence de données, sinon avertissement non bloquant. Un rechargement en échec garde la saisie et le dit (arbre, unité, paramétrage, historique, disciplines, comptes, demandes) |
| REV-01-049 | L'entreprise est saisissable sur tout autre compte par un `national-admin` (`UpdateUserHandler` l'accepte déjà). Le dialogue d'attribution dit ce qui manque (entreprise, date de fin) et ouvre le dialogue du compte, sans enchaîner deux écritures |
| REV-01-050 | Page devenue vide : retour à la dernière page existante ; état vide réservé à `totalItems = 0` |
| REV-01-052 | `authService.test.ts` et `revue.test.tsx` ; le test au nom trompeur est renommé `sends the access token to the API` |
| REV-01-053 | Parents proposés limités à la portée de l'acteur ; l'exclusion redondante de l'unité et de ses descendants est retirée, le filtre de types (RG-002) la garantit |
| REV-01-055 | `URL.canParse` avant `new URL` ; toute exception du démarrage mène à un écran d'erreur |
| REV-01-056 | Fermeture de session abandonnée après 5 s, jetons effacés et redirection |
| REV-01-057 | Traductions du projet pour les quatre validateurs par défaut utilisés (`MessagingSetup`) ; le test échoue si un validateur du projet cite un nom de propriété |

Mutations rejouées une à une (annulées) ; chacune fait échouer au moins un test :

| Mutation | Test |
|---|---|
| jetons écrits dans `localStorage` | `uses PKCE and keeps the tokens in memory, in neither web storage` (`authService.test.ts`, `UserManager` réel) |
| PKCE désactivé | même test |
| renouvellement d’un jeton expiré supprimé | `renews an expired token with the refresh token` |
| `auth.mfa-required` ignoré en cours de session | `elevates when the API asks for the second factor and the token has lost it` |
| actions sur un autre `institution-admin` | `offers nothing to an institution-admin on another one` |
| écrans d’administration ouverts par adresse directe | `closes %s to a role without administration, even by direct address` |
| cache des comptes non invalidé | `refreshes the account and the list after a change` |
| cache des unités non invalidé | `refreshes the unit, its history and the tree after a change` |
| page conservée au changement de filtre (comptes) | `does the same for accounts, and goes back to page 1 when filtering` |
| page conservée au changement de filtre (demandes) | `resets the page on filter, and comes back to the last page once its request is decided` |
| bouton « Suivant » inerte | les deux tests précédents |
| paramétrage non remplacé après rechargement | `replaces the settings form with the current values after a reload` |
| `organization.email-domain-taken` non placé | `puts a taken email domain on its field` |
| clés `roleAssignments[0].…` non converties | `places an indexed 422 key on its field` |
| limite de 5 ans portée à 50 (approbation, affiliation) | `refuses an affiliation end date beyond five years` |
| parents non filtrés par type (unité, descendants, RG-002) | `proposes as parents only the units of the scope` |
| parents non filtrés par portée (053) | même test |
| erreur de relecture remplaçant l’écran (048) | les cinq tests « relecture en échec : la saisie reste » |
| pas de retour à la dernière page (050) | les deux tests de pagination |
| entreprise saisissable sur les seuls prestataires (049) | `leads from an account without company to the assigned role` |
| `URL.canParse` retiré (055) | `refuses //[` |
| rattrapage du démarrage retiré (055) | `shows an error, not an endless loading, when the sign-in fails unexpectedly` |
| délai de fermeture retiré (056) | `gives up after 5 s when Keycloak never answers` |

Preuves : back-office 86 tests (trois passages), `eslint`, `prettier`, `typecheck`, `build` verts ; build Release 0 avertissement, `dotnet format --verify-no-changes` conforme, 620 tests hors intégration verts (5 + 55 + 235 + 220 + 70 + 35) ; une traduction retirée fait échouer `ValidationLanguageTests`.

Limites : tests dans jsdom avec API et Keycloak simulés, pas de nouvel essai en navigateur ; tests d'intégration non exécutés ici (aucun n'attend l'ancien texte, par recherche).

### Groupe 5 — corrections de la revue 2 (portail)

REV-01-062, partie portail (2026-12-29) : tests seulement, aucun code modifié. Sept mutations couvertes, chacune en échec puis annulée : envoi avec rafraîchissement réussi (`proxy.test.ts`) ; matcher du proxy, résolveur de couleurs retiré, durée de 30 jours, journal des Server Actions (`guards.test.tsx`) ; revalidation après envoi et délai des appels à l'API (`account-server.test.tsx`). Portail : 79 tests verts ; `typecheck`, `eslint`, `prettier`, `build` verts. Navigateur et scénario HTTP non rejoués (code inchangé).

### Groupe 5 — corrections de la revue 2 (back-office)

Revue `realisation/docs/revues/iteration-01-g5-revue-2.md` (2026-12-29, sous-agent `implementeur`). Contrat et code de l'API inchangés ; aucun paquet ajouté.

| Point | Correction |
|---|---|
| REV-01-059 | Un 403 ou un 404 à la relecture retire les données (`Loaded`, paramétrage compris) ; les pannes gardent l'écran. Après la révocation de la seule affiliation, message et retour à la liste |
| REV-01-060 | La réponse (données et `ETag`) est reprise après enregistrement : paramétrage, unité, compte. Les disciplines n'ont pas d'`ETag` |
| REV-01-061 | Entreprise effaçable (valeur vide, admise par le contrat et `UpdateUserHandler`) sauf rôle prestataire en cours |
| REV-01-062 | Test de l'application du résolveur de couleurs au back-office (part du portail traitée à part) |
| REV-01-063 | `ValidationLanguageTests` parcourt tous les assemblies `Pnmt.*`, comme les tests d'architecture |

Preuves : `features/revue2.test.tsx` (10 tests) ; neuf mutations annulées, toutes détectées ; validateur sans traduction ajouté au module `Catalog` puis retiré : test en échec. Back-office 96 tests, `api-client` 2, `eslint`, `prettier`, `typecheck`, `build` verts ; build Release 0 avertissement, format conforme, 620 tests hors intégration. Ni Docker ni WSL.

Limites : les écritures sur les rôles et les affiliations ne renvoient ni compte ni `ETag` ; si la relecture qui les suit échoue, la modification suivante peut recevoir un 412. L'écran tient toujours pour prestataire un compte qui a une entreprise et une date de fin, faute d'information dans `User`.

### Groupe 5 — clôture (revue 2, 2026-12-29, orchestrateur)

Verdict **Conforme** (`realisation/docs/revues/iteration-01-g5-revue-2.md`). Cinq points mineurs (REV-01-059 à 063) corrigés ensuite, sans troisième tour : ces dernières corrections n'ont pas été revues par le relecteur.

Contrôles sur l'état final (Windows, sans WSL ni Docker à la demande de l'utilisateur) : web 186 tests (back-office 96, portail 79, `ui` 9, `api-client` 2), `lint`, `format:check`, `typecheck`, `build`, licences et audit conformes, `schema.d.ts` sans écart ; backend 0 avertissement, format conforme, 620 tests hors intégration ; contrat valide.

À prouver en CI : campagne `Integration`, gitleaks. À prouver en Task 17 : images Docker (construites par `images.yml`, hors `ci.yml`), Keycloak et API réels (inscription, TOTP, déconnexion), rendu du gabarit nginx, lecteur d'écran.

Informations absentes du contrat, sans blocage : compte prestataire et plafond de date dans `User` ; second facteur déjà enrôlé dans `/me` ; `ETag` après une écriture sur un rôle ou une affiliation.

Clôture validée par l'utilisateur le 2026-12-29, y compris l'accès des cinq rôles à second facteur au back-office.

## Cadrage Task 17 (2026-12-30)

### Compatibilité de `keycloak-config-cli` (condition d'arrêt du plan) : levée

Essai avant tout code, dans WSL : Keycloak 26.8.4 en mode production, PostgreSQL 17.12, `adorsys/keycloak-config-cli:6.6.0-26.8.1` (version stable, même version mineure ; il n'existe pas de variante 26.8.4), realm du dépôt. Deux passages, code de sortie 0. Vérifié : flux `browser-pnmt` et `reset-credentials-pnmt`, politique de mot de passe, actions requises (webauthn et codes de secours désactivés, `UPDATE_PASSWORD` 52 avant `CONFIGURE_TOTP` 54), rôles par défaut, identifiant fixe de `pnmt-api`, portées par défaut. Compte de service `pnmt-api-admin` : `users` 200, `clients` et `roles` 403. Keycloak occupe environ 800 Mo.

### Choix

| # | Sujet | Choix | Motif |
|---|---|---|---|
| R1 | Realm de recette | Le realm du dépôt reste la seule source ; un fichier de surcharges (URL des clients, SMTP, client partenaire désactivé) est fusionné avant l'appel à `keycloak-config-cli` | Pas de second realm à tenir à jour ; un import partiel séparé risquerait de supprimer les clients absents |
| R2 | Messagerie d'essai | **Écart au plan, étendu par l'utilisateur (2026-12-30)** : Mailpit v1.35.1 (MIT) remplace MailHog partout (local, tests, recette) ; STARTTLS en recette | Hors Development et Test, l'application exige un SMTP chiffré, que MailHog ne propose pas. L'exigence n'est pas affaiblie. Plan et note de l'itération 00 et revues passées : inchangés (historique) |
| R3 | Certificats | Autorité privée propre à la recette, créée à l'installation, qui signe les certificats de Caddy et de Mailpit ; sa clé reste hors du dépôt. **Écart à Q2, validé par l'utilisateur (2026-12-30)**, qui prévoyait l'autorité interne de Caddy | Une seule autorité à faire accepter par l'API, le portail, Keycloak et les navigateurs |
| R4 | Adresses | Domaine réglable, `pnmt.test` par défaut (`.test` est réservé aux essais) : portail à la racine, `gestion.`, `api.`, `auth.`, `mail.` ; à déclarer dans le fichier `hosts` | `*.localhost` désigne le conteneur lui-même dans les appels de serveur à serveur |
| R5 | Images | Étiquette réglable ; `images.yml` publie `v0.1.0-rc.1` sous l'étiquette `0.1.0-rc.1`, sans `v` | Aucun tag n'existe encore : l'essai se fait avec des images construites localement |
| R6 | Jeu de démonstration | Service du profil Compose `seed`, seul à recevoir `Pnmt__Seed__Enabled=true` | L'API en service ne peut pas semer |

## Avancement Task 17 — jeu de démonstration

Step 1 livré (2026-12-30) : `Pnmt.Api --seed-demo`. Produit avec l'aide de l'IA.

**Configuration** : `Pnmt__Seed__Enabled=true`, `PNMT_SEED_NATIONAL_ADMIN_PASSWORD` (les deux `national-admin`), `PNMT_SEED_ACCOUNT_PASSWORD` (tous les autres comptes), 12 caractères au moins. S'ajoutent les réglages de `--bootstrap-admin` (base, RabbitMQ, `Pnmt:Identity`) ; la clé des numéros d'étudiant n'est pas exigée. Base migrée et Keycloak démarré avant l'appel.

**Codes de sortie** : 0, jeu en place (semé, repris ou déjà complet) ; 1, refus sans écriture (semis non activé, mot de passe absent ou trop court) ou échec en cours de route, relançable ; 2, compte non recopié chez Keycloak après 60 s, à relancer.

**Contenu** : « Université fictive des Lagunes » (`UFL-DEMO`, domaine `etu.ufl.example`, UFR Sciences avec un département, UFR Lettres) ; « Institut fictif de la Savane » (`IFS-DEMO`, UFR Gestion avec un département) ; disciplines `DEMO-SCI`, `DEMO-INF`, `DEMO-LET`, `DEMO-GES`. Seize comptes :

| Courriel | Rôle (et `reader`) | Portée |
|---|---|---|
| `admin.national1@pnmt.example`, `admin.national2@pnmt.example` | `national-admin` | nationale |
| `admin.a@`, `admin.b@pnmt.example` | `institution-admin` | établissement |
| `bibliotheque.a@`, `bibliotheque.b@pnmt.example` | `library-manager` | établissement |
| `validateur.a@`, `validateur.b@pnmt.example` | `validator` | UFR Sciences, UFR Gestion |
| `numerisation.a@`, `numerisation.b@pnmt.example` | `digitization-provider` (fin de compte à un an) | établissement |
| `encadrant.a@`, `encadrant.b@pnmt.example` | `supervisor` | établissement |
| `deposant.a@`, `deposant.b@pnmt.example` | `depositor` | établissement |
| `etudiant@etu.ufl.example` (P-ETU), `chercheur@chercheurs.example` (P-CHE) | `depositor` | — |

**Choix**

- Commandes applicatives existantes (`createInstitution`, `createOrganizationUnit`, `createDiscipline`, `createUser`) : validation, audit, événements et recopie Keycloak inchangés. Dans ce seul processus, `ICurrentUser` et `IScopeGuard` sont ceux de l'opérateur d'installation (`SeedActor` : droits `national-admin`, sans profil ; l'audit n'a donc pas d'acteur).
- Aucun courriel d'activation : `CreateUserCommand.SendActivation` (vrai par défaut, non exposé par l'API). Les courriels de rôle attribué restent envoyés par le worker.
- Mot de passe et courriel vérifié posés par `ISeedCredentials` (Access), avec le seul droit `manage-users` existant ; la politique du realm s'applique. Le second facteur n'est pas semé.
- Rejeu : un mot de passe existant n'est jamais remplacé ; quand les seize comptes ont le leur, rien n'est modifié. En reprise, établissements et unités sont reconnus par leur nom ou leur sigle, disciplines par leur code, comptes par leur courriel.
- P-LIB-A reste à créer pendant la campagne, avec une autre adresse que `bibliotheque.a@`.
- Lancer `--bootstrap-admin` avant le semis s'il faut un administrateur réel : après le semis, il est refusé (`user.role-already-assigned`).

**Mailpit (décision de l'utilisateur)** : remplace MailHog dans le realm (`smtpServer.host`) et les tests (`axllent/mailpit:v1.35.1`, API v1). La lecture côté test échoue si la page de résultats est tronquée.

**Limites**

- Un mot de passe de 12 caractères refusé par Keycloak (liste du realm) n'est détecté qu'à sa pose : sortie 1 après écritures ; relancer avec un autre reprend.
- Arrêt brutal entre la création chez Keycloak et la validation en base : le compte orphelin provoque `user.duplicate-email` ; le supprimer dans la console puis relancer.
- Jeu incomplet dont un établissement ou une unité a changé à la fois de nom et de sigle : il serait recréé.

**Vérifications** : build Release sans avertissement, `dotnet format` propre, tests hors intégration verts. Sous WSL, classes `Identity` et `Notification` : 87 tests sur 87. Semis sur la recette : prouvé dans la section suivante. Non vérifié : campagne d'intégration complète (CI).

## Avancement Task 17 — environnement de recette

Steps 2 et 3 livrés (2026-12-30, sous-agent `implementeur`). Produit avec l'aide de l'IA.

**Livré** : `realisation/deploy/recette/` (`docker-compose.yml`, projet `pnmt-recette`, `.env.example`, `Caddyfile`, `prepare.sh`, `postgres/init.sql`, `realm/{overrides.json,merge.jq}`), `realisation/deploy/scripts/smoke-recette.sh`, `realisation/docs/deployment/recette.md`, `develop` ajoutée à `ci.yml` (Q1), poste local passé à Mailpit (décision de l'utilisateur). `generated/` ignoré par Git. Aucun code applicatif modifié.

### Choix

| Sujet | Choix | Motif |
|---|---|---|
| Versions (dernières stables) | Caddy 2.11.9, Mailpit v1.35.1 ; `aws-cli` 2.44.8 conservé ; images tierces épinglées par digest | |
| Console Keycloak (RG-021) | `/admin` et `/realms/master` refusés (403) sur `auth.` ; port 8443 lié à `127.0.0.1`, `KC_HOSTNAME_ADMIN` et `frontendUrl` du realm `master` | Sans `frontendUrl`, la console se connectait par l'adresse publique, fermée (constaté) |
| `keycloak-console` | Tâche `kcadm` avant `keycloak-config` | `keycloak-config-cli` répondait 401 au premier changement de l'adresse de son propre realm (constaté) |
| Liste de révocation | `prepare.sh` publie une liste vide, servie par Caddy (`http://crl.<domaine>/ca.crl`, réseau interne) | MailKit vérifie la révocation : sans liste, tous les courriels de l'application échouaient (`SslHandshakeException`, constaté) |
| Autorité | `~/.pnmt-recette/ca` (`PNMT_CA_DIR`), hors du dépôt | R3 |
| Confiance | `SSL_CERT_DIR` (API, workers), `KC_TRUSTSTORE_PATHS` ; le portail appelle Keycloak et l'API par le réseau interne | |
| Adresse du client | `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, `KC_PROXY_HEADERS=xforwarded` | Sans code applicatif |
| PostgreSQL | Rôle `pnmt`, propriétaire de la base, sans droit de superutilisateur | Droits DDL sur le schéma `wolverine` |
| HSTS | Aucun ; l'en-tête de Keycloak est retiré par Caddy | Domaine d'essai, autorité privée |
| Semis | Mots de passe générés par `prepare.sh`, passés en `${VAR:-}` | `${VAR:?}` les aurait exigés pour toute commande Compose ; le semis refuse lui-même leur absence |

### Preuves (WSL, Docker 28.5.2, images construites localement, secrets jetables)

| Preuve | Résultat |
|---|---|
| Installation depuis zéro (`prepare.sh`, `up -d --wait`) | Code 0, 58 s à 59 s images présentes ; tâches ponctuelles en code 0, services « healthy » |
| `--bootstrap-admin` | Code 0 ; seconde fois : code 1 (`user.role-already-assigned`) |
| Semis | Sans mot de passe : code 1, rien d'écrit ; premier : 16 comptes, code 0 ; second : « already in place », code 0 |
| `smoke-recette.sh` | 8 contrôles OK ; API arrêtée ou nom inconnu : code 1 avec diagnostic |
| Idempotence | Second `up` : code 0 ; second `prepare.sh` : `.env`, autorité et certificats inchangés (empreintes) |
| Portail (HTTP) | Connexion d'un compte semé (PKCE), cookie `Secure`, profil lu dans l'API, `/api/auth/session` sans jeton, Server Action de déconnexion admise derrière Caddy et refusée d'une origine étrangère, session Keycloak fermée |
| Back-office (protocole OIDC rejoué en HTTP) | Code + PKCE, CORS de Keycloak et de l'API, 403 `auth.mfa-required` sans second facteur, enrôlement TOTP puis `acr=mfa`, code TOTP redemandé ensuite, déconnexion par POST, jeton de rafraîchissement refusé après |
| Courriels | Worker et Keycloak vers Mailpit en STARTTLS (exigé par le serveur) : 17 attributions de rôle et 1 activation, aucune erreur SMTP ; interface 401 sans mot de passe |
| Administration | Chemins refusés sur l'adresse publique, variantes encodées comprises ; connexion à la console par le port 8443 |
| Adresses | Journal d'audit et événements de connexion : adresse vue par Caddy (passerelle Docker) ; le défaut constaté pour les actions du portail est corrigé (« Constats traités ») ; en-tête de 17 Ko accepté par le portail |
| Sauvegarde et restauration (§10) | `pg_dump`, archive S3, `pg_restore` : une table créée après la sauvegarde a disparu, connexion et contrôles OK |
| Mémoire après les parcours | Total 1 557 Mio : Keycloak 605, API 294, worker 265, RabbitMQ 128, PostgreSQL 108, portail 64, RustFS 51, Caddy 15, Mailpit 13, back-office 10, Valkey 4 |

### Constats traités

2026-12-30, sous-agent `implementeur`. Produit avec l'aide de l'IA. Preuves sur une recette réinstallée à neuf dans WSL (images reconstruites, `smoke-recette.sh` : 8 contrôles OK), puis supprimée.

| Constat | Correction | Preuve |
|---|---|---|
| Actions par le portail auditées avec l'adresse de son conteneur | Le portail relaie en `X-Forwarded-For` la seule dernière valeur reçue, si c'est une adresse IP (`features/account/api.ts`, tous les appels à l'API) ; rien d'autre | Server Action `updateProfile` à travers Caddy, sans en-tête puis forgé (une et deux valeurs) : audit `172.21.0.1` (client) et non `172.21.0.12` (portail). Depuis un conteneur `172.21.0.13` avec `198.51.100.66` forgé : audit `172.21.0.13`. Tests `account-server.test.tsx` |
| Files quorum sans `x-delivery-limit` | Limite 20 explicite sur les files de consommation et sur les files `.dlq` (catalogue §2) | Courtier réel : argument posé sur les 12 files. `x-dead-letter-exchange` = `<file>.dlq` (fanout, lié à la file `.dlq`) ; sur les `.dlq`, `wolverine-dead-letter-queue` (fanout, file classic durable). Sans `x-dead-letter-routing-key`, inutile en fanout. Worker arrêté, un message remis 21 fois : passé de `role-changed` à sa `.dlq`, et de `send.dlq` à `wolverine-dead-letter-queue`. `NotificationTopologyTests`, `HostTopologyTests`, `NotificationFailureTests` : 8 sur 8 |
| `libgssapi_krb5.so.2` hors format JSON | Cause confirmée : tentative de chiffrement GSS d'Npgsql. `GSS Encryption Mode=Disable` dans la chaîne de connexion de la recette ; aucune bibliothèque ajoutée | `migrate` sans le mot-clé : erreur ; avec : aucune. API, worker, migration : 0 occurrence, 0 ligne non JSON |
| Aucun bandeau « données fictives » | Composant `EnvironmentBanner` (`packages/ui`), absent par défaut : `PNMT_ENVIRONMENT_BANNER` (portail, lu à la requête), `environmentBanner` de `config.json` (back-office), `displayNameHtml` du realm (`overrides.json`, `merge.jq`) | Servi sur les pages du portail (dont connexion et 404), la connexion et l'inscription Keycloak, et dans `config.json`. Rendu à 360 px vérifié sur l'accueil et la connexion du portail. Tests portail, back-office (axe) et contraste |

**Effets et limites**

- Portail : toutes les pages sont désormais rendues à la demande (`connection()` dans la mise en page racine).
- La valeur relayée n'est fiable que derrière un proxy qui écrit `X-Forwarded-For` (Caddy en recette) : un portail exposé directement relaierait une valeur choisie par le client.
- Files existantes : les arguments changent, RabbitMQ refuse la redéclaration (`PRECONDITION_FAILED`). Aucun environnement installé à préserver ; sur un poste local dont le volume RabbitMQ porte déjà les files `pnmt.notification.*`, les supprimer avant de relancer (non essayé).
- Le rejet des files quorum reste « at-most-once » (défaut de RabbitMQ).
- `wolverine-dead-letter-queue` est classic et n'est pas surveillée.
- Texte du bandeau d'abord posé dans `displayName`, puis déplacé dans `displayNameHtml` (pages de connexion seulement) : `displayName` sert aussi d'émetteur TOTP, où le deux-points est interdit, et figure dans les courriels ; il vaut « PNMT-CI (recette) ».
- L'échange `pnmt.commands` était de type `topic` sur le courtier (Wolverine écrasait le type déclaré), le catalogue §2 dit `direct` : corrigé dans `MessagingSetup`, vérifié par `NotificationTopologyTests`.
- Non vérifié : navigateur interactif (lecteur d'écran, focus), bandeau du back-office à l'écran et à 360 px, Keycloak à 360 px exactement.

### Non prouvé

- Images de `ghcr.io` (aucun tag publié) ; installation suivie sur une machine neuve par une autre personne ; CI après l'ajout de `develop`.
- Navigateur réel : import de l'autorité sous Windows, fichier `hosts`, exécution du JavaScript des deux interfaces, inscription, réinitialisation du mot de passe.
- Accès depuis un autre poste (`PNMT_BIND_ADDRESS=0.0.0.0`) et adresse du client dans ce cas ; renouvellement du certificat ; mise à jour et retour arrière entre deux versions.

### Écarts et limites

- Mailpit au lieu de MailHog (R2), autorité propre au lieu de celle de Caddy (R3).
- Rôle PostgreSQL à `INSERT` seul pour l'audit non créé : aucun modèle de droits n'est défini ; reste en limite.
- Tous les workers reçoivent le secret d'administration Keycloak (inchangé, à arbitrer).

## Avancement Task 17 — réserves de l'itération 00 (Step 4)

2026-12-30, Docker dans WSL2.

| Réserve | Résultat |
|---|---|
| Construction des 4 images | `api`, `workers`, `portal`, `backoffice` construites (233, 301, 247, 61 Mo) |
| Démarrage des 4 images | « healthy » dans la recette ; gabarit nginx rendu au démarrage (`connect-src` avec les adresses de l'API et de Keycloak), `config.json` monté |
| `actionlint` 1.7.7 | Code 0 ; `shellcheck` 0.10.0 sur les scripts : code 0 |
| Compose local | Projet d'essai à volumes neufs : tous les services « healthy », `s3-init` en code 0 (buckets), extensions `pg_trgm`, `citext`, `pgcrypto`, vhost `pnmt`, SFTP connecté |
| Import du realm | `start-dev --import-realm` : flux `browser-pnmt` et `reset-credentials-pnmt`, SMTP `mailpit:1025`, issuer `http://localhost:8081/realms/pnmt` ; courriel demandé à Keycloak reçu dans Mailpit |
| Digests | `atmoz/sftp:alpine` et `amazon/aws-cli:2.44.8` épinglés |

Non levé ici : API et workers lancés par `dotnet run` contre le Compose local ; les conteneurs `pnmt` existants du poste (anciens volumes) n'ont pas été touchés.

## Avancement Task 18

Documents mis à jour le 2026-12-30 : `CLAUDE.md` (commandes), `realisation/README.md`, `planning/README.md`, `conception-technique-solution.md` (réécrit, v0.2), `local-onboarding.md`, Guide B3 et catalogue §2 (règles issues des constats de la Task 17).

**Validation (2026-12-30, Windows et WSL)** : contrat valide ; `schema.d.ts` sans écart ; backend 0 avertissement, format conforme, 629 tests hors intégration sur 629 ; web lint, format, types et build conformes, 209 tests sur 209 ; topologie et courriels en intégration ciblée, 14 sur 14 ; licences conformes ; aucun `.env` suivi. Campagne d'intégration complète : verte sur la CI du commit `d5f9aaf`.

**Revue du groupe 6** : `iteration-01-g6-revue-1.md`, REV-01-064 à 070 (0 bloquant, 2 majeurs, 5 mineurs), tous corrigés par l'orchestrateur le 2026-12-30. Pas de second tour : corrections limitées à deux scripts et à la documentation, prouvées par l'essai ci-dessous.

| Essai après corrections (WSL, images reconstruites, volumes neufs, tout supprimé ensuite) | Résultat |
|---|---|
| `prepare.sh` sous `/mnt/c` ; autorité incomplète | Code 1 avec la cause ; aucun secret généré sous `/mnt/c` |
| `prepare.sh`, puis rejeu | Codes 0 ; `.env` et clé du serveur en `600` ; `nameConstraints` critique (`pnmt.test`, `mailpit`) |
| Installation, semis | Codes 0 ; 16 comptes ; 16 courriels reçus en STARTTLS, aucune erreur TLS |
| `smoke-recette.sh` | 9 contrôles OK ; code 1 si Mailpit est arrêté |
| Restauration après arrêt complet, puis sur installation neuve | Codes 0 ; 16 comptes retrouvés ; contrôles OK |

**Audit npm** : une vulnérabilité modérée, `minimatch` 11 (GHSA-p9q2-3w37-w9wr), par `typescript-eslint` (outil de lint, absent des applications livrées). Sous le seuil bloquant de la CI (`high`) ; correction en 11.0.25, à prendre avec la mise à jour des dépendances.

**Clôture des tâches 17 et 18** : validée par l'utilisateur le 2026-12-30. CI du commit `d5f9aaf` verte (déclarée par l'utilisateur, 2026-12-30), campagne d'intégration comprise. L'installation sur la machine de recette (Task 17, Step 5) et la campagne manuelle (Task 19) sont reportées, voir « Decision de sortie ».

## Etat constate

- 25 opérations du contrat sur 25 dues implémentées ; 9 politiques définies ; quatre modules réalisés (Organization, Access, Audit, Notification) ; 10 migrations.
- Écrans : portail (connexion, « Mon compte »), back-office (référentiel, disciplines, utilisateurs, demandes d'affiliation).
- Environnement de recette installé depuis zéro à l'essai, jeu de démonstration semé, contrôles de fumée réussis (Task 17).
- **Taille constatée** avant le groupe 6 : 661 fichiers et environ 37 500 lignes ajoutées sous `realisation/src` (hors verrou pnpm et code généré par EF), du 2026-12-25 au 2026-12-30, par une personne avec des agents IA. L'estimation « L ≈ 4 semaines pour 3 à 4 développeurs » ne se compare pas directement : le recalage du planning reste une décision de l'utilisateur, après la campagne de recette.

## Limites restantes

- Recette non jouée : machine à désigner (décision du 2026-12-30, qui remplace Q2). L'environnement n'a été éprouvé que par des essais dans WSL.
- Appel externe (Keycloak, S3) non annulé avec la transaction : la création de compte est compensée (Task 10) ; un compte orphelin reste possible si la compensation échoue (procédure en Task 10).
- Tous les profils de worker reçoivent le secret d'administration Keycloak, car tout hôte peut reprendre une recopie laissée par un autre (fourni par la composition de recette).
- Schéma `wolverine` créé au démarrage des hôtes et non par `--migrate` ; rôle PostgreSQL à `INSERT` seul pour l'audit non créé : aucun modèle de droits n'est défini, à trancher avant la production.
- Essais faits avec l'autorité privée et le domaine d'essai ; images GHCR non encore publiées (aucun tag).

## Decision de sortie

**Décision de l'utilisateur (2026-12-30)** : itération 01 **close avec réserves**. La recette ne se fera pas sur le poste actuel (Q2 révisé). Les retours de recette seront traités dans une branche spécifique, distincte de l'itération 02, qui peut démarrer.

| # | Réserve | À lever |
|---|---|---|
| RES-01-1 | **14 cas manuels non joués**, dont CT-01-001 (REC-001, critère 1 du plan) ; 25 critères de la matrice restent « À jouer » | Campagne sur la machine de recette, par l'utilisateur ou la MOA |
| RES-01-2 | **Machine de recette (D-1)** non désignée ; installation en suivant `recette.md` non faite sur la cible (critère 11, Task 17 Step 5) | Désignation de la machine, puis installation et `smoke-recette.sh` |
| RES-01-3 | Interfaces non vérifiées dans un navigateur réel : import de l'autorité, enrôlement TOTP sur téléphone, lecteur d'écran, trois tailles d'écran (critère 10 prouvé par tests automatiques seulement) | Même campagne |
| RES-01-4 | Images non publiées sur GHCR ; mise à jour et retour arrière entre deux versions non essayés | Premier tag `v0.1.0-rc.N` |
| RES-01-5 | API et workers par `dotnet run` contre le Compose local non essayés (reliquat D8) | Démarrage d'un poste de développement |

**Acquis** : 64 cas automatiques sur 64 et campagne d'intégration complète verts en CI (commit `d5f9aaf`, déclaré par l'utilisateur) ; environnement de recette installé, semé, sauvegardé et restauré à l'essai dans WSL.

**Risque accepté** : l'itération 02 s'appuie sur des écrans et des parcours de compte qu'aucune personne n'a encore éprouvés ; un défaut trouvé tard peut demander de reprendre du code déjà étendu. Jouer au moins CT-01-001, 023, 041 et 043 dès qu'une machine est disponible.

**Conditions de démarrage de l'itération 02** (plan) : garde de portée et affiliations utilisables, rempli ; plan de l'itération 02, à rédiger ; atelier MOA D-4 (champs par type, affiliation, H1), à tenir ou à reporter explicitement ; nomenclature des disciplines (RG-009), à recevoir ou report à accepter.
