# Iteration 01 - Groupe 4 (taches 12 et 13) - Revue 2

- **Base** : `0cd31f0` (travail non commité : `git diff 0cd31f0` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-28. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (0 bloquant, 0 majeur, 2 mineurs)

## Synthèse

Les huit points de la revue 1 (REV-01-038 à 045) sont corrigés, et je n'ai pas trouvé de régression dans le code touché. L'extension du préavis aux comptes suspendus, qui n'avait pas encore été exécutée, est maintenant prouvée jusqu'au courriel reçu.

Restent deux points mineurs, de texte : des commentaires et une ligne de note périmés, et une formulation inexacte dans le courriel envoyé à un prestataire suspendu. Ils ne demandent pas de troisième tour.

La campagne d'intégration complète et la CI restent à passer avant le groupe 5.

**Validations rejouées par le relecteur**

| Commande | Résultat |
|---|---|
| `dotnet build … -c Release --no-incremental` (Windows) | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` (Windows) | code 0 |
| `dotnet test … --filter "Category!=Integration"` (Windows) | 618 réussis sur 618 |
| Tests d'intégration ciblés (WSL2, copie neuve) : `Notification`, `Access`, `ExpiredProviderTests`, `HostTopologyTests`, `MigrationTests` | 151 réussis sur 151 |
| `npx @redocly/cli lint docs/api-reference/openapi.yaml` | valide, 27 avertissements (inchangé) |
| `schema.d.ts` régénéré hors du dépôt, puis comparé | identique |

La note annonce 164 tests ciblés, avant l'ajout du test du compte suspendu. L'écart avec 151 vient du filtre : le mien exclut les 14 tests sans conteneur (`SmtpRefusalTests`, `RoleRevokedCompatibilityTests`), déjà comptés dans les 618.

**Sonde et mutations du relecteur**, faites dans la seule copie WSL2, supprimée ensuite :

| Essai | Résultat |
|---|---|
| Sonde : `ExpiryMailTests` avec le prestataire suspendu | Réussi : un seul courriel de préavis reçu après deux exécutions |
| Mutation : `ProvidersToNotifyAsync` limité aux comptes actifs | Détectée par `A_suspended_provider_is_noticed_like_an_active_one` |
| Mutation : `NotifyProviderExpiryHandler` limité aux comptes actifs | Détectée par le même test |

**Non vérifié** : campagne d'intégration complète et CI (décision de l'utilisateur), serveur SMTP réel (TLS, authentification, forme réelle des codes étendus), gitleaks, licences et vulnérabilités (non rejouées), images Docker, reste du web, charge, plusieurs instances réelles. Les mutations M38a à M44 de la note n'ont pas été rejouées : leurs tests ont été relus et passent.

## Suivi de la revue 1

| Point | État | Preuve |
|---|---|---|
| REV-01-038 | Corrigé | Un seul critère, `MakingProvider`, sert à la protection, au préavis, à la désactivation et à l'annuaire. Retrait par le `national-admin` : `422` si le rôle est en cours, sinon accepté et tracé (`providerEndedOn` avant et après) ; `403` pour l'établissement. Une nouvelle attribution refait un prestataire, même le jour du retrait. `US014_Removing_the_end_date_ends_the_provider_status`, `A_provider_whose_role_has_expired_is_still_warned_before_being_disabled` |
| REV-01-039 | Corrigé | Abandon sur les seuls codes du Guide A11, lus en tête de réponse ; `550 5.7.1` et `550` : six essais, puis `.dlq` ; `550 5.1.1` : un essai. Réponse du serveur absente de l'exception ; adresse absente des journaux et de la file de rejet. `SmtpRefusalTests`, `NotificationFailureTests` |
| REV-01-040 | Corrigé | `Expired_role_email_gives_the_end_date` part des données, laisse le worker exécuter ses tâches et lit les courriels reçus, nom de l'unité compris |
| REV-01-041 | Corrigé (par lecture, test rejoué) | Avant le dernier worker, le test vérifie que l'envoi n'est pas `sent` et qu'aucun courriel n'est reçu |
| REV-01-042 | Corrigé, selon la décision de l'utilisateur | `endDate` rempli pour `expired`, facultatif au catalogue et dans le code ; courriel daté, y compris pour une échéance de trois ans sur un compte désactivé ; message sans `endDate` toujours lu |
| REV-01-043 | Corrigé | Reprises à 15 min, 1 h, puis 4 h, bornées par 01:00 ; remise à zéro au succès et à chaque échéance. `Retries_of_a_failing_job_are_spaced_and_never_pass_the_next_deadline` |
| REV-01-044 | Corrigé | Hors `Development` et `Test`, seuls `StartTls` et `SslOnConnect` démarrent ; identifiant avec `None` refusé partout. Huit cas de `NotificationStartupTests` |
| REV-01-045 | Corrigé (par lecture) | Les deux lignes de la note renvoient à la fusion |

## Points

### REV-01-046 - Des commentaires et une ligne de note décrivent l'ancienne règle

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Access/Pnmt.Access/Application/Jobs/IExpiryStore.cs:32` ; `Application/Users/IUserAccounts.cs:29-32` (même module) ; `realisation/docs/implementation-notes/iteration-01.md:655`
- **Référence** : RG-023 ; CLAUDE.md (décisions et écarts consignés)
- **Constat** (par lecture) :
  - `ProvidersToNotifyAsync` est décrit comme rendant les « comptes actifs », alors que les comptes suspendus sont compris ;
  - `IsProviderAsync` est décrit comme ne retenant que l'affectation non révoquée, alors qu'une affectation révoquée pour échéance compte aussi et que le retrait de la date de fin met fin à cette qualité ;
  - la note indique encore « compte `active` » pour le destinataire du préavis, ce que contredit son complément de la ligne 602.
- **Correction attendue** : « comptes non désactivés » dans `IExpiryStore` et dans la note ; dans `IUserAccounts`, renvoyer au critère de `ProviderAssignments`.
- **Vérification** : relecture.
- **Décision** : Corrigé (orchestrateur) : les trois textes décrivent la règle actuelle.

### REV-01-047 - Le préavis annonce un « dernier jour d'accès » à un prestataire suspendu

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/Modules/Notification/Pnmt.Notification/Templates/EmailTemplates.cs:68-69`
- **Référence** : RG-023 (préavis au titulaire « même suspendu »)
- **Constat** (démontré) : le compte suspendu reçoit le même texte que le compte actif : « à partir de cette date, il n'ouvre plus aucun droit. Dernier jour d'accès : … ». Or il n'a déjà plus accès. L'envoi lui-même est conforme à la décision de l'utilisateur ; seule la formulation est en cause.
- **Scénario** : un prestataire suspendu lit qu'il a accès jusqu'à la veille de la date de fin, ne parvient pas à se connecter et sollicite l'administrateur.
- **Correction attendue** : un texte vrai dans les deux cas, par exemple « Dernier jour de validité du compte : … », sans parler d'accès.
- **Vérification** : adapter les textes attendus dans `ExpiryMailTests` et `NotificationTests`.
- **Décision** : Corrigé (orchestrateur) : « Dernier jour de validité du compte », textes attendus alignés dans les deux tests.

## Points vérifiés sans remarque

- **Fin de la qualité de prestataire** : lecture et écriture sous le verrou commun à `updateUser`, `assignRole` et `revokeRole` ; une date reposée ensuite sur le compte ne le refait pas prestataire.
- **Migration `AddProviderEndedOn`** : une colonne facultative, retour arrière fourni.
- **Compte suspendu** : préavis unique par date ; compte désactivé et rôle révoqué à la main sans préavis ; désactivation à la date de fin inchangée.
- **Tâches quotidiennes** : une attente sur le verrou d'une autre instance reste à 15 minutes et ne compte pas comme un échec.
- **Tests ajustés** : les trois modifications signalées dans la note suivent la règle modifiée ou renforcent le test ; le retrait de date qui n'attend plus `422` est couvert par le test US014.
- **Contrats et documents** : RG-023, RG-250, Guide A11, catalogue, `openapi.yaml`, DAT §8.2, CT-01-073, 075, 077 et 078, matrice et `local-onboarding.md` sont cohérents avec le code.
- **Secrets et données personnelles** : aucun relevé dans les fichiers relus ; données d'essai fictives.
