# Matrice de traçabilité de la recette

> Tenue à jour à chaque itération · créée le 2026-12-25 (itération 01), avec l'aide de l'IA, à relire.
> Une ligne par critère d'acceptation. **Complet** : entièrement prouvable dans l'itération. **Partiel** : le reste est rattaché à une itération. **Reporté** : hors périmètre de l'itération. Statut de recette mis à jour à la campagne.

## Itération 01

| Critère | Énoncé (abrégé) | Priorité | CT | Couverture | Statut de recette |
|---|---|---|---|---|---|
| US-001.1 | L'établissement est créé, actif, visible dans le référentiel et dans la navigation publique dès qu'il a un… | Must | CT-01-001, CT-01-002 | Partiel — prouvé : présence dans `listPublicOrganizations` ; reste : navigation publique dès un document publié (itération 04) | À jouer |
| US-001.2 | La création est refusée (`409`) | Must | CT-01-003 | Complet | À jouer |
| US-001.3 | L'accès est refusé (`403`) | Must | CT-01-004 | Complet | À jouer |
| US-002.1 | L'arbre affiche Établissement > UFR > Département | Must | CT-01-001, CT-01-005, CT-01-010 | Complet | À jouer |
| US-002.2 | La création est refusée (`organization.invalid-parent-type`) | Must | CT-01-006 | Complet | À jouer |
| US-002.3 | L'accès est refusé (`access.out-of-scope`) | Must | CT-01-007 | Complet | À jouer |
| US-002.4 | L'action est refusée tant que ses enfants sont actifs (RG-005) | Must | CT-01-008, CT-01-010 | Complet | À jouer |
| US-002.5 | Le nouveau nom est affiché | Must | CT-01-009 | Partiel — prouvé : nom à jour dans le référentiel ; reste : nom affiché sur un document rattaché (itération 02) | À jouer |
| US-003.1 | Ils sont proposés dans le champ « laboratoire » des thèses de l'établissement | Should | CT-01-012 | Partiel — prouvé : création et liste filtrée par type ; reste : proposition dans les thèses (itération 02) | À jouer |
| US-004.1 | Il voit deux entrées avec date, auteur, avant/après et motif | Could | CT-01-013 | Complet | À jouer |
| US-005.1 | L'enregistrement est refusé (`422`) | Must | CT-01-014, CT-01-017 | Complet | À jouer |
| US-005.2 | Il suit ces trois niveaux dans l'ordre | Must | CT-01-015, CT-01-017 | Partiel — prouvé : paramétrage enregistré ; reste : circuit appliqué au document (itération 03) | À jouer |
| US-005.3 | L'enregistrement est refusé (RG-007) | Must | CT-01-016 | Complet | À jouer |
| US-005.4 | Le document conserve le circuit en vigueur à sa soumission | Must | CT-01-015 | Partiel — prouvé : paramétrage enregistré seulement ; reste : circuit figé à la soumission (itération 03) | À jouer |
| US-005.5 | L'action est refusée ; les domaines sont conservés (RG-006) | Must | CT-01-016 | Complet | À jouer |
| US-006.1 | Mariam reçoit un courriel d'activation et, à sa première connexion, doit enrôler un second facteur | Must | CT-01-001, CT-01-023, CT-01-024 | Complet | À jouer |
| US-006.2 | Le validateur ne voit que les documents de cette UFR et de ses descendants | Must | CT-01-025 | Partiel — prouvé : garde et filtre de portée ; reste : documents visibles limités à l'UFR (itération 03) | À jouer |
| US-006.3 | L'action est refusée (`user.role-not-assignable` / `access.out-of-scope`) | Must | CT-01-026 | Complet | À jouer |
| US-006.4 | L'action est refusée | Must | CT-01-027 | Complet | À jouer |
| US-007.1 | L'accès est refusé dans la minute qui suit (cache ≤ 60 s) | Must | CT-01-028, CT-01-031 | Partiel — prouvé : révocation effective sur un autre rôle ; reste : file de validation (itération 03) | À jouer |
| US-007.2 | La connexion est refusée | Must | CT-01-029, CT-01-031 | Complet | À jouer |
| US-007.3 | L'action est refusée (RG-027) | Must | CT-01-030 | Complet | À jouer |
| US-008.1 | Son compte a les rôles `reader` et `depositor` et une affiliation `student` à l'UAO (RG-035) | Should | CT-01-038, CT-01-041 | Complet | À jouer |
| US-008.2 | Le compte n'a aucune affiliation et le profil propose de demander une affiliation | Should | CT-01-039, CT-01-041 | Complet | À jouer |
| US-008.3 | L'inscription est refusée avec la règle affichée | Should | CT-01-040, CT-01-041 | Complet | À jouer |
| US-009.1 | L'enrôlement TOTP lui est imposé avant tout accès au back-office | Must | CT-01-042, CT-01-043, CT-01-050 | Complet | À jouer |
| US-009.2 | Le compte est temporairement bloqué et l'événement est journalisé | Must | CT-01-044 | Complet | À jouer |
| US-009.3 | Aucun second facteur n'est exigé (proposé en option) | Must | CT-01-045, CT-01-062 | Complet | À jouer |
| US-010.1 | Le même message neutre est affiché qu'avec un courriel connu | Must | CT-01-046, CT-01-048 | Complet | À jouer |
| US-010.2 | Il est refusé | Must | CT-01-047, CT-01-048 | Complet | À jouer |
| US-011.1 | La demande est en attente et les administrateurs de l'UAO sont notifiés | Must | CT-01-051, CT-01-060 | Complet | À jouer |
| US-011.2 | Elle est refusée (`409`) | Must | CT-01-052, CT-01-060 | Complet | À jouer |
| US-012.1 | L'utilisateur obtient l'accès aux contenus `institution` de l'UAO et en est notifié | Must | CT-01-053, CT-01-060 | Partiel — prouvé : affiliation active et notification ; reste : accès aux contenus `institution` (itération 03) | À jouer |
| US-012.2 | Elle est refusée (`422`) | Must | CT-01-054 | Complet | À jouer |
| US-012.3 | Il est refusé ; avec motif, l'utilisateur est notifié du motif | Must | CT-01-055, CT-01-060 | Complet | À jouer |
| US-013.1 | Il voit ses rôles avec portée, ses affiliations avec date de fin et ses demandes | Must | CT-01-061, CT-01-062 | Complet | À jouer |
| US-013.2 | L'option n'est pas proposée | Must | CT-01-062 | Complet | À jouer |
| US-014.1 | Il est refusé (`422`) | Must | CT-01-032, CT-01-035 | Complet | À jouer |
| US-014.2 | La connexion est refusée et l'accès SFTP est désactivé | Must | CT-01-033 | Partiel — prouvé : connexion refusée à échéance ; reste : accès SFTP désactivé (itération 05) | À jouer |
| US-014.3 | L'accès est refusé : il ne voit que ses lots (POL-043) | Must | CT-01-034 | Partiel — prouvé : refus des opérations de gestion ; reste : liste des documents, puis lots visibles (itération 02, 05) | À jouer |
| US-014.4 | Le compte n'est plus prestataire et n'est plus désactivé à cette date | Must | CT-01-077 | Complet | À jouer |
| US-015.1 | Chaque administrateur d'établissement reçoit la liste de ses affectations à confirmer | Should | CT-01-036 | Partiel — prouvé : confirmation manuelle ; reste : lancement automatique de la revue (itération 06) | À jouer |
| US-015.2 | Elle est suspendue et son titulaire est notifié | Should | — | Reporté — suspension des affectations non confirmées (itération 06) | Sans objet en 01 |
| US-015.3 | Il est suspendu (RG-024) | Should | — | Reporté — suspension après 90 jours (itération 06) | Sans objet en 01 |
| US-016.1 | Elle n'est plus proposée à la saisie mais reste affichée sur ces documents et dans les facettes | Must | CT-01-019, CT-01-022 | Partiel — prouvé : absente de la saisie ; reste : conservation sur les documents et facettes (itération 02, 04) | À jouer |
| US-016.2 | La création est refusée | Must | CT-01-020, CT-01-022 | Complet | À jouer |

### Cas sans critère d'acceptation direct

Refus par rôle, par portée ou sans MFA, règles de gestion complémentaires et exigences transverses.

| CT | Titre | Références |
|---|---|---|
| CT-01-011 | Refuser un déplacement impossible | RG-004, H5 · POL-002 |
| CT-01-018 | Protéger les modifications concurrentes | Guide A6 · `updateOrganizationUnit`, `updateInstitutionSettings`, `updateUser` |
| CT-01-021 | Réserver les disciplines à l'administration nationale | POL-006 |
| CT-01-037 | Confirmer tout ou rien | RG-018, RG-025 |
| CT-01-049 | Conserver le second facteur à la réinitialisation du mot de passe | RG-019, RG-021 |
| CT-01-056 | Refuser le traitement d'une demande d'un autre établissement | POL-007 |
| CT-01-057 | Modifier et révoquer une affiliation | RG-035, RG-038 · POL-007 · `updateAffiliation` |
| CT-01-058 | Prévenir avant l'échéance d'une affiliation | RG-038, D10 |
| CT-01-059 | Protéger le numéro d'étudiant | RG-039, D8 |
| CT-01-063 | Refuser chaque politique aux rôles non autorisés | POL-001 à POL-008, POL-034 · Sécurité §6 |
| CT-01-064 | Refuser un rôle sensible sans second facteur | RG-019, D2 · critère 4 du plan |
| CT-01-065 | Refuser un appel sans jeton | Guide A7 |
| CT-01-066 | Ignorer un rôle présent dans le jeton seul | Sécurité §8, D3 |
| CT-01-067 | Tracer les écritures et les refus | D5 · Sécurité §10 |
| CT-01-068 | Interdire la modification du journal | D5 · Sécurité §10 |
| CT-01-069 | Ne pas envoyer deux fois un courriel | RG-250 · catalogue §5 |
| CT-01-070 | Ne pas exposer de donnée personnelle | critère 8 du plan |
| CT-01-071 | Utiliser les écrans aux trois tailles | QUA-001 |
| CT-01-072 | Protéger le compte d'un administrateur d'établissement | RG-018 |
| CT-01-073 | Encadrer la gestion d'un prestataire et des dates de fin de compte | RG-018, RG-023 |
| CT-01-074 | Encadrer sa propre affiliation et la date de fin avancée | RG-035 |
| CT-01-075 | Prévenir un prestataire avant la fin de son compte | RG-023, RG-252 |
| CT-01-076 | Purger l'historique d'envoi | DAT §7 |
| CT-01-078 | Annoncer un rôle échu avec sa date de fin | RG-250, RG-252 |

### Scénarios de recette du cahier des besoins

| REC | CT | Statut |
|---|---|---|
| REC-001 | CT-01-001 | À jouer |
