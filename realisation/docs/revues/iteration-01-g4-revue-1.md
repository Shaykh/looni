# Iteration 01 - Groupe 4 (taches 12 et 13) - Revue 1

- **Base** : `0cd31f0` (travail non commité : `git diff 0cd31f0` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-28. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (0 bloquant, 2 majeurs, 6 mineurs)

## Synthèse

Les étapes des tâches 12 et 13 et les ajouts du 2026-12-28 sont réalisés. Les échéances, préavis et courriels fonctionnent de bout en bout. Je n'ai trouvé ni double envoi en fonctionnement normal, ni fuite d'adresse ou de motif, ni moyen pour un établissement de lever une désactivation automatique.

**Points majeurs**

1. Un compte dont le rôle prestataire a pris fin par échéance reste prestataire pour toujours. S'il change de fonction, il est désactivé à sa date de fin, sans préavis, et aucune opération ne le libère.
2. Un relais SMTP mal configuré qui répond `550` est pris pour une adresse invalide : les courriels obligatoires sont abandonnés, sans reprise ni file de rejet.

Chaque constat indique s'il est **démontré** (sonde exécutée) ou **déduit par lecture**.

**Validations rejouées par le relecteur**

| Commande | Résultat |
|---|---|
| `dotnet build … -c Release` (Windows) | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` (Windows) | code 0 |
| `dotnet test … --filter "Category!=Integration"` (Windows) | 604 réussis sur 604 |
| Tests d'intégration ciblés (WSL2, copie neuve) : `Notification`, `JobsTests`, `ExpiredProviderTests`, `HostTopologyTests`, `MigrationTests`, `BootstrapAdminTests` | 58 réussis sur 58 |
| `npx @redocly/cli lint docs/api-reference/openapi.yaml` | valide, 27 avertissements ; contrat inchangé depuis la base |
| `dotnet nuget-license` avec la liste blanche | code 0 |
| `dotnet list … package --vulnerable --include-transitive` (`Pnmt.Notification`) | aucun paquet vulnérable |

Le nombre 604 confirme celui de la note.

**Sondes du relecteur**, faites dans la seule copie WSL2, supprimée ensuite :

| Sonde | Résultat observé | Point |
|---|---|---|
| Rôle prestataire échu puis révoqué, rôle `validator` attribué, passage des jours jusqu'à la date de fin | Retrait de la date : `422` ; encore `422` après réattribution puis révocation à la main ; 0 préavis ; compte désactivé | REV-01-038 |
| Serveur SMTP répondant `550 5.7.1 relay access denied` | État `failed`, aucune reprise planifiée, file de rejet vide | REV-01-039 |
| Mutation : `scopeUnitId` retiré de la révocation pour échéance | 38 tests sur 38 passent : non détectée | REV-01-040 |
| Affectation échue depuis trois ans, compte désactivé, deux workers démarrés | Un courriel « Le rôle « Validateur » vous a été retiré sur « UFR » » | REV-01-042 |
| Reprise échue, sans worker `background` mais avec l'API, 30 s | Non exécutée par l'API | REV-01-041 |
| Message sans propriétaire dans l'Inbox, mêmes conditions | Non exécuté par l'API | Sans remarque |
| Prestataire à 30 jours de sa fin, deux workers, jusqu'à la messagerie | Un courriel, dates exactes | Sans remarque |
| Cinq traitements simultanés de la même clé d'envoi | Un seul envoi | Sans remarque |

**Non vérifié** : campagne d'intégration complète et CI (décision de l'utilisateur), gitleaks, serveur SMTP réel (TLS, authentification), arrêt brutal d'un hôte pendant un traitement ou un envoi, charge, migrations sur une base volumineuse, images Docker, web. Les mutations décrites dans la note n'ont pas été rejouées.

## Points

### REV-01-038 - Un ancien prestataire le reste définitivement et est désactivé sans préavis

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Infrastructure/ProviderAssignments.cs:13-16` ; effets dans `Infrastructure/ExpiryStore.cs:82-96`, `Application/Jobs/NotifyProviderExpiryHandler.cs:34-41` et `Application/Users/UpdateUserHandler.cs:178-184`
- **Référence** : RG-023 (préavis de 30 jours, date de fin d'un prestataire) ; RG-018
- **Constat** (démontré) : la protection repose sur l'historique des affectations, que rien ne modifie. Trois conséquences :
  - la date de fin ne peut plus être retirée, même par un `national-admin` ; réattribuer le rôle puis le révoquer à la main n'y change rien ;
  - le compte est désactivé à cette date alors qu'il n'est plus prestataire ;
  - aucun préavis ne part, car il exige un rôle prestataire **en cours**, alors que la désactivation n'exige qu'un rôle **passé**.

  La note signale la date non retirable, mais ni l'absence de préavis ni l'absence de tout recours. RG-023 ne décrit pas cette persistance.
- **Scénario** : un agent d'un prestataire est recruté comme validateur. Son rôle prestataire a pris fin par échéance, son compte finit au 30 juin. Le 30 juin, il est désactivé sans avertissement. Le `national-admin` peut seulement repousser la date, indéfiniment. L'absence de préavis touche aussi un prestataire resté tel, si son rôle finit avant son compte.
- **Correction attendue** : après décision de l'utilisateur (question 1), écrire la règle dans RG-023, puis l'appliquer avec le même critère pour la protection, le préavis et la désactivation. Au minimum, tout compte que le traitement va désactiver reçoit le préavis, et un `national-admin` peut mettre fin à la qualité de prestataire.
- **Vérification** : test du scénario : préavis reçu ou compte non désactivé, selon la règle ; date retirable une fois la qualité levée. `No_provider_notice_for_an_inactive_account_or_without_a_current_provider_role` est à revoir pour le rôle échu.
- **Décision** : Corrigé (option A). `US014_Removing_the_end_date_ends_the_provider_status` et préavis après rôle échu ; mutations M38a, M38b détectées.

### REV-01-039 - Un refus du relais est traité comme une adresse invalide

- **Gravité** : Majeur
- **Emplacement** : `realisation/src/backend/src/Modules/Notification/Pnmt.Notification/Infrastructure/SmtpEmailSender.cs:96-103`
- **Référence** : RG-252 (notifications obligatoires) ; Guide A11 (« refus définitif de l'**adresse** ») ; plan, tâche 12, étape 3 (reprises puis `.dlq`)
- **Constat** (démontré) : le commentaire annonce qu'un refus de relais est retenté puis placé en file de rejet. C'est faux si le serveur répond `550` au destinataire, par exemple `550 5.7.1` : le code ne regarde que le code à trois chiffres. L'envoi passe à `failed`, le message est acquitté et rien ne permet de le rejouer. Seuls des journaux d'erreur restent, qui accusent l'adresse.
- **Scénario** : l'adresse IP du worker change et le relais la refuse pendant une nuit. Tous les préavis de cette nuit sont perdus : la tâche 13 les a marqués comme publiés et ne les émettra plus.
- **Correction attendue** : n'abandonner que sur un code étendu désignant la boîte (`5.1.x`, éventuellement `5.2.1`). Un `550` avec `5.7.x`, ou sans code étendu, suit la politique de reprise puis la file de rejet. Ne pas recopier la réponse du serveur dans l'exception ni dans les journaux.
- **Vérification** : `550 5.7.1` : six essais puis `.dlq` ; `550 5.1.1` : un seul essai, comme aujourd'hui.
- **Décision** : Corrigé. `SmtpRefusalTests` ; `550 5.7.1` et `550` : six essais puis `.dlq` ; M39 détectée.

### REV-01-040 - Aucun test ne relie les traitements quotidiens aux courriels

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Access/JobsTests.cs` (`An_expired_assignment_is_revoked_once_and_can_be_granted_again`) ; `Notification/NotificationTests.cs`
- **Référence** : note, « Effets sur la suite » (« passer `scopeUnitId` à `PublishAsync` ») ; CT-01-058 et CT-01-075
- **Constat** (démontré par mutation) : `JobsTests` s'arrête à l'événement et `NotificationTests` publie des événements fabriqués. Retirer `scopeUnitId` de la révocation pour échéance ne fait échouer aucun test, alors que le nom de l'unité disparaîtrait du courriel. Le texte « échéance atteinte » n'est vérifié nulle part. Le comportement actuel est correct (sonde).
- **Correction attendue** : un test qui part d'une affectation échue et d'un prestataire à 30 jours, laisse le worker exécuter ses tâches et lit les deux courriels reçus.
- **Vérification** : la mutation ci-dessus est détectée.
- **Décision** : Corrigé. `Expired_role_email_gives_the_end_date` ; `scopeUnitId` retiré : le test échoue (M40).

### REV-01-041 - `Scheduled_retry_waits_for_a_background_worker` ne prouve pas ce que son nom annonce

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/tests/Pnmt.IntegrationTests/Notification/NotificationFailureTests.cs:72-105` ; `NotificationApiFixture.cs:155-175`
- **Référence** : Guide A14 ; consommation réservée au profil `background`
- **Constat** (par lecture) : la configuration de la fixture donne MailHog à tous les hôtes, API et profil `ocr` compris. Si l'un d'eux exécutait la reprise, elle réussirait :
  - le journal « SMTP is not configured » ne peut pas apparaître ;
  - le compteur du serveur factice, déjà quitté, ne peut pas augmenter ;
  - l'attente finale de l'état `sent` serait satisfaite.

  Le comportement réel est correct : ma sonde montre que l'API laisse la reprise en attente. La sonde n'a pas couvert le profil `ocr`.
- **Correction attendue** : avant de démarrer le dernier worker, vérifier que l'envoi n'est pas `sent` et qu'aucun courriel n'est reçu.
- **Vérification** : le test échoue si l'API est démarrée avec le profil de consommation.
- **Décision** : Corrigé. API en consommation : `Scheduled_retry_waits_for_a_background_worker` échoue (M41).

### REV-01-042 - Une échéance ancienne est annoncée comme un retrait récent

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Infrastructure/ExpiryStore.cs:38-45` ; `Application/Jobs/RevokeExpiredAssignmentHandler.cs:35-42`
- **Référence** : RG-250 ; plan, tâche 13
- **Constat** (démontré) : la première exécution révoque toutes les affectations échues, sans limite d'ancienneté, et chacune produit un courriel obligatoire. Un compte désactivé dont le rôle a pris fin il y a trois ans reçoit « Le rôle vous a été retiré », sans date et avec un lien qu'il ne peut pas ouvrir. La note ne signale ce rattrapage que pour les affiliations, dont l'événement n'est pas consommé.
- **Scénario** : reprise de comptes existants, ou worker arrêté longtemps : une vague de courriels part en une nuit, sans rapport avec un fait récent. Aucun environnement n'est déployé à ce jour, d'où Mineur.
- **Correction attendue** : après décision (question 2), indiquer la date d'échéance dans le courriel et ne pas écrire pour une échéance ancienne ou un compte arrêté. À défaut, documenter l'effet dans la note.
- **Vérification** : affectation échue depuis longtemps : révoquée et auditée, sans courriel.
- **Décision** : Corrigé (option B : toujours écrire, avec la date de fin). `Expired_role_email_gives_the_end_date`, affectation échue depuis trois ans sur compte désactivé comprise ; M42 détectée.

### REV-01-043 - Un élément en échec durable ajoute 96 entrées d'audit par jour

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Scheduling/DailyJob.cs:23` et `:136-160`
- **Référence** : Sécurité §10 (journal en ajout seul, conservé 1 an puis 5 ans)
- **Constat** (par lecture ; l'entrée `failed` par essai est confirmée par `A_failed_run_is_retried_by_the_host_which_keeps_running`) : la reprise a lieu toutes les 15 minutes, sans espacement ni limite. Chaque essai d'un élément en échec ajoute une entrée qui ne peut pas être supprimée. La note le mentionne sans chiffrer l'effet.
- **Scénario** : dix lignes que la base refuse, sans intervention pendant un week-end : près de 2 000 entrées identiques, et autant d'erreurs dans les journaux.
- **Correction attendue** : espacer les reprises (par exemple 15 min, 1 h, puis 4 h), avec retour au rythme normal à l'échéance suivante.
- **Vérification** : test du délai après plusieurs échecs consécutifs.
- **Décision** : Corrigé. `Retries_of_a_failing_job_are_spaced_and_never_pass_the_next_deadline` ; M43 détectée.

### REV-01-044 - Un worker de production peut envoyer sans chiffrement

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Notification/Pnmt.Notification/Infrastructure/SmtpOptions.cs:18-36`
- **Référence** : `local-onboarding.md` (« `None` (développement seulement) ») ; Guide A13
- **Constat** (par lecture) : rien n'applique cette restriction. `None`, ou une valeur opportuniste comme `Auto` et `StartTlsWhenAvailable`, passe le contrôle de démarrage dans tout environnement. Adresses, motifs de refus et mot de passe SMTP pourraient circuler en clair.
- **Correction attendue** : hors `Development` et `Test`, n'accepter que `StartTls` et `SslOnConnect` ; refuser partout un identifiant avec `None`.
- **Vérification** : compléter `Background_worker_does_not_start_without_the_delivery_configuration`.
- **Décision** : Corrigé. `Background_worker_does_not_start_without_encryption` ; M44 détectée.

### REV-01-045 - La note contient des consignes périmées

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-01.md:607` et `:699`
- **Référence** : CLAUDE.md (décisions et écarts consignés)
- **Constat** (par lecture) : « La purge n'est pas planifiée » et « DAT §8.2 à compléter » sont démentis par la section « fusion », plus bas. Un lecteur de la seule tâche 12 croira la purge à faire.
- **Correction attendue** : marquer ces deux lignes comme faites à la fusion.
- **Vérification** : relecture.
- **Décision** : Corrigé (orchestrateur) : les deux lignes renvoient à la fusion.

## Questions à trancher par l'utilisateur

1. **Fin de la qualité de prestataire** (REV-01-038) : quand un compte cesse-t-il d'être prestataire ? Recommandation : par un acte explicite d'un `national-admin`, et jamais par la seule échéance du rôle. La protection contre un `institution-admin` est ainsi conservée. Dans l'attente, tout compte qui sera désactivé reçoit le préavis.
2. **Échéances anciennes** (REV-01-042) : faut-il écrire au titulaire quand l'échéance date de plus de quelques jours, ou quand son compte est arrêté ? Recommandation : non dans les deux cas.

## Points vérifiés sans remarque

- **Courriels** :
  - destinataires conformes à la matrice RG-250 ; préférence relue à l'envoi pour le seul courriel facultatif ;
  - clé unique et verrou de ligne : un envoi par événement, gabarit et destinataire ; le doublon résiduel, inhérent à SMTP, est documenté ;
  - objets constants et adresse analysée par MailKit : pas d'injection d'en-tête ; corps en texte brut ;
  - dates exactes : dernier jour inclus pour un rôle ou une affiliation, premier jour sans droits pour un compte prestataire ;
  - ni adresse ni motif dans messages, table, exceptions et journaux (tests présents, relus et rejoués).
- **Files** : quorum, `.dlq` comprises ; écoutées par le seul profil `background`.
- **Traitements** :
  - bornes de dates cohérentes avec `IsUsableOn` et `IsActiveOn` ; rattrapage avant et après 01:00 ;
  - verrou consultatif entre instances ; un arrêt demandé laisse le jour non marqué (par lecture) ;
  - verrou de `updateUser`, `assignRole` et `revokeRole` repris avant toute lecture ; verrou des affiliations partagé avec la connexion ;
  - une connexion simultanée peut faire échouer une désactivation par conflit de version ; elle est reprise 15 minutes plus tard, et les droits sont déjà fermés par la date (par lecture).
- **Droits** : désactivation automatique non levable par un établissement ; cache du sujet invalidé après validation ; recopie Keycloak demandée dans la transaction ; connexion refusée sur un Keycloak réel.
- **RG-027 et `--bootstrap-admin`** (par lecture) : une affectation `national-admin` datée n'était déjà pas comptée parmi les permanentes ; sa révocation à l'échéance ne réduit donc pas le nombre exigé. `--bootstrap-admin` ne redevient possible que s'il ne reste aucune affectation, ce qui rend un recours à une plateforme sans administrateur ; il exige un accès au serveur.
- **Migrations** (par lecture) : ajouts seulement, colonne `date[]` avec valeur par défaut, retour arrière fourni. Les lectures quotidiennes parcourent la clé primaire par lots ; pas d'index sur les dates de fin, acceptable pour une exécution par nuit. La purge a son index.
- **Configuration** : SMTP et liens exigés du seul profil `background` au démarrage.
- **Contrat, règles, DAT, guide, recette et matrice** : cohérents avec le code, sauf RG-023 (REV-01-038) et Guide A11 (REV-01-039).
- **Secrets et données personnelles** : aucun relevé dans les fichiers relus ; données d'essai fictives.
