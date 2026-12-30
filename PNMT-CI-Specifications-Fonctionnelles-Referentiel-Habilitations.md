# PNMT-CI — Spécifications fonctionnelles : Référentiel et habilitations

> Version 0.2 · 2026-12-25 · Statut : **à valider (Gate 3)** · Chapeau : `PNMT-CI-Specifications-Fonctionnelles.md`
> Règles RG-001 à RG-049 · User stories US-001 à US-019 · Sécurité : `PNMT-CI-Securite.md`

## 1. Règles de gestion

### 1.1 Référentiel organisationnel

| RG | Règle |
|---|---|
| RG-001 | Un **établissement** (racine) a un type (`university`, `school`, `institute`), un secteur (`public`, `private`), un nom et un sigle **uniques** parmi les établissements actifs. |
| RG-002 | Types d'unités enfants autorisés : sous un établissement → `faculty`, `ufr`, `school`, `institute`, `laboratory`, `research_team` ; sous `faculty`/`ufr`/`school`/`institute` → `department`, `laboratory`, `research_team` ; sous `department` → `program`, `laboratory`, `research_team` ; sous `laboratory` → `research_team`. Toute autre combinaison est refusée (`organization.invalid-parent-type`). |
| RG-003 | Une unité n'est **jamais supprimée**. Elle est **désactivée** (date de fin) : elle n'accepte plus de nouveau dépôt ni de nouveau lot ; les documents et comptes rattachés sont conservés et restent affichés avec leur rattachement. |
| RG-004 | Tout renommage, déplacement ou désactivation d'une unité est **historisé** (avant/après, auteur, date, motif obligatoire). Le déplacement d'une unité emporte ses descendants ; les documents restent rattachés à l'unité (le chemin affiché est le chemin courant). |
| RG-005 | Une unité désactivée ne peut avoir d'enfant actif : la désactivation d'un parent exige la désactivation ou le déplacement préalable de ses enfants actifs. |
| RG-006 | Le **paramétrage d'un établissement** comprend : niveaux de validation ordonnés (un niveau `supervisor_opinion` optionnel en premier, puis **au moins un** niveau `validator`), politique de diffusion par défaut, domaines de courriel institutionnels, champs obligatoires supplémentaires. Les **domaines de courriel** sont déclarés, modifiés et retirés par le seul `national-admin`, car ils ouvrent une affiliation automatique (RG-035) ; un `institution-admin` les lit et modifie le reste (décision du 2026-12-25). |
| RG-007 | Un domaine de courriel ne peut être déclaré que par **un seul** établissement. |
| RG-008 | Un établissement ne reçoit de dépôt que s'il a au moins **un** `library-manager` et **un** `validator` actifs ; à défaut, la création de dépôt est refusée avec un message invitant à contacter l'établissement. |
| RG-009 | Le **référentiel des disciplines** est national, hiérarchique (2 niveaux minimum : domaine → discipline), géré par l'administration nationale. Une discipline utilisée n'est jamais supprimée, seulement désactivée (plus proposée à la saisie, conservée sur les documents). Référentiel initial : nomenclature du CAMES (à confirmer par la MOA). |

### 1.2 Comptes et rôles

| RG | Règle |
|---|---|
| RG-015 | Un compte est identifié par un **courriel unique** vérifié. À la création d'un compte par un administrateur, un courriel déjà utilisé est refusé (`409`), y compris si le compte existant est hors de sa portée : l'existence du compte est alors révélée, risque accepté (décision du 2026-12-25). |
| RG-016 | Une affectation de rôle a une **portée** conforme à `PNMT-CI-Securite.md` §3.1 (nationale pour `national-admin`, unité pour les rôles de gestion, lots pour les prestataires). |
| RG-017 | `institution-admin` n'attribue que `library-manager`, `validator`, `supervisor`, `depositor`, dans sa portée. Seul `national-admin` attribue `national-admin`, `institution-admin`, `digitization-provider`. |
| RG-018 | Nul ne crée, modifie ou révoque **ses propres** affectations ni ne suspend son propre compte. Un `institution-admin` ne peut ni suspendre, ni désactiver, ni poser de date de fin sur le compte d'un autre `institution-admin`, même de sa portée : seul un `national-admin` le peut. Il ne peut pas non plus **renommer** un `national-admin` ni un autre `institution-admin`, ni **réactiver** un compte suspendu ou désactivé par un `national-admin`. Seul un `national-admin` retire une date de fin de compte (décisions du 2026-12-25). La date fixée par un `national-admin` est un **plafond** : un `institution-admin` peut l'avancer, puis revenir jusqu'à elle, jamais la dépasser ; il modifie librement une date fixée par un administrateur d'établissement, même passée (décision du 2026-12-28). |
| RG-019 | Le **second facteur (MFA)** est obligatoire pour `national-admin`, `institution-admin`, `library-manager`, `validator`, `digitization-provider` : un utilisateur portant l'un de ces rôles doit enrôler un second facteur à sa connexion suivante ; tant qu'il ne l'a pas fait, les actions protégées par ces rôles sont refusées (`auth.mfa-required`). |
| RG-020 | **Inscription libre** (si activée, paramètre national) : courriel vérifié, mot de passe conforme (12 caractères minimum, différent du courriel, non compromis), rôles attribués : `reader` et `depositor`. |
| RG-021 | **Réinitialisation** du mot de passe : lien à usage unique valable 30 minutes ; le message affiché est identique que le compte existe ou non. La réinitialisation ne change **que** le mot de passe : un second facteur déjà enrôlé reste exigé et ne peut être ni remplacé ni ajouté par ce lien. En cas de perte du second facteur, un administrateur le retire après vérification de l'identité du titulaire. |
| RG-022 | Après **5 échecs** de connexion, le compte est temporairement bloqué (délai croissant de 1 à 15 minutes). |
| RG-023 | Un **compte prestataire** a obligatoirement une entreprise (`providerCompany`) et une date de fin de compte (fin du marché) ; à cette date, le compte est désactivé automatiquement ; son titulaire, même suspendu, est prévenu par courriel **30 jours** avant (décision du 2026-12-28). Comme le rôle lui-même (RG-017), son entreprise, sa date de fin, sa désactivation et sa réactivation relèvent du seul `national-admin` ; un `institution-admin` peut en revanche **suspendre** un prestataire de sa portée. Un compte reste prestataire après l'échéance de son rôle. La date de fin d'un prestataire se modifie mais ne se retire pas tant que son rôle est en cours (décision du 2026-12-25) ; une fois ce rôle terminé, un `national-admin` peut la retirer : ce retrait, tracé au journal d'audit, met fin à la qualité de prestataire, jusqu'à une éventuelle nouvelle attribution du rôle (décision du 2026-12-28). |
| RG-024 | Un compte portant un rôle de gestion sans connexion depuis **90 jours** est suspendu ; seule une réactivation par un administrateur le rétablit. |
| RG-025 | **Revue semestrielle** : le 1er avril et le 1er octobre, chaque `institution-admin` reçoit la liste des affectations de sa portée à confirmer ; une affectation non confirmée sous 30 jours est suspendue (le `national-admin` revoit les `institution-admin`). |
| RG-026 | L'historique des connexions (succès, échecs, MFA) et des actions sensibles est conservé **1 an** en ligne et consultable selon POL-005. |
| RG-027 | Le premier `national-admin` est créé à l'installation ; il existe en permanence au moins deux `national-admin` actifs (la révocation du dernier ou de l'avant-dernier est refusée). Seuls comptent les comptes qui se sont **déjà connectés au moins une fois avec leur second facteur** (décision du 2026-12-25) : un compte jamais activé, ou sans second facteur, ne garantit pas une seconde personne capable d'agir. |

### 1.3 Affiliations

| RG | Règle |
|---|---|
| RG-035 | **Affiliation automatique** : un compte dont le courriel vérifié appartient à un domaine déclaré par un établissement reçoit une affiliation `student` active jusqu'au **31 octobre** de l'année universitaire suivante ; elle est renouvelée automatiquement à chaque connexion si le courriel reste vérifié. L'administrateur d'établissement peut en modifier le statut et la date de fin. Une date de fin **avancée** par un administrateur est respectée : l'affiliation n'est plus renouvelée automatiquement, tant qu'un administrateur n'a pas fixé une date plus tardive. Nul ne traite sa propre demande d'affiliation ni ne modifie sa propre affiliation (décisions du 2026-12-25). *Hypothèse H1 (à valider par la MOA)* : l'année universitaire N/N+1 commence le 1er septembre N et l'affiliation expire le 31 octobre N+1 (inscription en décembre 2026 → 31/10/2027). |
| RG-036 | **Affiliation manuelle** : demande de l'utilisateur (statut, numéro d'étudiant facultatif, commentaire) approuvée par un `institution-admin` qui fixe une date de fin (au plus 5 ans) ; refus motivé. Une seule demande en attente par utilisateur et par établissement. |
| RG-037 | Un **rôle de gestion** dans un établissement vaut affiliation implicite à cet établissement pendant la validité du rôle. |
| RG-038 | Une affiliation échue ou révoquée ne donne plus accès aux contenus `institution` ; l'utilisateur est prévenu **30 jours** avant l'échéance. |
| RG-039 | Le numéro d'étudiant est une donnée personnelle : visible uniquement par les `institution-admin` de l'établissement concerné, supprimé 30 jours après la décision. |

> Hypothèse à valider par la MOA : les sources d'affiliation retenues sont le domaine de courriel, la validation manuelle et le rôle de gestion ; la fédération SSO (US-017) s'ajoutera comme source automatique.

## 2. User stories

### US-001 — Enregistrer un établissement
**Priorité** : Must · **Cahier** : ETB-001, ETB-002 · **Règles** : RG-001, RG-007 · **Politique** : POL-001
**En tant que** administratrice nationale **je veux** enregistrer une université, une école ou un institut, public ou privé, **afin de** l'intégrer à la plateforme.
**Contrats** : `createInstitution`, `updateOrganizationUnit` · `organization.unit-created.v1`
**Critères d'acceptation**
- Étant donné une administratrice nationale, quand elle enregistre « Université Alassane Ouattara », sigle « UAO », secteur public, type université, alors l'établissement est créé, actif, visible dans le référentiel et dans la navigation publique dès qu'il a un document publié.
- Étant donné un établissement actif de sigle « UAO », quand on en crée un autre avec le même sigle, alors la création est refusée (`409`).
- Étant donné un administrateur d'établissement, quand il tente de créer un établissement, alors l'accès est refusé (`403`).

### US-002 — Structurer un établissement
**Priorité** : Must · **Cahier** : ETB-003, ETB-004 · **Règles** : RG-002 à RG-005 · **Politique** : POL-002
**En tant que** administrateur d'établissement **je veux** créer et organiser les UFR, facultés, écoles, instituts, départements et filières de mon établissement **afin de** rattacher correctement les documents.
**Contrats** : `createOrganizationUnit`, `updateOrganizationUnit`, `listOrganizationUnits`, `getOrganizationUnit` · `organization.unit-created.v1`, `organization.unit-updated.v1`
**Critères d'acceptation**
- Étant donné un établissement de sa portée, quand il crée une UFR puis un département sous cette UFR, alors l'arbre affiche Établissement > UFR > Département.
- Étant donné un département, quand il tente d'y créer une UFR, alors la création est refusée (`organization.invalid-parent-type`).
- Étant donné une unité d'un autre établissement, quand il tente de la modifier, alors l'accès est refusé (`access.out-of-scope`).
- Étant donné une UFR ayant des départements actifs, quand il la désactive, alors l'action est refusée tant que ses enfants sont actifs (RG-005).
- Étant donné un département renommé, quand on consulte un document qui y est rattaché, alors le nouveau nom est affiché.

### US-003 — Gérer les laboratoires et équipes de recherche
**Priorité** : Should · **Cahier** : ETB-005 · **Règles** : RG-002 · **Politique** : POL-002
**En tant que** administrateur d'établissement **je veux** déclarer les laboratoires et équipes **afin de** les associer aux thèses.
**Contrats** : `createOrganizationUnit`
**Critères d'acceptation**
- Étant donné une UFR, quand il crée un laboratoire puis une équipe sous ce laboratoire, alors ils sont proposés dans le champ « laboratoire » des thèses de l'établissement.

### US-004 — Consulter l'historique organisationnel
**Priorité** : Could · **Cahier** : ETB-008 · **Règles** : RG-004 · **Politique** : POL-002
**En tant que** administrateur d'établissement **je veux** consulter l'historique des changements d'une unité **afin de** comprendre les rattachements anciens.
**Contrats** : `getOrganizationUnitHistory`
**Critères d'acceptation**
- Étant donné une unité renommée puis déplacée, quand il consulte son historique, alors il voit deux entrées avec date, auteur, avant/après et motif.

### US-005 — Paramétrer un établissement
**Priorité** : Must (multi-niveaux : Should) · **Cahier** : VAL-011, QUA-016 · **Règles** : RG-006, RG-007, RG-008 · **Politique** : POL-008
**En tant que** administrateur d'établissement **je veux** définir le circuit de validation et la diffusion par défaut **afin d'**adapter la plateforme aux règles de mon établissement ; les domaines de courriel sont déclarés par l'administration nationale (RG-006).
**Contrats** : `getInstitutionSettings`, `updateInstitutionSettings`
**Critères d'acceptation**
- Étant donné un paramétrage sans niveau `validator`, quand il l'enregistre, alors l'enregistrement est refusé (`422`).
- Étant donné un circuit « avis encadrant + validation département + validation bibliothèque », quand un document est soumis, alors il suit ces trois niveaux dans l'ordre (voir US-035).
- Étant donné le domaine `@uao.ci` déjà déclaré par un autre établissement, quand un administrateur national le déclare, alors l'enregistrement est refusé (RG-007).
- Étant donné un administrateur d'établissement, quand il modifie les domaines de courriel, alors l'action est refusée ; quand il modifie le reste du paramétrage, alors les domaines sont conservés (RG-006).
- Étant donné un document déjà soumis, quand le circuit est modifié, alors le document conserve le circuit en vigueur à sa soumission.

### US-006 — Créer un compte de gestion et attribuer des rôles
**Priorité** : Must · **Cahier** : USR-001, USR-003, USR-004, USR-005, ETB-006 · **Règles** : RG-015 à RG-019 · **Politique** : POL-004
**En tant que** administrateur d'établissement **je veux** créer les comptes des responsables documentaires et validateurs et leur attribuer des rôles sur une portée **afin qu'**ils n'accèdent qu'aux fonctions et documents de leur périmètre.
**Contrats** : `createUser`, `assignRole`, `listUsers`, `getUser` · `access.role-assigned.v1`
**Critères d'acceptation**
- Étant donné un administrateur de l'UAO, quand il crée le compte de Mariam avec le rôle `library-manager` sur l'UAO, alors Mariam reçoit un courriel d'activation et, à sa première connexion, doit enrôler un second facteur.
- Étant donné un administrateur de l'UAO, quand il attribue `validator` sur une UFR de l'UAO, alors le validateur ne voit que les documents de cette UFR et de ses descendants.
- Étant donné un administrateur de l'UAO, quand il tente d'attribuer `institution-admin` ou une portée hors UAO, alors l'action est refusée (`user.role-not-assignable` / `access.out-of-scope`).
- Étant donné un administrateur, quand il tente de modifier ses propres rôles, alors l'action est refusée.

### US-007 — Révoquer un rôle ou suspendre un compte
**Priorité** : Must · **Cahier** : USR-003 · **Règles** : RG-018, RG-027 · **Politique** : POL-004
**En tant que** administrateur **je veux** révoquer une affectation ou suspendre un compte **afin de** retirer immédiatement des droits.
**Contrats** : `revokeRole`, `updateUser` · `access.role-revoked.v1`
**Critères d'acceptation**
- Étant donné un validateur dont le rôle est révoqué, quand il rafraîchit sa file de validation, alors l'accès est refusé dans la minute qui suit (cache ≤ 60 s).
- Étant donné un compte suspendu, quand son titulaire tente de se connecter, alors la connexion est refusée.
- Étant donné deux `national-admin` actifs, quand on révoque l'un d'eux, alors l'action est refusée (RG-027).

### US-008 — S'inscrire
**Priorité** : Should · **Cahier** : USR-007 · **Règles** : RG-020, RG-035 · **Politique** : — (Keycloak) puis POL-034
**En tant qu'**étudiante ou chercheur **je veux** créer mon compte **afin de** consulter les documents réservés et déposer mes travaux.
**Contrats** : inscription Keycloak, `getMyProfile`
**Critères d'acceptation**
- Étant donné l'inscription activée, quand Fatou s'inscrit avec `fatou@uao.ci` et vérifie son courriel, alors son compte a les rôles `reader` et `depositor` et une affiliation `student` à l'UAO (RG-035).
- Étant donné un courriel non institutionnel, quand l'inscription aboutit, alors le compte n'a aucune affiliation et le profil propose de demander une affiliation.
- Étant donné un mot de passe de 8 caractères, quand elle s'inscrit, alors l'inscription est refusée avec la règle affichée.

### US-009 — S'authentifier de manière sécurisée
**Priorité** : Must · **Cahier** : USR-002 · **Règles** : RG-019, RG-022 · **Politique** : —
**En tant qu'**utilisateur **je veux** me connecter de façon sécurisée **afin de** protéger mon compte et les documents.
**Contrats** : Keycloak (OIDC, MFA)
**Critères d'acceptation**
- Étant donné un validateur sans second facteur, quand il se connecte, alors l'enrôlement TOTP lui est imposé avant tout accès au back-office.
- Étant donné 5 mots de passe erronés, quand l'utilisateur réessaie, alors le compte est temporairement bloqué et l'événement est journalisé.
- Étant donné un lecteur (`reader` seul), quand il se connecte, alors aucun second facteur n'est exigé (proposé en option).

### US-010 — Réinitialiser son mot de passe
**Priorité** : Must · **Cahier** : USR-010 · **Règles** : RG-021 · **Politique** : —
**En tant qu'**utilisateur **je veux** réinitialiser mon mot de passe **afin de** retrouver l'accès à mon compte.
**Contrats** : Keycloak
**Critères d'acceptation**
- Étant donné un courriel inconnu, quand on demande une réinitialisation, alors le même message neutre est affiché qu'avec un courriel connu.
- Étant donné un lien de réinitialisation de plus de 30 minutes ou déjà utilisé, quand on l'ouvre, alors il est refusé.

### US-011 — Demander une affiliation
**Priorité** : Must · **Cahier** : ACC-004 · **Règles** : RG-036, RG-039 · **Politique** : POL-034
**En tant que** chercheur **je veux** demander mon rattachement à un établissement **afin d'**accéder à ses documents réservés.
**Contrats** : `requestAffiliation` · `access.affiliation-requested.v1`
**Critères d'acceptation**
- Étant donné un compte sans affiliation, quand il demande une affiliation `researcher` à l'UAO, alors la demande est en attente et les administrateurs de l'UAO sont notifiés.
- Étant donné une demande déjà en attente pour l'UAO, quand il en dépose une seconde, alors elle est refusée (`409`).

### US-012 — Traiter les demandes d'affiliation
**Priorité** : Must · **Cahier** : ACC-004 · **Règles** : RG-036, RG-038 · **Politique** : POL-007
**En tant qu'**administrateur d'établissement **je veux** approuver ou refuser les demandes **afin de** contrôler l'accès aux documents réservés.
**Contrats** : `listAffiliationRequests`, `decideAffiliationRequest`, `updateAffiliation` · `access.affiliation-request-decided.v1`, `access.affiliation-changed.v1`
**Critères d'acceptation**
- Étant donné une demande en attente, quand il l'approuve avec une date de fin, alors l'utilisateur obtient l'accès aux contenus `institution` de l'UAO et en est notifié.
- Étant donné une approbation sans date de fin ou avec une date à plus de 5 ans, alors elle est refusée (`422`).
- Étant donné un refus, quand il est enregistré sans motif, alors il est refusé ; avec motif, l'utilisateur est notifié du motif.

### US-013 — Gérer son profil et ses préférences
**Priorité** : Must · **Cahier** : USR-001, NOT-005 · **Règles** : RG-252 · **Politique** : POL-034
**En tant qu'**utilisateur **je veux** consulter mes rôles et affiliations et régler mes notifications **afin de** maîtriser mon compte.
**Contrats** : `getMyProfile`, `updateMyProfile`
**Critères d'acceptation**
- Étant donné un utilisateur connecté, quand il ouvre « Mon compte », alors il voit ses rôles avec portée, ses affiliations avec date de fin et ses demandes.
- Étant donné les notifications obligatoires (RG-252), quand il tente de les désactiver, alors l'option n'est pas proposée.

### US-014 — Gérer les comptes des prestataires de numérisation
**Priorité** : Must · **Cahier** : NUM-003 (C3) · **Règles** : RG-017, RG-023 · **Politique** : POL-004
**En tant qu'**administratrice nationale **je veux** créer les comptes des prestataires avec leur entreprise et la date de fin du marché **afin qu'**ils livrent les lots qui leur sont affectés et rien d'autre.
**Contrats** : `createUser`, `assignRole`, `updateUser`
**Critères d'acceptation**
- Étant donné un compte prestataire sans date de fin, quand on l'enregistre, alors il est refusé (`422`).
- Étant donné un compte prestataire arrivé à sa date de fin, quand le prestataire se connecte, alors la connexion est refusée et l'accès SFTP est désactivé.
- Étant donné un prestataire, quand il ouvre la liste des documents, alors l'accès est refusé : il ne voit que ses lots (POL-043).
- Étant donné un compte dont le rôle prestataire est terminé, quand un `national-admin` retire sa date de fin, alors le compte n'est plus prestataire et n'est plus désactivé à cette date.

### US-015 — Revoir périodiquement les habilitations
**Priorité** : Should · **Cahier** : USR-003, QUA-008 · **Règles** : RG-024, RG-025 · **Politique** : POL-004
**En tant qu'**administrateur d'établissement **je veux** confirmer chaque semestre les rôles de mon périmètre **afin de** supprimer les droits devenus inutiles.
**Contrats** : `listUsers`, `confirmRoleAssignments`, `revokeRole`
**Critères d'acceptation**
- Étant donné le 1er avril, quand la revue démarre, alors chaque administrateur d'établissement reçoit la liste de ses affectations à confirmer.
- Étant donné une affectation non confirmée 30 jours après, alors elle est suspendue et son titulaire est notifié.
- Étant donné un compte de gestion sans connexion depuis 90 jours, alors il est suspendu (RG-024).

### US-016 — Gérer le référentiel des disciplines
**Priorité** : Must · **Cahier** : DOC-008, VALS-005 · **Règles** : RG-009 · **Politique** : POL-006 (lecture POL-003)
**En tant qu'**administratrice nationale **je veux** maintenir la liste hiérarchique des disciplines **afin que** tous les établissements classent leurs travaux de la même façon.
**Contrats** : `listDisciplines`, `createDiscipline`, `updateDiscipline`
**Critères d'acceptation**
- Étant donné une discipline utilisée par des documents, quand elle est désactivée, alors elle n'est plus proposée à la saisie mais reste affichée sur ces documents et dans les facettes.
- Étant donné un code de discipline déjà existant, quand on en crée une avec ce code, alors la création est refusée.

### US-017 — Se connecter avec le compte de son université
**Priorité** : Could · **Cahier** : USR-008 · **Règles** : RG-035 · **Politique** : —
**En tant qu'**étudiant **je veux** me connecter avec l'identifiant de mon université **afin de** ne pas gérer un mot de passe de plus.
**Contrats** : fédération Keycloak (SAML/OIDC) par établissement
**Critères d'acceptation**
- Étant donné un établissement fédéré, quand un étudiant se connecte via son université, alors son compte est créé ou relié par courriel et reçoit une affiliation de source `federation`.
