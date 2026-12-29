# PNMT-CI — Sécurité, rôles et politiques d'accès

> Version 0.2 · 2026-12-25 · Statut : **à valider (Gate 2)**, corrigé en itération 01 (portée nulle, garde de portée, audit, perte du second facteur §11)
> Dépend de : `PNMT-CI-Architecture.md` §12-13. Référencé par : `docs/api-reference/openapi.yaml` (`x-policy`, `x-abac`), `PNMT-CI-Specifications-Fonctionnelles.md`.

## Table des matières

1. [Principes](#1-principes)
2. [Rôles et hiérarchie](#2-rôles-et-hiérarchie)
3. [Portée et affiliation](#3-portée-et-affiliation)
4. [Niveaux de diffusion (ABAC)](#4-niveaux-de-diffusion-abac)
5. [Matrice des droits](#5-matrice-des-droits)
6. [Catalogue des politiques POL-xxx](#6-catalogue-des-politiques-pol-xxx)
7. [Configuration par surface API](#7-configuration-par-surface-api)
8. [Jetons et claims](#8-jetons-et-claims)
9. [Implémentation](#9-implémentation)
10. [Audit](#10-audit)
11. [Cycle de vie des accès](#11-cycle-de-vie-des-accès)
12. [Protection des fichiers](#12-protection-des-fichiers)
13. [Tests de la couche d'autorisation](#13-tests-de-la-couche-dautorisation)
14. [Conformité](#14-conformité)

---

## 1. Principes

- **Moindre privilège** : un rôle n'accorde que ce que sa fonction exige ; toute affectation porte une portée.
- **Deux contrôles** : la politique d'endpoint vérifie **le rôle** (avant d'exécuter) ; le handler vérifie **la portée et les attributs de la ressource chargée** (après chargement). Un endpoint sans politique explicite est refusé (`FallbackPolicy = deny`).
- **Une seule décision d'accès aux contenus** : le service `AccessDecisionService` du module `Rights` est l'unique point qui décide de la consultation et du téléchargement ; recherche, visionneuse, téléchargement, API partenaires et OAI-PMH l'appellent tous.
- **Séparation des tâches** : un utilisateur ne valide jamais un document qu'il a lui-même déposé ou dont il est auteur.
- **Traçabilité** : toute action sensible est journalisée (§10).
- **Refus non divulgant** : un document non publié est renvoyé en `404` aux utilisateurs sans droit de gestion (on ne révèle pas son existence) ; un contenu publié mais non autorisé renvoie `403` avec un code stable.

## 2. Rôles et hiérarchie

Rôles applicatifs (noms techniques = rôles Keycloak *client* `pnmt-api`) :

| Rôle technique | Libellé | Portée | MFA |
|---|---|---|---|
| `national-admin` | Administrateur national | Nationale | Obligatoire |
| `institution-admin` | Administrateur d'établissement | Établissement | Obligatoire |
| `library-manager` | Responsable de bibliothèque | Établissement ou unité | Obligatoire |
| `validator` | Responsable de validation documentaire | Établissement ou unité | Obligatoire |
| `digitization-provider` | Prestataire de numérisation | Lots affectés | Obligatoire |
| `supervisor` | Directeur de mémoire / thèse | Documents qu'il encadre | Recommandée |
| `depositor` | Déposant (étudiant, enseignant-chercheur) | Ses dépôts | Non |
| `reader` | Utilisateur authentifié (attribué à tout compte) | — | Non |

Profils du cahier des besoins → rôles :

| Profil (cahier) | Rôles |
|---|---|
| Administrateur national | `national-admin` |
| Administrateur d'établissement | `institution-admin` |
| Responsable de bibliothèque universitaire | `library-manager` |
| Agent de numérisation | `digitization-provider` (prestataire externe, décision C3) ; un agent interne utilise `library-manager` |
| Responsable de validation documentaire | `validator` |
| Enseignant-chercheur | `reader` + `depositor` (+ `supervisor` si encadrant) |
| Directeur de mémoire ou de thèse | `supervisor` |
| Étudiant | `reader` + `depositor` |
| Chercheur | `reader` |
| Visiteur anonyme | aucun (non authentifié) |

**Hiérarchie** : pas d'héritage implicite entre rôles. `national-admin` dispose explicitement, par politique, des droits de gestion sur toutes les portées. Un `institution-admin` ne peut attribuer que les rôles `library-manager`, `validator`, `supervisor`, `depositor` dans sa portée ; seul `national-admin` attribue `institution-admin`, `national-admin` et `digitization-provider`.

## 3. Portée et affiliation

### 3.1 Portée d'une affectation

`role_assignment(user_id, role, scope_unit_id NULL)` :
- `scope_unit_id = NULL` uniquement pour `national-admin`, `reader`, et pour `depositor` et `supervisor` lorsqu'ils ne sont pas attribués par un `institution-admin` (ex. inscription) ;
- sinon la portée couvre l'unité et **tous ses descendants** (arbre `organization_unit`) ;
- `digitization-provider` : portée = établissement commanditaire, restreinte en plus aux lots affectés (`batch_assignment`) ;
- `supervisor` et `depositor` : portée **obligatoire** si l'affectation est faite par un `institution-admin`. Elle détermine qui peut voir et révoquer l'affectation ; elle ne restreint pas le droit lui-même, qui découle pour `supervisor` du lien `document_contributor(role = supervisor | co_supervisor)` avec son profil, et pour `depositor` de l'affiliation (POL-010).

### 3.2 Affiliation

L'accès « réservé à l'établissement » repose sur l'**affiliation** de l'utilisateur, distincte des rôles :

| Source d'affiliation | Statut |
|---|---|
| Rôle de gestion dans l'établissement | Implicite |
| Domaine de courriel institutionnel déclaré pour l'établissement par un `national-admin` (ex. `@univ-xxx.ci`) et vérifié | Automatique |
| Déclaration de l'utilisateur validée par un `institution-admin` | Manuelle |
| Fédération SSO avec l'établissement (USR-008, ultérieur) | Automatique |

Une affiliation a une date de fin (fin d'études, départ) ; échue, elle ne donne plus accès.

Règles détaillées : RG-035 à RG-039 (`PNMT-CI-Specifications-Fonctionnelles-Referentiel-Habilitations.md`) — hypothèse à valider par la MOA.

## 4. Niveaux de diffusion (ABAC)

Chaque document a une `access_policy` qui distingue trois droits (cahier §3.7) :

| Droit | Valeurs | Signification |
|---|---|---|
| **Conserver** | toujours vrai une fois validé | Le document est archivé, même s'il n'est pas diffusé |
| **Consulter** (`view_level`) | `public`, `authenticated`, `institution`, `guests`, `none` | Qui peut voir le contenu dans la visionneuse |
| **Télécharger** (`download_level`) | mêmes valeurs | Qui peut télécharger le fichier ; **toujours au moins aussi restrictif** que `view_level` |
| Fiche (`record_visibility`) | `public`, `hidden` | Visibilité des métadonnées (fiche) sur le portail |

Ordre de restriction : `public` < `authenticated` < `institution` < `guests` < `none`.
`guests` = uniquement les invités nommés (`guest_grant`) et les membres de l'établissement propriétaire.

**Attributs évalués**

| Catégorie | Attributs |
|---|---|
| Sujet | authentifié ?, rôles, portées, affiliations actives, invitations (`guest_grant` non expirés) |
| Ressource | état du document, `view_level`, `download_level`, `record_visibility`, embargo (`end_date`, `scope`), retrait, établissement propriétaire, contributeurs |
| Environnement | date courante (embargo, expiration d'invitation), surface API |

**Règle de décision du contenu** (`AccessDecisionService.Decide(subject, document, action)`) — évaluée dans l'ordre :

1. Le sujet a un **droit de gestion** sur le document (POL-012) → autorisé (contenu de gestion, y compris non publié).
2. Document non `published` → refusé (`404` si fiche non visible).
3. Document retiré → refusé (`410 document.withdrawn`).
4. Embargo actif sur le contenu → refusé (`403 document.embargoed`), fiche visible selon `record_visibility`.
5. Comparer le niveau requis (`view_level` ou `download_level`) au sujet :
   - `public` → autorisé ;
   - `authenticated` → sujet authentifié ;
   - `institution` → affiliation active ou rôle dans l'établissement propriétaire ;
   - `guests` → `institution` **ou** invitation active sur ce document ;
   - `none` → refusé.
6. Sinon → refusé (`403 access.denied`, ou `401` si non authentifié et un niveau authentifié suffirait).

**Indexation** : l'index de recherche stocke `view_level`, `record_visibility`, `owner_unit_id`, `embargo_end` ; la recherche plein texte dans le **contenu** n'est faite que sur les documents dont le sujet peut consulter le contenu (filtre construit à partir des mêmes règles), pour ne pas révéler par les extraits un texte non autorisé.

**Valeurs par défaut** (paramétrables par établissement) : nouveau dépôt `view = authenticated`, `download = authenticated` ; archives historiques sans autorisation d'auteur `view = institution`, `download = none`.

## 5. Matrice des droits

Légende : ✅ autorisé · 🏛 dans sa portée · 👤 sur ses propres objets · 📎 sur les documents qu'il encadre · 🔑 selon droits de diffusion (§4) · — refusé.

| Action | Anonyme | reader | depositor | supervisor | validator | library-manager | digitization-provider | institution-admin | national-admin |
|---|---|---|---|---|---|---|---|---|---|
| Rechercher, voir fiches publiées | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| Consulter / télécharger un contenu publié | 🔑 | 🔑 | 🔑 | 🔑 | 🔑 | 🔑 / 🏛 | 🔑 | 🔑 / 🏛 | ✅ |
| Créer un dépôt | — | — | ✅ | — | — | 🏛 | — | — | — |
| Modifier un document (Brouillon, En correction) | — | — | 👤 | — | — | 🏛 | — | — | — |
| Soumettre à validation | — | — | 👤 | — | — | 🏛 | — | — | — |
| Consulter un document non publié | — | — | 👤 | 📎 | 🏛 | 🏛 | — | 🏛 | ✅ |
| Émettre un avis d'encadrant | — | — | — | 📎 | — | — | — | — | — |
| Valider / rejeter / demander correction | — | — | — | — | 🏛 | — | — | — | — |
| Définir les droits de diffusion | — | — | 👤 (proposition) | — | — | 🏛 | — | — | ✅ |
| Gérer les invités | — | — | — | — | — | 🏛 | — | — | ✅ |
| Retirer / remettre en ligne | — | — | — | — | — | 🏛 | — | — | ✅ |
| Import en masse | — | — | — | — | — | 🏛 | — | — | ✅ |
| Gérer les lots de numérisation, contrôle qualité | — | — | — | — | — | 🏛 | — | — | ✅ |
| Livrer un lot | — | — | — | — | — | — | 👤 (lots affectés) | — | — |
| Gérer les unités de l'établissement | — | — | — | — | — | — | — | 🏛 | ✅ |
| Créer un établissement | — | — | — | — | — | — | — | — | ✅ |
| Gérer comptes et rôles | — | — | — | — | — | — | — | 🏛 (rôles limités) | ✅ |
| Tableau de bord d'établissement, exports | — | — | — | — | — | 🏛 | — | 🏛 | ✅ |
| Tableau de bord national | — | — | — | — | — | — | — | — | ✅ |
| Journal d'audit | — | — | — | — | — | — | — | 🏛 | ✅ |
| Paramètres généraux, préservation | — | — | — | — | — | — | — | — | ✅ |

## 6. Catalogue des politiques POL-xxx

Colonnes : **Ressource · Action · Rôles (politique d'endpoint) · Condition contextuelle (handler)**.

### Référentiel et administration

| POL | Ressource | Action | Rôles | Condition |
|---|---|---|---|---|
| POL-001 | Établissement | Créer, modifier, désactiver | `national-admin` | — |
| POL-002 | Unité organisationnelle | Créer, modifier, déplacer, désactiver | `national-admin`, `institution-admin` | `institution-admin` : unité dans sa portée |
| POL-003 | Référentiel (unités, disciplines, types) | Lire | Anonyme | Unités actives uniquement pour l'anonyme |
| POL-004 | Comptes et affectations de rôle | Lire, créer, modifier, révoquer | `national-admin`, `institution-admin` | `institution-admin` : portée cible ⊂ sa portée, rôle attribuable (§2) ; jamais sur son propre compte ; comptes `institution-admin` et `digitization-provider` : restrictions de RG-018 et RG-023 |
| POL-005 | Journal d'audit | Lire, exporter | `national-admin`, `institution-admin` | `institution-admin` : entrées de sa portée |
| POL-006 | Paramètres généraux, référentiel des disciplines et types | Modifier | `national-admin` | — |
| POL-007 | Affiliation | Valider (`decideAffiliationRequest`), modifier ou révoquer (`updateAffiliation`) | `national-admin`, `institution-admin` | Établissement dans la portée ; jamais sa propre demande ni sa propre affiliation (RG-035) |
| POL-008 | Paramétrage d'établissement (niveaux de validation, défauts de diffusion, domaines de courriel) | Modifier | `national-admin`, `institution-admin` | Portée ; domaines de courriel : `national-admin` seul (RG-006) |

### Documents et circuit de validation

| POL | Ressource | Action | Rôles | Condition |
|---|---|---|---|---|
| POL-010 | Document | Créer un dépôt | `depositor`, `library-manager` | `depositor` : rattachement à un établissement où il a une affiliation active ; `library-manager` : unité dans sa portée |
| POL-011 | Document | Modifier métadonnées, fichiers, contributeurs | `depositor`, `library-manager` | État ∈ {Brouillon, En correction} ; `depositor` : créateur du dépôt ; `library-manager` : portée. Hors de ces états, seul `library-manager` peut corriger les métadonnées d'un document Validé/Publié (nouvelle entrée d'historique) |
| POL-012 | Document | Lire en gestion (tous états, historique, fichiers non publiés) | `depositor`, `supervisor`, `validator`, `library-manager`, `institution-admin`, `national-admin` | `depositor` : créateur ; `supervisor` : encadrant du document ; autres : portée ; `national-admin` : tout |
| POL-013 | Document | Soumettre / resoumettre | `depositor`, `library-manager` | Mêmes conditions que POL-011 ; complétude vérifiée |
| POL-014 | Document | Valider, rejeter, demander correction | `validator` | Portée ; document au niveau de validation que le validateur peut traiter ; **le validateur n'est ni créateur ni contributeur du document** |
| POL-015 | Document | Émettre un avis d'encadrant | `supervisor` | Encadrant du document ; niveau « avis encadrant » activé pour l'établissement |
| POL-016 | Document | Retirer, remettre en ligne | `library-manager`, `national-admin` | Portée ; motif obligatoire |
| POL-017 | Document | Import en masse | `library-manager`, `national-admin` | Unité cible dans la portée |
| POL-018 | Document | Supprimer un brouillon | `depositor`, `library-manager` | État Brouillon, jamais soumis ; mêmes conditions que POL-011 |

### Droits de diffusion

| POL | Ressource | Action | Rôles | Condition |
|---|---|---|---|---|
| POL-020 | Politique d'accès, embargo, licence | Définir, modifier | `depositor`, `library-manager`, `national-admin` | `depositor` : proposition, uniquement en Brouillon/En correction ; `library-manager` : portée, tout état ; toute restriction d'un document publié est immédiate, tout élargissement exige une autorisation de diffusion enregistrée |
| POL-021 | Invitation (`guest_grant`) | Créer, révoquer | `library-manager`, `national-admin` | Portée ; date de fin obligatoire |
| POL-022 | Autorisation de diffusion (pièce justificative) | Déposer | `depositor`, `library-manager` | Mêmes conditions que POL-011 |
| POL-023 | Autorisation de diffusion | Lire | `validator`, `library-manager`, `institution-admin`, `national-admin` | Portée (donnée personnelle : signature) |

### Consultation

| POL | Ressource | Action | Rôles | Condition |
|---|---|---|---|---|
| POL-030 | Fiche documentaire | Rechercher, lire | Anonyme | Document publié (ou validé sous embargo) et `record_visibility = public` ; sinon POL-012 |
| POL-031 | Contenu | Consulter (visionneuse) | Anonyme | Décision §4 avec `view_level` |
| POL-032 | Contenu | Télécharger | Anonyme | Décision §4 avec `download_level` |
| POL-033 | Statistiques publiques agrégées | Lire | Anonyme | Agrégats sans donnée personnelle |
| POL-034 | Profil, préférences et centre de notifications, demande d'affiliation, invitations reçues | Lire, modifier | `reader` | Son propre profil |

### Numérisation

| POL | Ressource | Action | Rôles | Condition |
|---|---|---|---|---|
| POL-040 | Lot de numérisation | Créer, modifier, affecter, clôturer | `library-manager`, `national-admin` | Portée |
| POL-041 | Livraison | Déposer, consulter ses rejets | `digitization-provider` | Lot affecté au prestataire, lot ouvert |
| POL-042 | Item de lot | Contrôle qualité (accepter, rejeter) | `library-manager` | Portée |
| POL-043 | Lot | Lire | `library-manager`, `digitization-provider`, `institution-admin`, `national-admin` | Portée ; prestataire : lots affectés |

### Pilotage, préservation, partenaires

| POL | Ressource | Action | Rôles | Condition |
|---|---|---|---|---|
| POL-050 | Tableau de bord national | Lire, exporter | `national-admin` | — |
| POL-051 | Tableau de bord d'établissement | Lire, exporter | `institution-admin`, `library-manager`, `national-admin` | Portée |
| POL-060 | État de préservation, contrôles d'intégrité, retraitement du texte (ADR-001) | Lire, déclencher | `national-admin` | — |
| POL-070 | API partenaires (métadonnées) | Lire, moissonner | client `partners.read` | Uniquement documents publiés et fiches publiques |
| POL-071 | API partenaires (contenus) | Télécharger | client `partners.content` | Uniquement `download_level = public` |

## 7. Configuration par surface API

| Surface | Authentification | Politique par défaut | Particularités |
|---|---|---|---|
| `/api/public/v1` | Optionnelle (Bearer OIDC) | Anonyme autorisé, politiques POL-03x | Cache public uniquement sur réponses anonymes ; rate limiting par IP |
| `/api/backoffice/v1` | Obligatoire (Bearer OIDC, audience `pnmt-api`) | Refus si aucune politique | MFA vérifiée via claim `acr` pour les rôles sensibles |
| `/api/partners/v1` | Client credentials (audience `pnmt-api`, scopes `partners.*`) | POL-070/071 | Quotas par client |
| `/oai` (V1.x) | Aucune | POL-070 appliquée aux fiches publiques | — |
| Livraisons SFTP | Clé SSH par compte prestataire | POL-041 | Dépôt dans un répertoire par lot, ingestion par le worker |

## 8. Jetons et claims

Jeton d'accès émis par Keycloak (realm `pnmt`) :

| Claim | Contenu | Usage |
|---|---|---|
| `sub` | Identifiant Keycloak | Clé de `user_profile.external_id` |
| `resource_access.pnmt-api.roles` | Rôles applicatifs | Politiques d'endpoint |
| `acr` | Niveau d'authentification (`mfa` si second facteur) | Exigence MFA |
| `email`, `email_verified` | Courriel | Affiliation par domaine |
| `scope` | Scopes OAuth (`partners.read`…) | Surface partenaires |

Les **portées** et **affiliations** ne sont **pas** dans le jeton (elles changent souvent et peuvent être nombreuses) : elles sont chargées par l'API depuis PostgreSQL (`Access`) et mises en cache 60 s au plus par utilisateur (10 s en mémoire locale, 50 s dans Valkey ; DAT §12). Un rôle présent dans le jeton mais sans affectation active en base est ignoré (la base fait foi pour la portée ; Keycloak fait foi pour l'authentification).

Durées : jeton d'accès 5 min, refresh 30 min glissant (8 h max), pour le back-office comme pour le portail. L'option « rester connecté » du portail (30 jours) est reportée à l'itération 04 ; elle ne devra pas allonger les sessions du back-office (décision du 2026-12-29).

## 9. Implémentation

- **Rôle utilisable** : affectation active en base **et** (rôle non sensible **ou** `acr = mfa`). Si la MFA est le seul obstacle, refus `auth.mfa-required` ; sinon `access.denied`. Sans second facteur, un compte garde ses rôles non sensibles.
- **Politiques d'endpoint** : `AuthorizationPolicy` ASP.NET Core nommées `POL-xxx`, déclarées dans un registre unique `Policies.cs` ; chaque endpoint porte `.RequireAuthorization("POL-0xx")` ou `.AllowAnonymous()` + politique publique explicite. Un test vérifie que chaque `operationId` du contrat a sa politique et que le `x-policy` du contrat correspond.
- **Contrôles contextuels** : `IScopeGuard.CheckAsync(unitId, ct)`, `IAccessDecisionService.Decide(...)`, appelés dans les handlers après chargement de l'agrégat et **avant** toute modification ; échec → `Result` en erreur (pas d'exception), traduit en `403`/`404` problem+json.
- **Filtrage des listes** : les requêtes de gestion appliquent un prédicat de portée (`WHERE owner_unit_id IN (descendants des portées)`) construit par `IScopeFilter` ; la table de fermeture `organization.unit_closure` rend ce prédicat indexable.
- **Recherche** : filtre OpenSearch construit par `AccessFilterBuilder` à partir du même modèle que §4.

## 10. Audit

Événements audités (table `audit.audit_entry`, append-only, droit `INSERT` seul pour l'application) :

| Catégorie | Exemples |
|---|---|
| Authentification | Connexion, échec, MFA, réinitialisation de mot de passe (événements Keycloak exportés) |
| Habilitations | Affectation / révocation de rôle, validation d'affiliation, invitation |
| Circuit documentaire | Soumission, validation, rejet, demande de correction, publication, retrait |
| Droits | Modification de politique d'accès, d'embargo, de licence |
| Accès sensibles | Consultation / téléchargement d'un contenu `institution`, `guests` ou de gestion (ACC-010) |
| Administration | Paramètres, import en masse, création d'établissement |
| Préservation | Échec d'intégrité, restauration |

**Alimentation** : attribut `[Audited]` sur la commande ; le middleware enregistre un message local durable dans la transaction de la commande (refus et échecs : hors transaction, `outcome = denied` ou `failed`), traité par le module Audit. Le message reste dans PostgreSQL et ne transite pas par RabbitMQ (données personnelles) ; Audit ne consomme pas les événements d'intégration. Un 403 prononcé par la politique d'un endpoint d'écriture, avant le bus, est aussi tracé (`outcome = denied`) : l'endpoint déclare sa commande par `Audits<TCommand>()` ; les 401 et les lectures ne le sont pas. `UPDATE` et `DELETE` sont refusés par un déclencheur, quel que soit le rôle PostgreSQL.

**Authentification** : les événements de connexion sont conservés 1 an par Keycloak ; leur import dans le journal est prévu à l'itération 06, avec l'écran de consultation.

Champs : `id`, `occurred_at`, `actor_user_id`, `actor_roles`, `action`, `resource_type`, `resource_id`, `scope_unit_id`, `ip`, `user_agent`, `correlation_id`, `before` / `after` (JSONB, sans contenu de fichier), `outcome`.
Conservation : 1 an en ligne, puis archivage 5 ans (à valider avec la MOA et l'ARTCI).

## 11. Cycle de vie des accès

- **Création** : inscription en libre-service (`reader` + `depositor`, USR-007) avec vérification du courriel ; comptes de gestion créés par un administrateur.
- **Revue périodique** : chaque semestre, l'`institution-admin` confirme les affectations de sa portée ; les affectations non confirmées sont suspendues.
- **Perte du second facteur** : la réinitialisation du mot de passe ne permet pas d'en enregistrer un nouveau (RG-021), sinon l'accès à la boîte aux lettres suffirait à contourner la MFA. Un administrateur technique retire le facteur dans la console Keycloak après vérification de l'identité du titulaire (action tracée par les événements d'administration) ; un nouvel enrôlement est imposé à la connexion suivante. Limite : tant qu'un compte n'a pas de facteur enrôlé (jamais enrôlé, ou facteur retiré par un administrateur), l'accès à sa boîte aux lettres suffit à en enrôler un ; le retrait se fait donc au moment où le titulaire peut se reconnecter.
- **Départ** : révocation des rôles et fin d'affiliation ; les documents déposés restent attachés à l'auteur.
- **Prestataires** : comptes limités à la durée du marché ; désactivation automatique à la date de fin.
- **Comptes inactifs** : comptes de gestion sans connexion depuis 90 jours suspendus.
- **Accès d'urgence** : un compte `national-admin` de secours (break-glass) dans le coffre de secrets, usage journalisé et alerté.

## 12. Protection des fichiers

- Aucun bucket public ; fichiers servis via l'API (flux) ou URL présignée de 60 s après décision d'accès.
- Filigrane dynamique (identifiant utilisateur, date) sur les téléchargements de niveau `institution` ou `guests` (paramétrable).
- En-têtes : `Content-Disposition`, `X-Content-Type-Options: nosniff`, CSP stricte sur la visionneuse.
- Upload : taille max 500 Mo par fichier (dépôt) et 5 Go (livraison), types autorisés (PDF, PDF/A, TIFF pour livraisons, images et archives pour annexes — à confirmer), antivirus avant toute lecture par un autre composant.

## 13. Tests de la couche d'autorisation

- **Couverture du contrat** : chaque `operationId` du contrat a une politique ; `x-policy` = politique de l'endpoint.
- **Tests par politique** (intégration) : pour chaque POL, un cas autorisé et au moins un cas refusé par rôle non autorisé et par portée dépassée.
- **Table de vérité de la décision d'accès** (§4) en tests unitaires paramétrés : états × niveaux × sujets × embargo × invitation.
- **Non-fuite** : la recherche plein texte ne renvoie aucun extrait d'un contenu non consultable.
- **Séparation des tâches** : un validateur auteur du document est refusé.

## 14. Conformité

| Exigence | Mesure |
|---|---|
| Loi n° 2013-450 (protection des données personnelles, Côte d'Ivoire) | Formalités auprès de l'ARTCI, registre des traitements, information des personnes, droits d'accès/rectification/opposition, sécurité, hébergement national |
| AIPD | Recommandée (données d'étudiants, publication nominative, volume national) |
| Droits d'auteur | Autorisation de diffusion enregistrée avant élargissement de diffusion, licence par document, retrait sur demande justifiée |
| Minimisation | Notes et mentions non publiées par défaut ; pièces justificatives en accès gestion seulement |
| Rétention | Comptes inactifs supprimés après 3 ans (hors auteurs de documents conservés) ; journaux selon §10 |

> Références réglementaires à confirmer par un juriste ivoirien et le commanditaire.
