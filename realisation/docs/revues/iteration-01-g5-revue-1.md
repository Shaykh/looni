# Iteration 01 - Groupe 5 (taches 14 a 16) - Revue 1

- **Base** : `fe54530` (travail non commité : `git diff fe54530` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-29. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (0 bloquant, 5 majeurs, 6 mineurs)

## Synthèse

Les étapes des tâches 14 à 16 sont réalisées. Je n'ai trouvé ni fuite de jeton, ni redirection ouverte, ni boucle de connexion. Les droits proposés suivent les règles de l'API, sauf deux écarts (REV-01-049 et REV-01-053).

**Points majeurs**

1. Dans le back-office, un simple rafraîchissement en arrière-plan qui échoue ferme le dialogue ou le formulaire ouvert : la saisie est perdue sans avertissement.
2. Un compte existant ne peut pas devenir prestataire depuis l'écran : le rôle est proposé, mais l'entreprise exigée n'est saisissable nulle part.
3. Après le traitement de la dernière demande d'une page, l'écran affiche « Aucune demande » alors qu'il en reste.
4. Le portail a des textes sous le contraste minimal, dont la mention des notifications obligatoires et les erreurs de formulaire.
5. Les tests du back-office laissent passer 17 mutations sur 18, dont les jetons écrits dans `localStorage` et PKCE désactivé.

Chaque constat indique s'il est **démontré** (sonde exécutée) ou **par lecture**.

**Contrôles rejoués par le relecteur** (Windows, `npx pnpm@10`)

| Commande | Résultat |
|---|---|
| `pnpm install --frozen-lockfile`, `lint`, `format:check`, `typecheck`, `build` | code 0 |
| `pnpm test` | 129 réussis sur 129 (back-office 56, portail 69, `ui` 2, `api-client` 2) |
| `pnpm gen:api` | code 0, `schema.d.ts` inchangé |
| `pnpm audit` ; licences npm | aucune vulnérabilité connue ; 385 paquets, aucune licence non autorisée |
| `dotnet build Pnmt.sln -c Release` | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` | code 0 |
| `dotnet test … --filter "Category!=Integration"` | 619 réussis sur 619 |
| `npx @redocly/cli lint` | valide, 27 avertissements ; contrat inchangé depuis la base |

**Sondes du relecteur**, faites dans une copie supprimée ensuite :

| Sonde | Résultat observé | Point |
|---|---|---|
| Dialogue et paramétrage en cours de saisie, relecture en arrière-plan en 503 | Formulaire démonté, saisie perdue | REV-01-048 |
| Attribution du rôle prestataire à un compte sans entreprise | 422 « Entreprise obligatoire », aucun champ ni bouton pour la saisir | REV-01-049 |
| 21 demandes, traitement de la seule demande de la page 2 | « Aucune demande. », sans pagination | REV-01-050 |
| Portail dans Edge sans interface à 320 et 360 px, axe avec contrastes | Aucun débordement ; contrastes de 3,28 et 3,32 | REV-01-051 |
| 18 mutations du back-office | 1 détectée, 17 non détectées | REV-01-052 |
| Déplacement d'une unité par un `institution-admin` | Un autre établissement est proposé comme parent | REV-01-053 |
| Envoi d'une demande du portail après refus du rafraîchissement | Formulaire remplacé par la page déconnectée | REV-01-054 |
| Scénario de bout en bout du portail (Keycloak et API simulés) | 47 contrôles sur 47 | Sans remarque |
| Déconnexion du portail au moment où un rafraîchissement est dû | Cookies bien effacés, session vide | Sans remarque |

**Non vérifié** : Keycloak et API réels (enrôlement TOTP, inscription, page de confirmation de déconnexion), image Docker et rendu du gabarit nginx, tests d'intégration du backend, CI, gitleaks, lecteur d'écran, navigateurs autres qu'Edge. Le back-office n'a pas été rejoué dans un navigateur : l'essai à 360, 768 et 1920 px est celui de la note. Les mutations de la note n'ont pas été rejouées, et je n'ai fait aucune mutation du portail ni du backend.

## Points

### REV-01-048 - Un rafraîchissement en arrière-plan qui échoue efface la saisie en cours

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/organizations/UnitPage.tsx:84`, `features/organizations/Settings.tsx:275-278`, `features/users/UserPage.tsx:89`
- **Référence** : plan, tâche 14, étape 2 (412 → proposition de recharger) ; Guide B4
- **Constat** (démontré sur `UnitPage` et `Settings`, par lecture sur `UserPage`) : ces écrans testent `query.isError` avant de regarder les données. TanStack Query garde les données d'une relecture en échec, mais passe à l'état d'erreur. L'écran est alors remplacé par le message d'erreur, et le dialogue ou le formulaire est démonté. « Réessayer » réaffiche les valeurs du serveur. Le bouton « Recharger la version actuelle » après un 412 suit le même chemin si la relecture échoue.
- **Scénario** : un administrateur modifie le paramétrage, passe sur un autre onglet plus de 30 secondes, puis revient. La relecture au retour du focus tombe sur une coupure réseau ou un 503 : toute sa saisie disparaît.
- **Correction attendue** : n'afficher l'erreur à la place de l'écran qu'en l'absence de données (`query.data === undefined`). Sinon, garder l'écran et signaler l'échec à côté.
- **Vérification** : test par écran : saisie en cours, relecture en 503, saisie toujours présente.
- **Décision** : Corrigé : règle commune `Loaded` ; tests « relecture en échec : la saisie reste ».

### REV-01-049 - Impossible de donner le rôle prestataire à un compte existant

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/users/rules.ts:54` (`company: provider && national`), `features/users/AssignRoleDialog.tsx:29`
- **Référence** : US-014 (`assignRole`, `updateUser`) ; RG-023 ; `AssignRoleHandler.CheckProvider`
- **Constat** (démontré) : l'API exige une entreprise et une date de fin déjà enregistrées sur le compte. Le dialogue propose le rôle prestataire à un `national-admin`, mais « Modifier l'entreprise » n'apparaît que pour un compte déjà prestataire. L'API accepte pourtant `providerCompany` d'un `national-admin` sur tout compte.
- **Scénario** : l'administratrice nationale attribue le rôle à un agent inscrit. Elle lit « Entreprise obligatoire pour un prestataire. » et n'a aucun moyen de la saisir. Recréer un compte avec le même courriel est refusé (409).
- **Correction attendue** : proposer à un `national-admin` la modification de l'entreprise sur tout compte autre que le sien, ou demander l'entreprise et la date dans le dialogue d'attribution. Dans le premier cas, le message de refus indique où les saisir.
- **Vérification** : test du parcours complet, d'un compte sans entreprise jusqu'au rôle attribué.
- **Décision** : Corrigé : entreprise saisissable sur tout compte, attribution guidée ; test du parcours complet jusqu’au rôle.

### REV-01-050 - « Aucune demande » affiché alors qu'il en reste

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/affiliation-requests/AffiliationRequestsPage.tsx:162-163` ; même construction dans `features/users/UsersPage.tsx:134-135`
- **Référence** : Guide B4 (pagination côté serveur, états vides explicites) ; RG-036
- **Constat** (démontré sur les demandes, par lecture sur les comptes) : quand la page courante devient vide, l'écran affiche l'état vide et masque la pagination, sans regarder `totalItems`.
- **Scénario** : 21 demandes en attente. L'administrateur traite celle de la page 2 et lit « Aucune demande. ». Il croit avoir fini alors que 20 demandes attendent.
- **Correction attendue** : si la page est vide et que `totalItems` est supérieur à 0, revenir à la dernière page existante. Réserver l'état vide à `totalItems = 0`.
- **Vérification** : test avec 21 demandes : après la décision, la page 1 s'affiche.
- **Décision** : Corrigé : retour à la dernière page existante ; tests à 21 demandes et 21 comptes.

### REV-01-051 - Contrastes insuffisants sur le portail

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/web/apps/portal/app/layout.tsx:22` ; effets dans `features/account/ProfileForm.tsx:47` et sur toutes les erreurs de champ
- **Référence** : Guide B6 (WCAG 2.1 AA) ; critère d'acceptation 10 ; RG-252
- **Constat** (démontré dans Edge avec axe) : la mention des notifications obligatoires est à 3,32:1, les messages d'erreur et le texte des champs en erreur à 3,28:1. Le minimum est 4,5:1. Le back-office a corrigé ces deux couleurs dans son `Providers`, pas le portail. La note range les contrastes du portail parmi les points non vérifiés.
- **Scénario** : un utilisateur malvoyant ne lit pas pourquoi sa demande d'affiliation est refusée.
- **Correction attendue** : placer le `cssVariablesResolver` du back-office dans `packages/ui` et l'utiliser dans les deux applications.
- **Vérification** : axe dans un navigateur, contrastes compris, sur « Mon compte » avec erreurs de formulaire : aucune violation.
- **Décision** : Corrigé (2026-12-29). `cssVariablesResolver` est dans `packages/ui`, utilisé par les deux applications (fournisseur client `PortalProvider` au portail). axe dans Edge sans interface, contrastes compris, à 360, 768 et 1920 px sur les pages et formulaires du portail : sans violation. Ratios vérifiés par `packages/ui/src/contrast.test.ts`.

### REV-01-052 - Les tests du back-office ne protègent pas les règles qu'ils annoncent

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/auth/auth.test.tsx:106`, `features/users/users.test.tsx`, `features/organizations/organizations.test.tsx`
- **Référence** : plan, tâches 14 et 15, étapes « Vérifier » ; Guide B3 et B7
- **Constat** (démontré) : 17 mutations sur 18 laissent les 56 tests verts.
  - **Connexion** : jetons dans `localStorage`, PKCE désactivé, renouvellement d'un jeton expiré supprimé, `auth.mfa-required` ignoré en cours de session. Le test « keeps none in the web storages » utilise un gestionnaire simulé qui ne stocke rien : il ne prouve pas ce que dit son nom.
  - **Droits** : actions sur un autre `institution-admin` (renommage, suspension, les autres), écrans d'administration ouverts à tous par adresse directe.
  - **Données** : cache non invalidé après écriture (comptes et unités), page conservée au changement de filtre, bouton « Suivant » inerte, formulaire non remplacé après rechargement du paramétrage.
  - **Erreurs et saisies** : `organization.email-domain-taken` non placé sur son champ, clés `roleAssignments[0].…` non converties, limite de 5 ans portée à 50, unité et descendants proposés comme parents.
- **Scénario** : une mise à jour du code de connexion écrit les jetons dans `localStorage`. La CI reste verte.
- **Correction attendue** : tester `createUserManager` réel (stockage, PKCE, renouvellement), puis un cas par règle citée ci-dessus. Priorité à la connexion et aux droits (RG-018).
- **Vérification** : rejouer ces mutations ; celles de connexion, de droits et d'invalidation sont détectées.
- **Décision** : Corrigé : mutations rejouées et détectées (tableau de la note) ; `UserManager` réel testé.

### REV-01-053 - Des parents hors portée sont proposés à un administrateur d'établissement

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/organizations/UnitDialogs.tsx:175-182`
- **Référence** : H5 ; `x-abac` de `updateOrganizationUnit` ; US-002
- **Constat** (démontré) : la liste des nouvelles unités parentes n'est pas filtrée par la portée de l'acteur. Les autres établissements et leurs unités y figurent, alors que l'API les refuse toujours.
- **Scénario** : un `institution-admin` choisit un parent dans un autre établissement et reçoit un refus de périmètre.
- **Correction attendue** : filtrer sur `adminInstitutionIds`, sauf pour un `national-admin`, comme `scopeOptions`.
- **Vérification** : test avec deux établissements : seul celui de l'acteur est proposé.
- **Décision** : Corrigé : parents filtrés par portée ; test à deux établissements.

### REV-01-054 - Session du portail expirée : la saisie disparaît sans explication

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/portal/proxy.ts:41-50` ; `features/account/FormStatus.tsx:18`
- **Référence** : plan, tâche 16 ; texte `apiUnreachable` et note, « Échec du rafraîchissement »
- **Constat** (démontré) : si Keycloak refuse le rafraîchissement pendant l'envoi d'un formulaire, `proxy.ts` efface les cookies et la réponse remplace la page par « Connectez-vous pour consulter votre compte. ». Le cas `auth.required` prévu par `FormStatus` n'est alors jamais visible.
- **Scénario** : un étudiant rédige son commentaire, s'absente plus de 30 minutes (durée d'inactivité du realm), puis envoie sa demande. Le texte est perdu et rien ne dit que la session a expiré.
- **Correction attendue** : pour une Server Action, garder le formulaire affiché avec le message de session expirée. À défaut, afficher au moins « Votre session a expiré ».
- **Vérification** : essai de bout en bout avec refus du rafraîchissement pendant l'envoi.
- **Décision** : Corrigé (2026-12-29). Pendant un envoi, le proxy ne touche plus aux cookies ; l’action constate le refus, le formulaire reste rempli avec « Votre session a expiré » et un lien de reconnexion dans un nouvel onglet. Premier affichage inchangé. Vérifié contre le serveur construit dans Edge.

### REV-01-055 - Une adresse mal formée bloque le back-office sur « Connexion en cours »

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/auth/returnTo.ts:8`
- **Référence** : tâche 14, étape 1 ; même cas déjà traité dans le portail (`features/auth/redirect.ts`)
- **Constat** (exception démontrée, blocage par lecture) : `safeReturnTo('//[')` lève `Invalid URL`. Dans `start()`, l'appel est hors du `try` : la promesse est rejetée sans être traitée et l'écran reste en chargement.
- **Scénario** : un lien tronqué du type `https://bo.exemple.ci//[` n'aboutit jamais, sans message.
- **Correction attendue** : `URL.canParse` avant `new URL`, comme dans le portail, et un état d'erreur si `auth.start()` échoue.
- **Vérification** : ajouter « //[ » aux valeurs refusées du test `safeReturnTo`.
- **Décision** : Corrigé : `URL.canParse` et écran d’erreur ; `//[` testé.

### REV-01-056 - La déconnexion du back-office attend Keycloak sans limite de temps

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/auth/authService.ts:86-103`
- **Référence** : Guide B3 ; portail, `closeSession` (5 s)
- **Constat** (par lecture) : le `fetch` de fermeture n'a pas de délai, et les jetons ne sont effacés qu'après sa réponse.
- **Scénario** : Keycloak accepte la connexion mais ne répond pas. Le bouton « Se déconnecter » semble sans effet et la session reste ouverte à l'écran.
- **Correction attendue** : `AbortSignal.timeout(5_000)`, comme dans le portail.
- **Vérification** : test avec un `fetch` qui ne répond jamais : jetons effacés et redirection après le délai.
- **Décision** : Corrigé : délai de 5 s ; test avec un Keycloak muet.

### REV-01-057 - Messages de validation : phrase française, nom de champ anglais

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Messaging/MessagingSetup.cs:93` ; `tests/Pnmt.ContractTests/ValidationLanguageTests.cs` ; `realisation/docs/implementation-notes/iteration-01.md:836`
- **Référence** : décision « Messages de validation » de la note ; Guide B4, B6 (QUA-006)
- **Constat** (par lecture) : les messages par défaut contiennent le nom de la propriété, par exemple « 'Display Name' … ». Aucun validateur ne le remplace, et le back-office affiche le message tel quel. Le test nomme lui-même son champ (`WithName("champ")`) et masque le défaut. Les contrôles faits à l'écran rendent le cas rare. Par ailleurs, la limite écrite dans la note (« pourraient ne pas être en français ») contredit la décision prise ensuite.
- **Scénario** : une règle resserrée côté serveur affiche « 'Provider Company' ne doit pas être vide. » sous le champ « Entreprise ».
- **Correction attendue** : messages sans nom de propriété (gestionnaire de langue ou `DisplayNameResolver`), test sur un validateur réel, note mise à jour.
- **Vérification** : test sur `CreateUserValidator` : aucun nom de propriété anglais dans les messages.
- **Décision** : Corrigé : traductions du projet ; `ValidationLanguageTests` sur les validateurs réels.

### REV-01-058 - Durée de session du portail différente du document de sécurité

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/portal/auth.ts:9`
- **Référence** : `PNMT-CI-Securite.md:252` (« sessions portail 30 jours avec « rester connecté » ») ; précédence contrat > code
- **Constat** (par lecture) : la session dure 8 h au plus, et 30 minutes sans activité à cause du realm, qui n'active pas « rester connecté ». La note donne les 8 h sans signaler l'écart avec le document qui fait foi.
- **Scénario** : à la recette, un testeur attend l'option « rester connecté » et la déclare manquante.
- **Correction attendue** : selon la réponse à la question 1, corriger le document de sécurité ou planifier l'option. Dans les deux cas, consigner l'écart dans la note.
- **Vérification** : document, realm, code et note concordent.
- **Décision** : Corrigé (documents) : 8 h conservées, option reportée à l'itération 04 (utilisateur, 2026-12-29) ; Sécurité §8, planning et note alignés.

## Questions pour l'utilisateur

1. **Session du portail** (REV-01-058) : garder 8 h au plus, ou prévoir « rester connecté » 30 jours ? Je recommande de garder 8 h en itération 01 et de reporter l'option.
2. **Accès au back-office** : la note demande de confirmer que les cinq rôles à second facteur y entrent, alors que trois d'entre eux n'y ont pour l'instant que la lecture du référentiel. Cette hypothèse est cohérente avec D1 et n'ouvre aucun droit.

## Points vérifiés sans remarque

- **Jetons du portail** : absents du HTML, du flux RSC, de `/api/auth/session`, des réponses, des journaux et des adresses reçues par Keycloak ; cookie `HttpOnly`, `SameSite=Lax`, `Secure` en HTTPS.
- **Connexion** : PKCE S256 et `state` ; `callbackUrl` externes refusées ; pas de boucle après refus ; un seul rafraîchissement pour deux requêtes simultanées.
- **Déconnexion** : origine étrangère refusée ; aucun jeton dans une adresse, dans les deux applications ; repli avec confirmation conforme au Guide B3.
- **Back-office** : jetons en mémoire dans le code livré ; élévation avant tout écran ; une relance par minute au plus ; recherche de comptes absente de l'adresse du navigateur.
- **Droits proposés** : comparés à `UpdateUserHandler`, `RoleRules` et `ActorRights` pour RG-017, RG-018 et RG-023, conformes hors REV-01-049 ; domaines de courriel en lecture seule et non envoyés pour un `institution-admin`.
- **Contrat** : `If-Match` et `ETag` (exposé par CORS), `accountEndDate` à `null` ou absent, clés camelCase des 422, types d'unités enfants, bornes de dates des affiliations et des rôles.
- **Dates** : jours civils affichés sans décalage ; jour courant en UTC, comme l'API.
- **Chemins des courriels** : `/mon-compte` et `/demandes-affiliation` existent et sont retrouvés après connexion.
- **nginx** : seules les variables `PNMT_*` sont substituées ; `config.json` non mis en cache ; en-têtes de sécurité conservés (par lecture).
- **Affichage du portail** : aucun débordement à 320 et 360 px, en-tête compris.
- **Secrets et données personnelles** : aucun secret réel ; données de test fictives.
