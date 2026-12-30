# Iteration 01 - Cahier de recette

> Statut : **à relire** · Rédigé le 2026-12-25 avec l'aide de l'IA, avant l'implémentation (plan, Task 3). Les libellés d'écran et les noms de tests seront vérifiés sur le code livré avant la campagne (Task 19).

**Périmètre** : US-001 à US-014, US-016 ; US-015 (confirmation manuelle) ; REC-001 · **Environnement** : machine de recette à désigner (D-1) ; le poste actuel est écarté (2026-12-30) · **Version** : commit `d5f9aaf` pour les cas automatiques ; version des cas manuels à reporter

## Mode d'emploi

- **Auto** : prouvé par un test d'intégration ; on constate que le job `backend-integration` est vert sur le commit recetté, sans rien rejouer. Les noms cités sont **prévus**, sauf ceux déjà livrés : dossier `Identity/` en Task 4 (`StepUpTests`, `AccountSecurityTests`, `RealmTests`), dossiers `Audit/` et `Security/` en Tasks 6 et 8 ; ils sont tenus à jour à chaque groupe de tâches. Chemins relatifs à `Pnmt.IntegrationTests/`.
- **Manuel** : joué par la MOA ou l'utilisateur, pas à pas.
- **Couvre** : `US-002.3` désigne le troisième critère d'acceptation de US-002 dans les spécifications.
- Gravité des anomalies : spécifications chapeau §8.4. Identifiants `ANO-01-xxx`.
- **Données fictives uniquement** : aucune personne ni adresse réelle. Les établissements du jeu de démonstration sont fictifs.

### Profils

| Profil | Rôle | Portée |
|---|---|---|
| P-NAT | `national-admin` (deux comptes, RG-027) | Nationale |
| P-ADM-A, P-ADM-B | `institution-admin` | Établissement A, établissement B |
| P-LIB-A | `library-manager` | Établissement A ; créé pendant la campagne |
| P-VAL-A | `validator` | Une UFR de A |
| P-PRE | `digitization-provider` | Établissement A |
| P-ETU, P-CHE | `reader`, `depositor` | — ; courriel d'un domaine déclaré par A, ou d'un autre domaine |

Les comptes sont créés par `--seed-demo` (Task 17) ; leurs mots de passe viennent de l'environnement et ne figurent pas ici. Le second facteur s'enrôle à la première connexion.

| Profil | Compte de démonstration |
|---|---|
| P-NAT | `admin.national1@pnmt.example`, `admin.national2@pnmt.example` |
| P-ADM-A, P-ADM-B | `admin.a@pnmt.example`, `admin.b@pnmt.example` |
| P-VAL-A | `validateur.a@pnmt.example` |
| P-PRE | `numerisation.a@pnmt.example` |
| P-ETU, P-CHE | `etudiant@etu.ufl.example`, `chercheur@chercheurs.example` |

A = « Université fictive des Lagunes » (`UFL-DEMO`), B = « Institut fictif de la Savane » (`IFS-DEMO`). P-LIB-A se crée avec une autre adresse que `bibliotheque.a@pnmt.example`, déjà semée.

### Prérequis

1. Environnement installé selon `realisation/docs/deployment/recette.md` (Task 17), contrôle `smoke-recette.sh` réussi.
2. Messagerie de recette (Mailpit) accessible au recetteur.
3. Deux navigateurs ou profils distincts ; une application TOTP sur téléphone.

## Cas de test

### Référentiel

#### CT-01-001 — Enregistrer, structurer et doter un établissement d'un administrateur, sans intervention technique

**Couvre** : US-001.1, US-002.1, US-006.1 · REC-001 · RG-001, RG-002, RG-017, RG-019 · POL-001, POL-002, POL-004  
**Type** : Manuel  
**Profil** : administratrice nationale (P-NAT), puis le nouvel administrateur · **Préconditions** : environnement installé, adresse de messagerie de test disponible

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Se connecter au back-office, saisir le code TOTP, ouvrir « Référentiel » | La liste des établissements s'affiche |
| 2 | Enregistrer un établissement fictif : nom, sigle, secteur public, type université | L'établissement apparaît, actif |
| 3 | Créer un compte avec le rôle administrateur d'établissement sur cet établissement | Le compte est créé ; un courriel d'activation arrive dans la messagerie de recette |
| 4 | Dans un autre navigateur, suivre le lien, choisir un mot de passe, enrôler le second facteur | L'accès au back-office est ouvert ; seul cet établissement est modifiable |
| 5 | Avec ce compte, créer une UFR, puis un département sous cette UFR | L'arbre affiche Établissement > UFR > Département |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-002 — Créer un établissement

**Couvre** : US-001.1 · RG-001 · POL-001 · `createInstitution`, `listPublicOrganizations`  
**Type** : Auto (`US001_Institution_is_created_active_and_publicly_listed`, `Organization`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer « Université Alassane Ouattara », sigle « UAO », secteur public | `201` ; établissement actif, présent dans la liste publique |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-003 — Refuser un sigle ou un nom déjà pris

**Couvre** : US-001.2 · RG-001, H3 · `createInstitution`  
**Type** : Auto (`US001_Duplicate_acronym_is_refused`, `Organization`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : établissement actif « UAO »

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un autre établissement « UAO », puis « uao », puis deux créations simultanées | `409 organization.duplicate` ; en simultané, une seule réussit |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-004 — Refuser la création d'un établissement à un administrateur d'établissement

**Couvre** : US-001.3 · POL-001 · `createInstitution`  
**Type** : Auto (`US001_Institution_admin_cannot_create_an_institution`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un établissement | `403 access.denied` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-005 — Créer une UFR puis un département

**Couvre** : US-002.1 · RG-002 · POL-002 · `createOrganizationUnit`, `listOrganizationUnits`  
**Type** : Auto (`US002_Units_are_nested_under_the_institution`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : établissement A

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer une UFR, puis un département sous cette UFR | `201` ; arbre Établissement > UFR > Département |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-006 — Refuser un type d'unité incompatible avec son parent

**Couvre** : US-002.2 · RG-002  
**Type** : Auto (`US002_Invalid_parent_type_is_refused`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : un département

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer une UFR sous ce département | `422 organization.invalid-parent-type` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-007 — Refuser la modification d'une unité d'un autre établissement

**Couvre** : US-002.3 · POL-002  
**Type** : Auto (`US002_Unit_of_another_institution_is_out_of_scope`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : une unité de l'établissement B

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Modifier cette unité | `403 access.out-of-scope` ; unité inchangée |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-008 — Refuser la désactivation d'une unité qui a des enfants actifs

**Couvre** : US-002.4 · RG-003, RG-005  
**Type** : Auto (`US002_Unit_with_active_children_cannot_be_deactivated`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : une UFR avec un département actif

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Désactiver l'UFR, puis désactiver le département et recommencer | `409 organization.has-active-children`, puis succès |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-009 — Renommer un département

**Couvre** : US-002.5 · RG-004  
**Type** : Auto (`US002_Renamed_unit_shows_its_new_name`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : un département

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Renommer avec un motif ; recommencer sans motif | Nouveau nom dans le référentiel ; sans motif : `422` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-010 — Utiliser l'arbre organisationnel

**Couvre** : US-002.1, US-002.4 · RG-002 à RG-005 · QUA-001  
**Type** : Manuel  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : établissement A avec deux UFR et un département

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Ajouter une unité sous le département | Seuls les types autorisés sont proposés |
| 2 | Déplacer le département vers l'autre UFR en indiquant un motif | L'arbre est à jour, le département conserve ses sous-unités |
| 3 | Désactiver l'UFR qui contient le département | Un message clair demande de traiter d'abord les sous-unités |
| 4 | Afficher les unités inactives, rechercher une unité par son nom | L'unité est trouvée ; les inactives sont distinguées sans se fier à la seule couleur |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-011 — Refuser un déplacement impossible

**Couvre** : US-002 (complément) · RG-004, H5 · POL-002  
**Type** : Auto (`US002_Invalid_move_is_refused`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : arbre à trois niveaux

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Déplacer une unité sous elle-même, sous un descendant, puis vers l'établissement B | `422 organization.invalid-move` ; vers B : `403 access.out-of-scope` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-012 — Créer un laboratoire et une équipe

**Couvre** : US-003.1 · RG-002  
**Type** : Auto (`US003_Laboratory_and_team_are_listed_by_type`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : une UFR

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un laboratoire sous l'UFR, une équipe sous le laboratoire, puis filtrer la liste par type | Les deux unités sont créées et renvoyées par le filtre |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-013 — Consulter l'historique d'une unité

**Couvre** : US-004.1 · RG-004 · `getOrganizationUnitHistory`  
**Type** : Auto (`US004_History_shows_rename_and_move`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : une unité renommée puis déplacée

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Lire son historique | Deux entrées avec date, auteur, avant/après et motif |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-014 — Refuser un circuit sans niveau de validation

**Couvre** : US-005.1 · RG-006 · POL-008 · `updateInstitutionSettings`  
**Type** : Auto (`US005_Settings_without_validator_level_are_refused`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Enregistrer un paramétrage sans niveau `validator` | `422 validation.failed` ; paramétrage inchangé |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-015 — Enregistrer un circuit à trois niveaux

**Couvre** : US-005.2, US-005.4 · RG-006  
**Type** : Auto (`US005_Three_level_circuit_is_stored_in_order`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : un département de l'établissement A

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Enregistrer « avis encadrant + validation département + validation bibliothèque » | Les trois niveaux sont relus dans l'ordre (application au document et figement : itération 03) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-016 — Refuser un domaine de courriel déjà déclaré

**Couvre** : US-005.3, US-005.5 · RG-006, RG-007  
**Type** : Auto (`US005_Email_domain_of_another_institution_is_refused`, `US005_Email_domains_are_changed_by_national_admins_only`, `Organization`)  
**Profil** : administrateur national (P-NAT), puis administrateur de l'établissement A (P-ADM-A) · **Préconditions** : domaine déclaré par l'établissement B

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Déclarer ce domaine ; puis deux déclarations simultanées d'un domaine libre | `409 organization.email-domain-taken` ; en simultané, une seule réussit |
| 2 | Avec P-ADM-A, modifier les domaines, puis la seule diffusion par défaut | Premier cas refusé (`403`), second accepté, domaines conservés |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-017 — Paramétrer un établissement à l'écran

**Couvre** : US-005.1, US-005.2 · RG-006, H7  
**Type** : Manuel  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : établissement A

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Ouvrir le paramétrage, ajouter puis réordonner des niveaux | L'ordre est lisible ; l'avis d'encadrant n'est possible qu'en premier |
| 2 | Choisir un téléchargement plus ouvert que la consultation et enregistrer | Le refus est affiché en français près du champ concerné |
| 3 | Supprimer tous les niveaux de validation et enregistrer | Le refus est affiché, la saisie est conservée |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-018 — Protéger les modifications concurrentes

**Couvre** : transverse · Guide A6 · `updateOrganizationUnit`, `updateInstitutionSettings`, `updateUser`  
**Type** : Auto (`Concurrent_update_is_refused`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : une ressource lue deux fois

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Modifier sans `If-Match`, puis avec un `ETag` périmé | `428 concurrency.precondition-required`, puis `412 concurrency.stale` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-019 — Désactiver une discipline

**Couvre** : US-016.1 · RG-009 · POL-006, POL-003 · `updateDiscipline`, `listDisciplines`  
**Type** : Auto (`US016_Inactive_discipline_is_not_offered`, `Organization`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : une discipline active

| # | Action | Résultat attendu |
|---|---|---|
| 1 | La désactiver, puis lire la liste publique | La discipline n'est plus proposée (conservation sur les documents et facettes : itérations 02 et 04) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-020 — Refuser un code de discipline existant

**Couvre** : US-016.2 · RG-009, H3 · `createDiscipline`  
**Type** : Auto (`US016_Duplicate_code_is_refused`, `Organization`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : un code existant

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer une discipline avec ce code, casse différente comprise | `409 discipline.duplicate-code` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-021 — Réserver les disciplines à l'administration nationale

**Couvre** : US-016 (complément) · POL-006  
**Type** : Auto (`US016_Institution_admin_cannot_edit_disciplines`, `Organization`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer puis modifier une discipline | `403 access.denied` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-022 — Maintenir la liste des disciplines

**Couvre** : US-016.1, US-016.2 · RG-009  
**Type** : Manuel  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un domaine puis une discipline sous ce domaine | La hiérarchie s'affiche |
| 2 | Créer une discipline avec un code existant | Message explicite, saisie conservée |
| 3 | Désactiver la discipline | Elle est marquée inactive |

**Statut** : À jouer · **Joué par / le** :

### Comptes et rôles

#### CT-01-023 — Créer le compte d'une responsable de bibliothèque

**Couvre** : US-006.1 · RG-015 à RG-019 · POL-004  
**Type** : Manuel  
**Profil** : administrateur de l'établissement A (P-ADM-A), puis P-LIB-A · **Préconditions** : établissement A

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un compte avec le rôle responsable de bibliothèque sur l'établissement A | Le compte apparaît dans la liste |
| 2 | Ouvrir la messagerie de recette | Courriel d'activation en français, avec un lien |
| 3 | Suivre le lien : mot de passe, puis enrôlement TOTP sur téléphone | L'enrôlement est imposé avant tout accès au back-office |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-024 — Créer un compte de gestion

**Couvre** : US-006.1 · POL-004 · `createUser` · `access.role-assigned.v1`  
**Type** : Auto (`US006_Management_account_is_created_with_activation_email`, `Access/UsersTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un compte `library-manager` ; recommencer avec le même courriel | `201`, courriel d'activation demandé ; puis `409 user.duplicate-email` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-025 — Limiter un validateur à son UFR

**Couvre** : US-006.2 · RG-016 · POL-004  
**Type** : Auto (`US006_Validator_scope_covers_the_ufr_and_its_descendants`, `Access/RolesTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : deux UFR

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Attribuer `validator` sur une UFR, puis contrôler la portée | Portée admise sur l'UFR et ses descendants, refusée ailleurs (filtrage des documents : itération 03) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-026 — Refuser un rôle non attribuable ou une portée extérieure

**Couvre** : US-006.3 · RG-017  
**Type** : Auto (`US006_Unassignable_role_or_foreign_scope_is_refused`, `Access/RolesTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Attribuer `institution-admin`, puis `validator` sur l'établissement B | `403 user.role-not-assignable`, puis `403 access.out-of-scope` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-027 — Interdire toute action sur son propre compte

**Couvre** : US-006.4 · RG-018  
**Type** : Auto (`US006_Own_roles_cannot_be_changed`, `Access/RolesTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | S'attribuer un rôle, révoquer le sien, suspendre son compte | `403 user.self-change-forbidden` à chaque fois |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-028 — Appliquer une révocation en une minute au plus

**Couvre** : US-007.1 · D4 · `revokeRole` · `access.role-revoked.v1`  
**Type** : Auto (`US007_Revocation_takes_effect_within_sixty_seconds`, `Security`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : un titulaire de rôle connecté, Valkey actif

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Révoquer son rôle, puis rejouer son appel | Accès refusé en 60 s au plus. En 01, prouvé avec `institution-admin` : aucune opération de l'itération n'est ouverte au validateur |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-029 — Refuser la connexion d'un compte suspendu

**Couvre** : US-007.2 · D3 · `updateUser`  
**Type** : Auto (`US007_Suspended_account_cannot_sign_in`, `Identity/IdentityProviderTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : compte de la portée

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Suspendre le compte, puis tenter une connexion Keycloak | Connexion refusée, sessions fermées, API refusée |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-030 — Conserver deux administrateurs nationaux

**Couvre** : US-007.3 · RG-027  
**Type** : Auto (`US007_Last_two_national_admins_are_protected`, `US007_A_never_connected_national_admin_does_not_count`, `US007_A_national_admin_counts_after_a_second_factor_sign_in`, `Access` ; `US007_A_pre_created_account_records_its_authentication`, `Access/ProfileTests`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : deux `national-admin` actifs

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Révoquer, suspendre ou borner l'un d'eux ; à trois, deux révocations simultanées | `409 user.last-national-admins` ; en simultané, il en reste deux |
| 2 | Avec deux administrateurs déjà connectés avec leur second facteur et un troisième connecté sans second facteur, révoquer l'un des deux premiers, puis le troisième | Premier cas refusé (`409`), second accepté : seuls comptent les comptes déjà connectés avec leur second facteur |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-031 — Révoquer un rôle et suspendre un compte à l'écran

**Couvre** : US-007.1, US-007.2 · RG-018 · POL-004  
**Type** : Manuel  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : P-LIB-A connecté dans un autre navigateur

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Révoquer un rôle de P-LIB-A | Une confirmation est demandée ; P-LIB-A reçoit un courriel |
| 2 | Suspendre le compte | Le statut change ; P-LIB-A perd l'accès en une minute au plus et ne peut plus se connecter |
| 3 | Ouvrir son propre compte | Aucune action de modification n'est proposée |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-032 — Exiger une date de fin pour un prestataire

**Couvre** : US-014.1 · RG-023 · `createUser`  
**Type** : Auto (`US014_Provider_without_end_date_is_refused`, `Access/UsersTests`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Créer un compte prestataire sans date de fin, puis sans entreprise | `422 validation.failed` avec le champ concerné |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-033 — Désactiver un prestataire à l'échéance

**Couvre** : US-014.2 · RG-023, D10  
**Type** : Auto (`US014_Expired_provider_account_is_disabled`, `Access/JobsTests`)  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : compte arrivé à échéance (horloge de test)

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Exécuter le traitement quotidien, puis tenter une connexion | Compte désactivé, connexion refusée (accès SFTP : itération 05) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-034 — Refuser la gestion à un prestataire

**Couvre** : US-014.3 · POL-004, POL-007  
**Type** : Auto (`US014_Provider_has_no_management_access`, `Security`)  
**Profil** : prestataire (P-PRE) · **Préconditions** : `acr=mfa`

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Appeler les opérations de gestion de l'itération | `403 access.denied` (liste des documents : 02 ; lots : 05) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-035 — Créer un compte prestataire

**Couvre** : US-014.1 · RG-023  
**Type** : Manuel  
**Profil** : administratrice nationale (P-NAT) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Choisir le rôle prestataire | Les champs entreprise et date de fin apparaissent, obligatoires |
| 2 | Enregistrer sans date, puis avec une date future | Refus sur le champ, puis création |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-036 — Confirmer des affectations

**Couvre** : US-015.1 · RG-025 · `confirmRoleAssignments`  
**Type** : Auto (`US015_Assignments_are_confirmed`, `Access/RolesTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : deux affectations de la portée

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Confirmer les deux | `200`, `confirmed = 2`, date de confirmation enregistrée (revue automatique : itération 06) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-037 — Confirmer tout ou rien

**Couvre** : US-015 (complément) · RG-018, RG-025  
**Type** : Auto (`US015_Confirmation_is_all_or_nothing`, `Access/RolesTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : une affectation de A, une de B, une personnelle

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Confirmer un lot qui contient une affectation hors portée ou personnelle | `403` ; aucune n'est confirmée |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

### Connexion et inscription

#### CT-01-038 — S'inscrire avec un courriel institutionnel

**Couvre** : US-008.1 · RG-020, RG-035, H1 · `getMyProfile`  
**Type** : Auto (`US008_Institutional_email_gives_a_student_affiliation`, `Access/ProfileTests`)  
**Profil** : étudiante (P-ETU) · **Préconditions** : domaine déclaré par A, courriel vérifié

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Première connexion | Rôles `reader` et `depositor`, affiliation `student` à A jusqu'au 31 octobre |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-039 — S'inscrire avec un courriel non institutionnel

**Couvre** : US-008.2 · RG-035  
**Type** : Auto (`US008_Other_email_gives_no_affiliation`, `Access/ProfileTests`)  
**Profil** : chercheur (P-CHE) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Première connexion, puis lire le profil | Aucune affiliation |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-040 — Refuser un mot de passe faible

**Couvre** : US-008.3 · RG-020  
**Type** : Auto (`US008_registration_refuses_an_8_character_password_and_shows_the_rule`, `US008_registration_refuses_a_blacklisted_password_whatever_its_case`, `US008_registration_refuses_the_email_as_password`, `Identity/AccountSecurityTests`)  
**Profil** : visiteur · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Choisir 8 caractères, puis un mot de passe de la liste interdite | Refus avec la règle affichée |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-041 — S'inscrire depuis le portail

**Couvre** : US-008.1, US-008.2, US-008.3 · RG-020, RG-035  
**Type** : Manuel  
**Profil** : visiteur · **Préconditions** : deux adresses de messagerie de recette, dont une d'un domaine déclaré

| # | Action | Résultat attendu |
|---|---|---|
| 1 | « Créer un compte », saisir nom et courriel, puis suivre le lien reçu par courriel | Le choix du mot de passe est demandé après la vérification du courriel |
| 2 | Choisir un mot de passe de 8 caractères | Refus ; la règle est affichée en français |
| 3 | Choisir un mot de passe conforme, ouvrir « Mon compte » | L'affiliation étudiante et son échéance sont visibles |
| 4 | Recommencer avec l'autre adresse | Aucune affiliation ; il est proposé d'en demander une |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-042 — Imposer le second facteur à un rôle sensible

**Couvre** : US-009.1 · RG-019, D1  
**Type** : Auto (`US009_validator_without_second_factor_must_enrol_totp_before_getting_mfa`, `US009_enrolled_account_must_give_its_otp_to_get_mfa`, `Identity/StepUpTests`)  
**Profil** : validateur (P-VAL-A) · **Préconditions** : aucun second facteur

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Demander `acr_values=mfa` | Enrôlement TOTP imposé, puis `acr=mfa`, conservé au rafraîchissement |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-043 — Enrôler un second facteur sur téléphone

**Couvre** : US-009.1 · RG-019  
**Type** : Manuel  
**Profil** : validateur (P-VAL-A) · **Préconditions** : application TOTP sur un téléphone

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Se connecter au back-office | L'enrôlement est demandé avant tout écran |
| 2 | Scanner le code, saisir un code erroné puis le bon | Message clair, puis accès |
| 3 | Se déconnecter et se reconnecter | Mot de passe, puis code demandés |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-044 — Bloquer après cinq échecs

**Couvre** : US-009.2 · RG-022, D9  
**Type** : Auto (`US009_account_is_locked_after_five_failures_and_the_event_is_recorded`, `US009_lockout_starts_at_five_failures_and_lasts_from_1_to_15_minutes`, `Identity/AccountSecurityTests`)  
**Profil** : utilisateur · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Saisir cinq mots de passe erronés, puis le bon | Connexion refusée temporairement ; événements enregistrés |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-045 — Ne pas exiger de second facteur d'un lecteur

**Couvre** : US-009.3 · RG-019  
**Type** : Auto (`US009_reader_is_not_asked_for_a_second_factor`, `Identity/StepUpTests`)  
**Profil** : lecteur · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Se connecter sans `acr_values` | Aucun code demandé ; `acr` différent de `mfa` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-046 — Garder un message neutre à la réinitialisation

**Couvre** : US-010.1 · RG-021  
**Type** : Auto (`US010_reset_request_shows_the_same_message_for_known_and_unknown_email`, `Identity/AccountSecurityTests`)  
**Profil** : visiteur · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Demander une réinitialisation pour un courriel connu, puis inconnu | Même message |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-047 — Refuser un lien de réinitialisation déjà utilisé

**Couvre** : US-010.2 · RG-021  
**Type** : Auto (`US010_reset_link_lasts_30_minutes_and_works_only_once`, `Identity/AccountSecurityTests`)  
**Profil** : utilisateur · **Préconditions** : lien reçu

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Utiliser le lien deux fois | Second usage refusé |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-048 — Réinitialiser son mot de passe, lien expiré compris

**Couvre** : US-010.1, US-010.2 · RG-021  
**Type** : Manuel  
**Profil** : utilisateur · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | « Mot de passe oublié », suivre le lien reçu, changer le mot de passe | Connexion possible avec le nouveau mot de passe |
| 2 | Demander un nouveau lien et attendre plus de 30 minutes avant de l'ouvrir | Lien refusé, message clair |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-049 — Conserver le second facteur à la réinitialisation du mot de passe

**Couvre** : US-010 (complément) · RG-019, RG-021  
**Type** : Auto (`US010_password_reset_never_replaces_an_enrolled_second_factor`, `Identity/AccountSecurityTests`)  
**Profil** : validateur (P-VAL-A) · **Préconditions** : second facteur enrôlé, lien reçu

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Suivre le lien, changer le mot de passe, puis demander `acr_values=mfa` | Aucun enrôlement proposé ; le code du facteur d'origine reste exigé |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-050 — Remplacer un second facteur perdu

**Couvre** : US-009.1 · RG-019, RG-021 · Sécurité §11  
**Type** : Manuel  
**Profil** : administrateur technique, puis P-VAL-A · **Préconditions** : P-VAL-A a un second facteur enrôlé ; accès à la console Keycloak

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Suivre la procédure de `recette.md` : vérifier l'identité, puis retirer le facteur dans la console Keycloak | Le facteur n'apparaît plus sur le compte |
| 2 | Se connecter au back-office avec P-VAL-A | L'enrôlement d'un nouveau second facteur est imposé avant tout écran |

**Statut** : À jouer · **Joué par / le** :

### Affiliations et profil

#### CT-01-051 — Demander une affiliation

**Couvre** : US-011.1 · RG-036 · POL-034 · `requestAffiliation` · `access.affiliation-requested.v1`  
**Type** : Auto (`US011_Request_is_pending_and_admins_are_notified`, `Access/AffiliationTests`)  
**Profil** : chercheur (P-CHE) · **Préconditions** : aucune affiliation

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Demander une affiliation `researcher` à A | `201`, demande en attente ; administrateurs de A notifiés |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-052 — Refuser une seconde demande en attente

**Couvre** : US-011.2 · RG-036  
**Type** : Auto (`US011_Second_pending_request_is_refused`, `Access/AffiliationTests`)  
**Profil** : chercheur (P-CHE) · **Préconditions** : demande en attente

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Déposer une seconde demande, puis deux simultanées à B | `409 affiliation.request-pending` ; en simultané, une seule réussit |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-053 — Approuver une demande

**Couvre** : US-012.1 · RG-036 · POL-007 · `decideAffiliationRequest`  
**Type** : Auto (`US012_Approval_grants_the_affiliation`, `Access/AffiliationTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : demande en attente

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Approuver avec une date de fin | Affiliation active, demandeur notifié (accès aux contenus : itération 03) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-054 — Exiger une date de fin valable

**Couvre** : US-012.2 · RG-036  
**Type** : Auto (`US012_Approval_requires_a_valid_end_date`, `Access/AffiliationTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : demande en attente

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Approuver sans date, avec une date passée, puis à plus de 5 ans | `422 validation.failed` ; demande toujours en attente |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-055 — Exiger un motif de refus

**Couvre** : US-012.3 · RG-036 · `access.affiliation-request-decided.v1`  
**Type** : Auto (`US012_Rejection_requires_a_reason`, `Access/AffiliationTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : demande en attente

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Refuser sans motif, puis avec motif | `422`, puis refus enregistré ; courriel avec le motif |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-056 — Refuser le traitement d'une demande d'un autre établissement

**Couvre** : US-012 (complément) · POL-007  
**Type** : Auto (`US012_Request_of_another_institution_is_out_of_scope`, `Access/AffiliationTests`)  
**Profil** : administrateur de l'établissement B (P-ADM-B) · **Préconditions** : demande adressée à A

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Décider de cette demande ; lister les demandes | `403 access.out-of-scope` ; demande absente de la liste |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-057 — Modifier et révoquer une affiliation

**Couvre** : US-012 (complément) · RG-035, RG-038 · POL-007 · `updateAffiliation`  
**Type** : Auto (`US012_Affiliation_is_updated_and_revoked`, `Access/AffiliationTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : affiliation automatique

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Modifier le statut, révoquer, puis reconnecter le titulaire | Statut conservé ; affiliation révoquée non recréée |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-058 — Prévenir avant l'échéance d'une affiliation

**Couvre** : US-012 (complément) · RG-038, D10  
**Type** : Auto (`US012_Expiry_notice_is_sent_once`, `Access/JobsTests`)  
**Profil** : système · **Préconditions** : affiliation à 30 jours de l'échéance (horloge de test)

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Exécuter deux fois le traitement quotidien | Un seul préavis ; à l'échéance, affiliation inactive |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-059 — Protéger le numéro d'étudiant

**Couvre** : US-011 (complément) · RG-039, D8  
**Type** : Auto (`US011_Student_number_is_restricted_and_encrypted`, `Access/AffiliationTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) et administratrice nationale (P-NAT) · **Préconditions** : demande avec numéro

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Lire la demande avec chaque profil, puis la base | Visible du seul administrateur de A ; illisible en base ; effacé 30 jours après la décision |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-060 — Parcours complet d'une demande d'affiliation

**Couvre** : US-011.1, US-011.2, US-012.1, US-012.3 · RG-036, RG-250, RG-251  
**Type** : Manuel  
**Profil** : chercheur (P-CHE) et administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Demander une affiliation depuis « Mon compte » | Demande affichée « en attente » ; courriel reçu par l'administrateur de A |
| 2 | Tenter une seconde demande pour le même établissement | Refus avec un message clair |
| 3 | Refuser avec un motif depuis le back-office | Le demandeur reçoit le motif par courriel et le voit dans « Mon compte » |
| 4 | Déposer une nouvelle demande, l'approuver avec une date de fin | Courriel reçu ; affiliation et échéance affichées |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-061 — Lire son profil

**Couvre** : US-013.1 · POL-034 · `getMyProfile`  
**Type** : Auto (`US013_Profile_shows_roles_affiliations_and_requests`, `Access/ProfileTests`)  
**Profil** : utilisateur · **Préconditions** : rôles, affiliation, demande

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Lire le profil | Rôles avec portée, affiliations avec date de fin, demandes |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-062 — Utiliser « Mon compte »

**Couvre** : US-013.1, US-013.2, US-009.3 · RG-019, RG-252  
**Type** : Manuel  
**Profil** : utilisateur · **Préconditions** : rôles, affiliation, demande

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Ouvrir « Mon compte » | Rôles avec portée, affiliations avec échéance et demandes sont lisibles |
| 2 | Ouvrir les préférences de courriel | Seuls les courriels facultatifs sont réglables ; la mention des notifications obligatoires est présente |
| 3 | Avec un compte lecteur sans second facteur, suivre le lien d'activation de la double authentification | L'enrôlement TOTP est proposé, sans être imposé ; on peut y renoncer et revenir au portail |

**Statut** : À jouer · **Joué par / le** :

### Sécurité, traçabilité et ergonomie

#### CT-01-063 — Refuser chaque politique aux rôles non autorisés

**Couvre** : transverse · POL-001 à POL-008, POL-034 · Sécurité §6  
**Type** : Auto (`Each_policy_refuses_unauthorised_roles`, `Security`)  
**Profil** : tous les rôles · **Préconditions** : `acr=mfa`

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Appliquer chaque politique à chaque rôle | Autorisé selon Sécurité §6, sinon `403 access.denied` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-064 — Refuser un rôle sensible sans second facteur

**Couvre** : US-009 (complément) · RG-019, D2 · critère 4 du plan  
**Type** : Auto (`US009_Sensitive_role_without_mfa_is_refused`, `Security`)  
**Profil** : rôles sensibles · **Préconditions** : jeton sans `acr=mfa`

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Appeler directement l'API | `403 auth.mfa-required` ; les droits de déposant restent utilisables |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-065 — Refuser un appel sans jeton

**Couvre** : transverse · Guide A7  
**Type** : Auto (`Anonymous_call_is_refused_as_problem_json`, `Security`)  
**Profil** : anonyme · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Appeler une opération protégée | `401 auth.required` en problem+json |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-066 — Ignorer un rôle présent dans le jeton seul

**Couvre** : transverse · Sécurité §8, D3  
**Type** : Auto (`Token_role_without_assignment_is_ignored`, `Security`)  
**Profil** : utilisateur · **Préconditions** : rôle dans le jeton, aucune affectation en base

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Appeler une opération protégée par ce rôle | `403 access.denied` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-067 — Tracer les écritures et les refus

**Couvre** : transverse · D5 · Sécurité §10  
**Type** : Auto (`Successful_command_leaves_one_complete_entry`, `Refused_or_failed_command_leaves_one_entry_and_no_success`, `Audit/AuditTrailTests` ; `Insufficient_role_on_a_write_leaves_one_denied_entry`, `Missing_second_factor_on_a_write_is_traced_with_the_resource_of_the_route`, `Audit/EndpointDenialAuditTests`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Réussir une écriture, puis en tenter une refusée | Une entrée `success` complète, une entrée `denied` |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-068 — Interdire la modification du journal

**Couvre** : transverse · D5 · Sécurité §10  
**Type** : Auto (`Update_delete_and_truncate_are_refused_even_for_a_superuser_in_replica_mode`, `Audit/AuditTrailTests`)  
**Profil** : propriétaire de la base · **Préconditions** : une entrée

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Exécuter `UPDATE` puis `DELETE` | Refus de PostgreSQL |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-069 — Ne pas envoyer deux fois un courriel

**Couvre** : transverse · RG-250 · catalogue §5  
**Type** : Auto (`Replayed_message_sends_one_email`, `Notification`)  
**Profil** : système · **Préconditions** : message déjà traité

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Rejouer le message | Un seul courriel |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-070 — Ne pas exposer de donnée personnelle

**Couvre** : transverse · critère 8 du plan  
**Type** : Auto (`No_personal_data_in_events_or_logs`, `Notification`)  
**Profil** : système · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Examiner événements et journaux d'un parcours complet | Ni nom, ni courriel, ni numéro d'étudiant |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-071 — Utiliser les écrans aux trois tailles

**Couvre** : transverse · QUA-001  
**Type** : Manuel  
**Profil** : administrateur de l'établissement A (P-ADM-A) et utilisateur du portail · **Préconditions** : —

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Afficher les écrans Référentiel, Utilisateurs et « Mon compte » à 360, 768 et 1920 px | Aucune perte de contenu ni défilement horizontal de la page |
| 2 | Parcourir un formulaire au clavier seul | Ordre logique, focus visible, erreurs annoncées près du champ |
| 3 | Contrôler les contrastes avec un outil de navigateur | Au moins 4,5:1 pour le texte (non contrôlé par axe sous jsdom, D11) |

**Statut** : À jouer · **Joué par / le** :

#### CT-01-072 — Protéger le compte d'un administrateur d'établissement

**Couvre** : US-007 (complément) · RG-018 · POL-004  
**Type** : Auto (`US007_An_institution_admin_account_is_managed_by_national_admins_only`, `RG018_An_institution_admin_does_not_lift_a_national_decision`, `RG018_A_stop_reserved_to_national_administrators_is_exposed_and_audited`, `Access`)  
**Profil** : administrateur de l'établissement A (P-ADM-A) · **Préconditions** : un second `institution-admin` dans l'établissement A

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Suspendre, désactiver ou borner le compte du second administrateur | `403 user.role-not-assignable`, refus au journal d'audit |
| 2 | Refaire l'action en administratrice nationale | Acceptée |
| 3 | Avec P-ADM-A, renommer ce second administrateur, puis un administrateur national | `403` dans les deux cas |
| 4 | Avec P-ADM-A, réactiver un compte de sa portée suspendu par un administrateur national, puis un compte suspendu par P-ADM-A | `403 access.denied`, puis acceptée |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-073 — Encadrer la gestion d'un prestataire et des dates de fin de compte

**Couvre** : US-014 (complément) · RG-018, RG-023 · POL-004  
**Type** : Auto (`US014_An_institution_admin_may_only_suspend_a_provider`, `RG018_Only_a_national_admin_removes_an_account_end_date`, `RG018_A_national_end_date_is_a_ceiling_for_institution_admins`, `RG023_A_provider_keeps_its_end_date_and_company_under_concurrency`, `Access`)  
**Profil** : administrateur de l'établissement A (P-ADM-A), puis administrateur national (P-NAT) · **Préconditions** : un prestataire (P-PRE) dans l'établissement A ; un compte de A avec une date de fin

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Avec P-ADM-A, suspendre le prestataire, puis le réactiver, puis le désactiver | Suspension acceptée ; réactivation et désactivation refusées (`403`) |
| 2 | Retirer la date de fin du compte de A avec P-ADM-A, puis avec P-NAT | `403`, puis acceptée |
| 3 | Avec P-NAT, retirer la date de fin du prestataire, dont le rôle est en cours | `422` |
| 4 | Avec P-NAT, fixer une date sur un compte ordinaire de A ; avec P-ADM-A, l'avancer, revenir à la date initiale, puis la dépasser d'un jour | Deux premières actions acceptées, dernière refusée (`403 access.denied`) |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-074 — Encadrer sa propre affiliation et la date de fin avancée

**Couvre** : US-008, US-012 (compléments) · RG-035 · POL-007  
**Type** : Auto (`RG035_Nobody_decides_or_changes_their_own_affiliation`, `RG035_An_end_date_brought_forward_is_not_renewed`, `RG035_A_sign_in_does_not_overwrite_an_end_date_being_brought_forward`, `Access`)  
**Profil** : administrateur de l'établissement A (P-ADM-A), puis étudiante (P-ETU) · **Préconditions** : une demande et une affiliation de P-ADM-A dans A ; affiliation automatique de P-ETU

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Avec P-ADM-A, approuver sa propre demande, puis modifier sa propre affiliation | `403 user.self-change-forbidden` dans les deux cas, refus au journal d'audit |
| 2 | Avancer la date de fin de l'affiliation de P-ETU, puis se connecter avec P-ETU | La date avancée est conservée |
| 3 | Fixer une date plus tardive, puis se reconnecter avec P-ETU | Le renouvellement automatique reprend |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-075 — Prévenir un prestataire avant la fin de son compte

**Couvre** : US-014 (complément) · RG-023, RG-250, RG-252  
**Type** : Auto (`US014_Provider_expiry_notice_is_sent_once`, `A_suspended_provider_is_noticed_like_an_active_one`, `Access/JobsTests` ; `Provider_is_told_that_the_account_expires`, `Notification`)  
**Profil** : système · **Préconditions** : compte prestataire à 30 jours de sa date de fin (horloge de test)

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Exécuter deux fois le traitement quotidien | Un seul courriel au titulaire, avec la date de fin |
| 2 | Repousser la date de fin, puis atteindre les 30 jours précédant la nouvelle date | Un nouveau courriel |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-076 — Purger l'historique d'envoi

**Couvre** : transverse · DAT §7  
**Type** : Auto (`Sending_history_is_purged_after_six_months`, `Notification`)  
**Profil** : système · **Préconditions** : envois de plus et de moins de 6 mois (horloge de test)

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Exécuter le traitement quotidien | Seuls les envois de plus de 6 mois sont effacés |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-077 — Mettre fin à la qualité de prestataire

**Couvre** : US-014.4 · RG-023, RG-018 · POL-004  
**Type** : Auto (`US014_Removing_the_end_date_ends_the_provider_status`, `Access`)  
**Profil** : administrateur de l'établissement A (P-ADM-A), puis administrateur national (P-NAT) · **Préconditions** : compte affilié à l'établissement A, dont le rôle prestataire est échu, avec une date de fin de compte à venir (horloge de test)

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Avec P-ADM-A, retirer la date de fin du compte | `403` |
| 2 | Avec P-NAT, retirer la date de fin du compte | Acceptée, tracée au journal d'audit |
| 3 | Exécuter le traitement quotidien au-delà de l'ancienne date de fin | Ni préavis, ni désactivation |
| 4 | Réattribuer le rôle prestataire sans date de fin de compte | Refusée : le compte redevient soumis à RG-023 |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

#### CT-01-078 — Annoncer un rôle échu avec sa date de fin

**Couvre** : US-007 (complément) · RG-250, RG-252  
**Type** : Auto (`Expired_role_email_gives_the_end_date`, `Notification`)  
**Profil** : système · **Préconditions** : une affectation échue la veille ; une autre échue depuis longtemps sur un compte désactivé

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Exécuter deux fois le traitement quotidien | Un seul courriel par affectation ; chacun indique le rôle, l'unité et la date de fin |

**Statut** : OK · **Joué par / le** : CI du commit `d5f9aaf`, 2026-12-30

## Campagne

À remplir en Task 19 : une ligne par CT joué.

| CT | Statut | Anomalie | Commentaire |
|---|---|---|---|

## Anomalies

| ANO | CT | Gravité | Description | Statut |
|---|---|---|---|---|

## Synthèse et réserves

**Campagne suspendue le 2026-12-30** : cas automatiques constatés, cas manuels reportés faute de machine de recette.

| Cas | Nombre | OK | KO | À jouer |
|---|---|---|---|---|
| Automatiques | 64 | 64 | 0 | 0 |
| Manuels | 14 | 0 | 0 | 14 |

Cas automatiques : CI du commit `d5f9aaf` déclarée verte par l'utilisateur le 2026-12-30 (journaux non consultés par l'assistant) ; l'existence de chaque test cité a été vérifiée dans le code, aucun n'est ignoré.

**Décision (utilisateur, 2026-12-30)** : itération close avec réserves (RES-01-1 à 5, note de réalisation, « Decision de sortie »). Les retours de recette seront traités dans une branche spécifique ; les anomalies `ANO-01-xxx` se consignent ici.
