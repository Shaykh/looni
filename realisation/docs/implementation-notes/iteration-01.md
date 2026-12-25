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

- Les refus 401/403 de la politique d'endpoint n'atteignent pas le bus : non tracés. À arbitrer au point d'arrêt (critère d'acceptation 6).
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

**Points à arbitrer**

- POL-003 (back-office) : un compte suspendu dont le jeton vit encore lit le référentiel, le plan admettant « tout utilisateur authentifié ».
- Les rôles donnés à la première connexion ne produisent ni entrée d'audit ni `access.role-assigned.v1` (critère d'acceptation 6).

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
| REV-01-020 | Guide A1 : `AddModuleDbContext`. A2 : libellé français par défaut admis dans les erreurs du domaine, le front affichant d'après le code (choix de l'orchestrateur, à valider). A6 : `ProducesValidationProblem(422)` |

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

**À arbitrer par l'utilisateur au point d'arrêt du groupe 2**

| Sujet | Recommandation |
|---|---|
| Refus 403 des politiques d'endpoint absents du journal d'audit | Tracer ceux des opérations d'écriture, avant ou pendant la Task 9 (critère d'acceptation 6) |
| Rôles de la première connexion sans entrée d'audit | Ajouter l'entrée d'audit en Task 10, sans événement |
| Compte suspendu lisant le référentiel (POL-003) jusqu'à l'expiration du jeton | Conserver : lecture seule, conforme au plan |
| Guide A2 : libellé français par défaut admis dans les erreurs du domaine | Valider |

## Etat constate

## Limites restantes

- Actions Keycloak `webauthn-register` et `CONFIGURE_RECOVERY_AUTHN_CODES` encore actives (REV-01-008), à désactiver en Task 10.
- Recette sur le poste de développement (Q2) : pas de conditions réseau réelles.

- Appel externe (Keycloak, S3) non annulé avec la transaction : compensation à écrire en Task 10.
- `national-admin` ne peut pas porter de portée : contrôle à faire dans `assignRole` (Task 10), sinon la contrainte de base donnerait un `500`.
- Schéma `wolverine` créé au démarrage des hôtes et non par `--migrate` ; rôle PostgreSQL à `INSERT` seul pour l'audit non créé (Task 17).

## Decision de sortie
