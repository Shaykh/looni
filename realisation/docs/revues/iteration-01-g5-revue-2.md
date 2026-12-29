# Iteration 01 - Groupe 5 (taches 14 a 16) - Revue 2

- **Base** : `fe54530` (travail non commité : `git diff fe54530` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-29. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (0 bloquant, 0 majeur, 5 mineurs)

## Synthèse

Les onze points de la revue 1 sont corrigés, chacun avec une preuve rejouée. Les cinq nouveaux points sont mineurs et aucun n'empêche la clôture du groupe. Trois viennent des corrections elles-mêmes : un compte devenu inaccessible reste affiché avec ses actions, un enregistrement réussi peut être suivi d'un faux conflit, et une entreprise saisie par erreur ne s'efface plus. Les deux autres concernent la couverture des tests.

**Contrôles rejoués par le relecteur** (Windows ; web dans une copie, avec `npx pnpm@10`)

| Commande | Résultat |
|---|---|
| `lint`, `format:check`, `typecheck`, `build` | code 0 |
| `pnpm test` | 170 réussis sur 170 (back-office 86, portail 73, `ui` 9, `api-client` 2) |
| `pnpm gen:api` | code 0, `schema.d.ts` inchangé |
| `dotnet build Pnmt.sln -c Release` | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` | code 0 |
| `dotnet test … --filter "Category!=Integration"` | 620 réussis sur 620 (5 + 55 + 235 + 220 + 70 + 35) |
| `npx @redocly/cli lint` | valide, 27 avertissements ; contrat inchangé depuis la base |

**Sondes du relecteur**, faites dans une copie supprimée ensuite

| Sonde | Résultat |
|---|---|
| Back-office construit, dans Edge sans interface, avec la CSP du gabarit nginx, API et Keycloak simulés, à 360, 768 et 1920 px | 51 contrôles sur 51 : axe avec contrastes sans violation, aucun débordement, aucune violation de CSP |
| Portail construit, dans Edge, envoi du formulaire avec un jeton échu ou presque | Saisie conservée si Keycloak refuse ou est en panne ; envoi réussi si le rafraîchissement aboutit |
| 27 mutations du back-office, dont celles de REV-01-052 | 26 détectées, 1 non détectée (REV-01-062) |
| 23 mutations du portail et de `ui` | 16 détectées, 7 non détectées (REV-01-062) |
| `users.test.tsx` lancé 24 fois, six à la fois | 24 passages verts |

**Non vérifié** : Keycloak et API réels, image Docker et rendu du gabarit nginx, tests d'intégration, CI, gitleaks, audit et licences npm (non rejoués), lecteur d'écran, navigateurs autres qu'Edge, contrastes au survol. Je n'ai fait aucune mutation du backend.

## Suivi de la revue 1

| Point | État | Preuve |
|---|---|---|
| REV-01-048 | Corrigé | Mutation « erreur avant données » : cinq tests en échec. Dans Edge, la saisie survit à un rechargement en échec après un 412. Les données d'un autre compte ou d'une autre unité ne peuvent pas s'afficher : écrans à clé, et `keepPreviousData` limité aux deux listes paginées. Restes : REV-01-059 et 060 |
| REV-01-049 | Corrigé | Parcours complet rejoué dans Edge aux trois largeurs, focus compris. Conditions identiques à `AssignRoleHandler.CheckProvider` (entreprise présente, date strictement à venir, en UTC) ; `UpdateUserHandler` accepte l'entreprise d'un `national-admin` sur tout autre compte. Reste : REV-01-061 |
| REV-01-050 | Corrigé | Mutation détectée par deux tests. Pas de boucle : le retour n'a lieu que si la page demandée dépasse la dernière. Panne pendant le retour : trois appels, puis un avertissement |
| REV-01-051 | Corrigé | axe avec contrastes sans violation dans les deux applications. Reste : REV-01-062 |
| REV-01-052 | Corrigé | Toutes les mutations citées en revue 1 sont détectées |
| REV-01-053 | Corrigé | Mutation détectée. L'exclusion de l'unité et de ses descendants par les types est vraie pour les neuf types (0 contre-exemple) ; la table est celle de `UnitHierarchy`, et l'API garde son propre contrôle |
| REV-01-054 | Corrigé | Rejoué dans Edge : message et lien affichés, saisie conservée, envoi réussi après reconnexion, déconnexion possible, cookies effacés au rechargement |
| REV-01-055 | Corrigé | `//[` refusé ; écran d'erreur si le démarrage échoue |
| REV-01-056 | Corrigé | Keycloak muet dans Edge : redirection après 5,1 s, sans jeton dans l'adresse ; mutation détectée |
| REV-01-057 | Corrigé | Les deux tests passent aussi lancés seuls. Les traductions sont posées à la construction de l'hôte, dans l'API comme dans les workers. Tous les validateurs actuels sont couverts, y compris celui des rôles imbriqués. Reste : REV-01-063 |
| REV-01-058 | Corrigé (documents) | Sécurité §8, `planning/README.md`, plan (reports), note, realm (1 800 s et 28 800 s) et `auth.ts` (8 h) concordent |

**Test instable « suspends after a confirmation only »** : l'attente sous `waitFor` suffit. Le focus est rendu au démontage du dialogue, dans un effet que React peut exécuter juste après l'affichage du message : l'ancien contrôle immédiat pouvait passer avant. Le test garde sa force, car retirer le retour du focus le fait échouer.

## Points

### REV-01-059 - Un compte devenu inaccessible reste affiché avec ses actions

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/shared/Feedback.tsx:63-71` ; effet dans `features/users/UserPage.tsx:71`
- **Référence** : Guide B4 ; `UserDirectory.IsVisibleAsync` ; effet de la correction de REV-01-048
- **Constat** (démontré) : `Loaded` garde les données pour toute erreur de relecture, y compris un 403 ou un 404. Ces réponses sont définitives, contrairement à une panne.
- **Scénario** : un `institution-admin` révoque la seule affiliation d'un compte sans rôle dans sa portée. L'écran annonce « Affiliation révoquée. », puis « Actualisation impossible […] Ce compte est introuvable ». L'affiliation reste listée avec son bouton « Révoquer ».
- **Correction attendue** : sur 403 ou 404, remplacer le contenu par le message d'erreur, même si des données sont présentes.
- **Vérification** : test : révocation, relecture en 404, plus aucune action proposée ; les tests en 503 restent verts.
- **Décision** : Corrigé : 403 et 404 retirent les données ; retour à la liste après la révocation ; tests.

### REV-01-060 - Faux conflit après un paramétrage enregistré

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/organizations/Settings.tsx:106-110`
- **Référence** : plan, tâche 14, étape 2 (412)
- **Constat** (démontré) : après un enregistrement réussi, le formulaire ne prend la nouvelle version que si la relecture qui suit aboutit. Sinon il garde l'ancien `ETag`, alors que la réponse de l'enregistrement contient le nouveau.
- **Scénario** : l'enregistrement aboutit, la relecture tombe sur un 503. L'administrateur fait une autre modification : il reçoit un 412 dû à sa propre écriture, et le rechargement proposé efface sa saisie.
- **Correction attendue** : passer la réponse de l'enregistrement (`saved`) à l'état `loaded`, sans dépendre de la relecture.
- **Vérification** : test : enregistrement réussi, relecture en 503, second enregistrement envoyé avec le nouvel `ETag`.
- **Décision** : Corrigé : réponse reprise (paramétrage, unité, compte) ; tests avec relecture en 503.

### REV-01-061 - Une entreprise saisie par erreur ne peut plus être retirée

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/backoffice/src/features/users/AccountDialogs.tsx:66` ; `features/users/rules.ts:43-44`
- **Référence** : RG-023 ; `UpdateUserHandler.CheckAsync` ; `ProviderAssignments.MakingProvider` ; effet de la correction de REV-01-049
- **Constat** (écran démontré, API par lecture) : l'entreprise est maintenant saisissable sur tout compte, mais le champ refuse une valeur vide. L'API accepte de l'effacer tant qu'aucun rôle prestataire n'est en cours. De plus, l'écran traite comme prestataire tout compte qui a une entreprise et une date de fin, alors que l'API exige un rôle prestataire.
- **Scénario** : l'administratrice nationale saisit l'entreprise sur le mauvais compte, qui a une date de fin. Elle ne peut pas l'effacer, et l'administrateur de l'établissement ne voit plus « Désactiver » ni « Modifier la date de fin » sur ce compte.
- **Correction attendue** : accepter une valeur vide si aucun rôle prestataire n'est en cours. À défaut, consigner la limite dans la note.
- **Vérification** : test : entreprise effacée sur un compte sans rôle prestataire ; refus si le rôle est en cours.
- **Décision** : Corrigé : valeur vide admise hors rôle prestataire en cours, API inchangée ; deux tests.

### REV-01-062 - Rafraîchissement du portail et couleurs partagées peu protégés par les tests

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/web/apps/portal/proxy.ts:43` et `:68` ; `app/PortalProvider.tsx:10` ; `apps/backoffice/src/app/Providers.tsx:7`
- **Référence** : plan, tâche 16, étape 1 ; critère d'acceptation 10 ; Guide B6 et B7
- **Constat** (démontré) : le code est correct, mais ces mutations laissent tous les tests verts :
  - proxy qui laisse passer tout envoi, même quand le rafraîchissement a réussi ;
  - proxy qui ne couvre plus `/mon-compte` ;
  - `cssVariablesResolver` retiré du portail ou du back-office : `contrast.test.ts` vérifie les couleurs, pas leur utilisation.
  - Quatre autres, de moindre portée : durée de session portée à 30 jours, page non revalidée après un envoi, délai des appels à l'API retiré, journal des Server Actions activé.
- **Scénario** : la condition du proxy est simplifiée. Tout envoi fait plus de 5 minutes après l'ouverture de la page répond « service indisponible », et la CI reste verte.
- **Correction attendue** : un test du proxy pour un envoi avec rafraîchissement réussi, un test de `config.matcher`, et un test par application que la variable `--mantine-color-error` vaut la couleur partagée.
- **Vérification** : rejouer ces quatre mutations : chacune fait échouer un test.
- **Décision** : Corrigé. Back-office : test du résolveur de couleurs, mutation détectée. Portail corrigé (2026-12-29) : tests ajoutés pour les sept mutations du portail, chacune détectée (79 tests verts).

### REV-01-063 - Les validateurs d'un nouveau module échapperont au test de langue

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.ContractTests/ValidationLanguageTests.cs:13`
- **Référence** : décision « Messages de validation » de la note ; Guide B6 (QUA-006)
- **Constat** (par lecture) : la liste des modules est écrite à la main (`Pnmt.Access`, `Pnmt.Organization`). Elle couvre tous les validateurs actuels, mais rien ne signale un module oublié.
- **Scénario** : l'itération 02 ajoute des validateurs au module `Catalog`. Un message « 'Title' … » s'affiche sous un champ et le test reste vert.
- **Correction attendue** : parcourir les assemblies `Pnmt.*` chargées par l'API plutôt qu'une liste fixe.
- **Vérification** : un validateur ajouté à un autre module, sans traduction, fait échouer le test.
- **Décision** : Corrigé : tous les assemblies `Pnmt.*` parcourus ; sonde dans `Catalog` détectée.

## Points vérifiés sans remarque

- **`Loaded`** : tous les écrans de lecture l'utilisent ; `Settings` applique la même règle à ses deux lectures.
- **Changement de filtre en erreur** : l'erreur remplace la liste précédente, sans afficher les résultats d'un autre filtre.
- **Enchaînement des dialogues d'attribution** : le focus entre dans le dialogue suivant, puis revient au bouton « Attribuer un rôle ».
- **Proxy du portail** : hors envoi, un refus efface toujours les cookies. Pendant un envoi, un jeton encore valide permet d'aboutir malgré le refus.
- **Couleurs partagées** : même résolveur dans les deux applications ; l'avertissement jaune, nouveau, passe le contrôle de contraste.
- **Secrets et données personnelles** : aucun secret réel ni donnée personnelle dans les fichiers ajoutés ; données de test fictives.
