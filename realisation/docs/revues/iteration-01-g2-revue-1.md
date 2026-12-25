# Iteration 01 - Groupe 2 (taches 5 a 8) - Revue 1

- **Base** : `f6860c826eb3922134ce49364b9e8e642e7ebc47` (travail non commité : `git diff f6860c8` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-25. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (0 bloquant, 1 majeur, 9 mineurs)

## Synthèse

Les étapes des tâches 5 à 8 sont réalisées et toutes les validations rejouées passent. Aucune élévation de droits n'a été trouvée par le jeton, par une portée nulle d'un autre rôle, par un rôle étranger à la politique ou par l'absence de second facteur. L'arbre des unités, la première connexion et l'immuabilité du journal résistent aux cas concurrents et hostiles essayés.

**Point majeur** : le journal d'audit peut affirmer qu'une commande a échoué sans rien changer alors que ses écritures ont été validées. Les tâches 9 à 11 vont s'appuyer sur ce comportement.

Les mineurs portent surtout sur des garanties annoncées plus fortes que la réalité (cache), des garde-fous de base à poser avant la première livraison du schéma, et l'alignement des documents.

**Validations rejouées par le relecteur**

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` (Windows) | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` (Windows) | code 0 |
| `dotnet test … -c Release --no-build --filter "Category!=Integration"` (Windows) | 564 réussis sur 564 (5 + 234 + 39 + 39 + 27 + 220) |
| `dotnet build` puis `dotnet test … -c Release --filter "Category=Integration"` (WSL2, SDK 10.0.403, copie neuve) | 0 avertissement ; 115 réussis sur 115, 1 min 38 s |

Ces chiffres confirment ceux de la note (564 et 115).

**Sondes du relecteur**, ajoutées à la seule copie WSL, supprimée ensuite :

| Sonde | Résultat observé | Point |
|---|---|---|
| Commande auditée qui écrit puis renvoie un `Result` en échec | HTTP 409, ligne présente en base, audit `failed`, `after` nul | REV-01-011 |
| Révocation et invalidation pendant un chargement du sujet | Accès encore accordé juste après, puis à 45 s ; refusé à 51 s | REV-01-012 |
| Courriel non vérifié, puis même courriel vérifié sous un autre `sub` | `200` pour le premier, `access.denied` pour le second | REV-01-013 |
| `national-admin` affecté avec une portée sur A, contrôle d'une unité de B | `200` | REV-01-014 |
| Désactivation d'une unité dont le début est futur | Succès, `valid_to` antérieur à `valid_from` | REV-01-016 |
| Dix `sub` différents, même courriel, en simultané | Un seul `200`, neuf `access.denied`, aucune erreur 500 | Sans remarque |
| Modèles EF Access et Audit comparés à leurs migrations | Aucun écart | Sans remarque |

**Non vérifié** : CI GitHub Actions, gitleaks, licences et vulnérabilités des paquets, images Docker, Compose local, Valkey avec mot de passe ou TLS, charge, arrêt brutal d'un hôte. Les mutations décrites dans la note n'ont pas été rejouées.

## Points

### REV-01-011 — Une commande « en échec » peut avoir écrit, et le journal dit le contraire

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Auditing/AuditContext.cs:37-38` ; `AuditMiddleware.cs:58-70` ; `AuditPolicy.cs:38-39` ; `tests/Pnmt.IntegrationTests/Audit/AuditTrailTests.cs` (`Refused_or_failed_command_leaves_one_entry_and_no_success`)
- **Référence** : plan, Task 6 Step 1 et risque « Wolverine enregistre des changements malgré un `Result` en échec » ; Sécurité §10 ; Guide A4 ; critère d'acceptation 6
- **Constat** : démontré. Quand le handler renvoie un `Result` en échec après avoir modifié le `DbContext`, la transaction est validée. L'entrée d'audit porte `failed` et l'avant/après est effacé, avec le commentaire « Une commande refusée ou en échec n'a rien changé ». Le journal est alors faux et la modification n'a aucune trace exploitable. Par lecture, un événement déjà publié dans le handler part aussi. La commande d'essai `AuditedRecord.Fail` est exactement dans ce cas, mais le test ne regarde pas la table. La règle du Guide repose sur la seule discipline des handlers. Or la Task 9 crée l'établissement par `IUnitTree.CreateInstitutionAsync`, qui écrit tout de suite, puis son paramétrage par `InstitutionSettings.CreateDefault`, qui peut échouer (domaine de courriel invalide).
- **Correction attendue** : faire annuler la transaction, événements compris, quand une commande renvoie un `Result` en échec ; l'entrée `failed` ou `denied` reste envoyée hors transaction. Si Wolverine ne le permet pas simplement : détecter les changements enregistrés, conserver l'avant/après et signaler l'anomalie, puis corriger le commentaire et consigner la limite.
- **Vérification** : `Refused_or_failed_command…` vérifie, pour `deny`, `fail` et `throw`, zéro ligne dans `testledger.ledger_entry` et aucun `EntryRecordedV1` émis.
- **Décision** : A corriger

### REV-01-012 — L'invalidation du cache n'est pas toujours immédiate

- **Gravité** : Mineur
- **Emplacement** : `src/Modules/Access/Pnmt.Access/Application/Subjects/ISubjectCache.cs:10-11` ; `Infrastructure/SubjectCache.cs:8-10` et `:35-48` ; note de réalisation, ligne 234
- **Référence** : D4 ; US-007 ; DAT §12
- **Constat** : démontré. Un chargement commencé avant la révocation et terminé après l'invalidation remet l'ancien droit en mémoire et dans Valkey, pour 50 s. La documentation annonce pourtant un « effet immédiat sur cette instance » et 10 s au plus ailleurs. La limite de 60 s d'US-007 tient tant que le chargement dure moins de 10 s ; le délai de commande SQL n'est pas réduit pour le garantir.
- **Correction attendue** : corriger l'interface, le commentaire de `SubjectCache` et la note (garantie : 60 s ; effet immédiat en général). Borner la durée de `LoadAsync` sous 10 s. Une protection contre la course (numéro de génération) est facultative.
- **Vérification** : test qui bloque le chargement (verrou sur `access.affiliation`), révoque, invalide, puis constate le refus en 60 s au plus.
- **Décision** : A corriger

### REV-01-013 — Un courriel non vérifié réserve l'adresse et bloque son titulaire

- **Gravité** : Mineur
- **Emplacement** : `src/Modules/Access/Pnmt.Access/Infrastructure/SubjectResolver.cs:20-27` ; `SubjectStore.cs:95-109` ; `tests/Pnmt.IntegrationTests/Security/FirstSignInTests.cs` (`Unverified_email_gives_a_profile_but_no_affiliation`)
- **Référence** : RG-015 (« courriel unique vérifié ») ; RG-020 ; plan, Task 8 Step 1
- **Constat** : démontré avec des jetons de test. Un jeton `email_verified=false` crée un profil avec `reader` et `depositor`. Le titulaire du courriel vérifié est ensuite refusé à chaque requête, sans issue dans l'application. Gravité limitée : le realm impose `verifyEmail` et utilise le courriel comme identifiant, donc le cas suppose un réglage modifié ou un compte créé par une autre voie. Le plan ne dit que « aucune affiliation » et ne tranche pas pour le profil.
- **Correction attendue** : ne créer le profil que si `email_verified` vaut `true`. À défaut, faire valider le choix par l'utilisateur et l'écrire sous RG-015.
- **Vérification** : le test cité attend `access.denied` et aucun profil ; le titulaire vérifié obtient ensuite le sien.
- **Décision** : A corriger

### REV-01-014 — Une portée sur `national-admin` est acceptée puis ignorée

- **Gravité** : Mineur
- **Emplacement** : `src/Modules/Access/Pnmt.Access/Infrastructure/Configurations/RoleAssignmentConfiguration.cs:24-26` ; `BB/Security/EndpointScopes.cs:39-42`
- **Référence** : RG-016 ; Sécurité §2 et §3.1 (portée nationale)
- **Constat** : démontré. Une affectation `national-admin` limitée à l'établissement A donne accès à une unité de B. La base accepte cette ligne, qui se lirait comme un droit restreint. Un même compte pourrait aussi porter plusieurs affectations `national-admin` de portées différentes, ce qui fausserait un décompte par affectation pour RG-027.
- **Correction attendue** : contrainte `CHECK` imposant `scope_unit_id IS NULL` pour `national-admin`, tant que la migration n'est pas livrée.
- **Vérification** : test dans `AccessConstraintTests`.
- **Décision** : A corriger

### REV-01-015 — Un conflit de version à l'enregistrement donnera 500 au lieu de 412

- **Gravité** : Mineur
- **Emplacement** : `src/BuildingBlocks/Pnmt.Infrastructure.Common/Http/GlobalExceptionHandler.cs:22-35`
- **Référence** : Guide A5 à A7 (`concurrency.stale`, 412)
- **Constat** : par lecture. `xmin` est un jeton de concurrence sur `unit`, `institution_settings` et `user_profile`, mais `DbUpdateConcurrencyException` n'est traitée nulle part. Deux modifications simultanées avec le même `If-Match` peuvent passer toutes deux le contrôle d'ETag ; la seconde échoue à l'enregistrement et reçoit `server.error`. L'arbre est protégé si le handler prend d'abord son verrou ; le paramétrage et les comptes n'en ont pas.
- **Correction attendue** : traduire cette exception en `412 concurrency.stale` dans le socle.
- **Vérification** : test de deux écritures concurrentes sur la même version : une réussite, un 412.
- **Décision** : A corriger

### REV-01-016 — Une désactivation peut finir avant d'avoir commencé

- **Gravité** : Mineur
- **Emplacement** : `src/Modules/Organization/Pnmt.Organization/Domain/Units/OrganizationUnit.cs:278-296`
- **Référence** : RG-003 ; `OrganizationUnitInput.validFrom` du contrat
- **Constat** : démontré. Le contrôle ne porte que sur la date fournie. Avec un `validFrom` futur et sans `validTo`, la date par défaut (le jour même) précède le début : l'unité est enregistrée du 24/01/2027 au 25/12/2026.
- **Correction attendue** : contrôler la date retenue, ou prendre par défaut la plus tardive des deux dates.
- **Vérification** : cas ajouté à `OrganizationUnitTests`.
- **Décision** : A corriger

### REV-01-017 — Le secteur n'est pas enregistré sous son code

- **Gravité** : Mineur
- **Emplacement** : `src/Modules/Organization/Pnmt.Organization/Infrastructure/Configurations/OrganizationUnitConfiguration.cs:21`
- **Référence** : `openapi.yaml` (`sector: [public, private]`) ; `UnitTypeCodes` (« codes du contrat, utilisés en base »)
- **Constat** : par lecture. `HasConversion<string>()` écrit `Public` et `Private`, alors que les types, statuts et rôles sont enregistrés sous leur code en minuscules. Un filtre SQL ou un rapport sur `public` ne trouverait rien. La correction demandera une reprise de données une fois le schéma déployé.
- **Correction attendue** : enregistrer le code du contrat.
- **Vérification** : lecture SQL de la colonne dans un test de persistance.
- **Décision** : A corriger

### REV-01-018 — Deux tests cités par le cahier de recette n'existent pas

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/recette/iteration-01.md`, CT-01-067 (`Success_and_denial_are_audited`) et CT-01-068 (`Audit_entries_cannot_be_changed`), et le mode d'emploi, qui ne cite que `Identity/` comme livré
- **Référence** : cahier de recette (« tenus à jour à chaque groupe ») ; note, « Avancement Task 3 »
- **Constat** : les preuves existent sous d'autres noms : `Successful_command_leaves_one_complete_entry`, `Refused_or_failed_command_leaves_one_entry_and_no_success` et `Update_delete_and_truncate_are_refused_even_for_a_superuser_in_replica_mode`. Les noms des cas « Security » correspondent au code.
- **Correction attendue** : reporter les noms réels et ajouter `Security/` et `Audit/` aux dossiers livrés.
- **Vérification** : chaque nom cité pour ces deux dossiers est trouvé dans le code.
- **Décision** : A corriger

### REV-01-019 — Les deux événements Organization n'ont pas de test de payload

- **Gravité** : Mineur
- **Emplacement** : `src/Modules/Organization/Pnmt.Organization.Contracts/IntegrationEvents/` ; `tests/Pnmt.ContractTests/EventCatalogueTests.cs`
- **Référence** : Guide A9 (« sérialisation de chaque événement comparée à un exemple validé […] et champs attendus du catalogue »)
- **Constat** : le test existant ne compare que les noms d'événements. Les champs des deux types correspondent au catalogue §4.1 (vérifié par lecture), mais un renommage ultérieur ne serait pas détecté. Sans effet immédiat, car rien n'est publié avant la Task 9.
- **Correction attendue** : test des champs sérialisés contre le catalogue, applicable aux événements suivants ; au plus tard avec la première publication (Task 9).
- **Vérification** : renommer un champ fait échouer le test.
- **Décision** : A corriger

### REV-01-020 — Le Guide n'est pas aligné sur le socle livré

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Guide-Conception-Technique.md:56` (A1) et `:85` (A2) ; `src/Modules/Organization/Pnmt.Organization/Domain/OrganizationErrors.cs`
- **Référence** : `CLAUDE.md` (contrat > guide > code ; une divergence se corrige d'abord dans le contrat) ; DAT §6
- **Constat** : l'exemple A1, modifié dans ce groupe, enregistre encore le contexte par `AddDbContext`. Un module qui le recopie perd l'Outbox transactionnelle et n'est pas vu par `--migrate`. Par ailleurs A2 interdit les libellés en dur dans le domaine, alors que `OrganizationErrors` et les agrégats en contiennent : l'écart est déclaré dans la note, mais la règle n'est pas arbitrée.
- **Correction attendue** : utiliser `AddModuleDbContext<CatalogDbContext>(Name)` dans l'exemple A1. Pour A2, soit admettre un libellé français par défaut, le front affichant d'après le code, soit passer aux ressources.
- **Vérification** : relecture du Guide.
- **Décision** : A corriger

## Arbitrages à rendre par l'utilisateur

Ces écarts sont déclarés dans la note ; ils ne sont pas comptés comme défauts.

| Sujet | Avis du relecteur |
|---|---|
| Refus 401/403 de la politique d'endpoint absents du journal | À trancher avant la Task 9 : le critère 6 demande « refus compris ». Tracer au moins les 403 des opérations d'écriture, ou restreindre explicitement le critère aux refus des handlers |
| Rôles de la première connexion sans entrée d'audit ni événement | Une entrée d'audit paraît nécessaire : Sécurité §10 cite l'affectation de rôle. L'événement est moins utile, son seul consommateur étant Notification |
| Compte suspendu qui lit encore le référentiel (POL-003) | Acceptable : lecture seule, données publiques pour l'essentiel, conforme au plan. Les tâches 9 et suivantes ne doivent rien renvoyer de personnel sous cette politique |

## Points vérifiés sans remarque

**Démontrés par exécution**
- Rôle du jeton sans affectation : ignoré, avec ou sans profil, avec ou sans MFA.
- Neuf politiques × huit rôles, avec et sans `acr=mfa` ; choix entre `auth.mfa-required` et `access.denied`.
- Portée : unité, descendant, parent, autre établissement, unité inconnue, portée d'un autre rôle du même compte, portée nulle, hors requête HTTP.
- Cache sans invalidation : refus à 51 s sur deux instances avec Valkey réel ; repli sur la base si Valkey est arrêté ; ni courriel ni nom dans Valkey.
- Première connexion : dix requêtes simultanées, un seul profil ; courriel d'un autre compte jamais rattaché, casse comprise.
- Audit : entrée de succès liée à la transaction, y compris en cas d'échec au commit ; rejeu sans doublon ; `UPDATE`, `DELETE` et `TRUNCATE` refusés sur la table et ses partitions ; secrets masqués.
- Arbre : créations, déplacements et désactivations concurrents sérialisés ; fermeture comparée à une requête récursive ; unicité sur les seuls actifs, réactivation comprise.
- Événement publié par l'API : traité une fois, par le seul worker `background` ; 409 sans écriture ni événement.

**Vérifiés par lecture**
- Table des parents conforme à RG-002 et au DAT §8.1 ; 26 politiques restantes en refus.
- Ordre des middlewares du Guide A4 conforme à la chaîne générée ; règle `Application` / `Infrastructure` et façades singleton cohérentes avec DAT §4.3.
- Journaux : filtre de la ligne Wolverine, `ToString()` neutre de `RecordAuditEntry`, exception de validation sans valeur.
- Lecture inter-schémas limitée à `v_unit_descendants`, avec un test qui détecte un écart.
- Aucun secret ni donnée personnelle réelle relevé dans les fichiers ajoutés ; adresses de test en `.invalid`.
- Autres limites de la note (droits DDL du schéma `wolverine`, rôle PostgreSQL à `INSERT` seul, adresse IP derrière un proxy, partition par défaut) : exactes et rattachées à une tâche ultérieure.
