# Iteration 01 - Groupe 2 (taches 5 a 8) - Revue 2

- **Base** : `f6860c826eb3922134ce49364b9e8e642e7ebc47` (travail non commité : `git diff f6860c8` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-25. Contre-revue de `iteration-01-g2-revue-1.md`, produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (aucun bloquant ni majeur ; 3 points mineurs nouveaux)

## Synthèse

Les dix points de la revue 1 sont levés. Une commande qui renvoie un `Result` en échec n'écrit plus rien et ne publie plus rien, et le journal d'audit dit vrai pour toute commande à un seul handler. Le cas qui motivait REV-01-011, un établissement créé par `IUnitTree` puis un refus dans le même handler, ne laisse ni unité ni ligne de fermeture.

Les trois points nouveaux sont mineurs et concernent les limites de cette correction : deux handlers pour une même commande, une commande appelée depuis une autre, et un garde-fou sans test. Aucun module livré n'est dans ces cas. Mieux vaut traiter 021 et 022 avant la Task 9.

### État des points de la revue 1

| Point | Statut | Preuve |
|---|---|---|
| REV-01-011 | Levé | Démontré : tests du dépôt et sondes ci-dessous |
| REV-01-012 | Levé | Démontré : test de course (refus à 60 s) et de borne de lecture. Textes corrigés |
| REV-01-013 | Levé | Démontré : `Unverified_email_gives_no_profile_and_does_not_reserve_the_address` |
| REV-01-014 | Levé | Démontré : `National_administrator_cannot_be_stored_with_a_scope`. Contrainte présente dans la configuration, la migration et l'instantané |
| REV-01-015 | Levé | Démontré : `Second_writer_of_the_same_version_gets_412_concurrency_stale` |
| REV-01-016 | Levé | Démontré : `Deactivation_before_a_future_start_ends_on_the_start_date` |
| REV-01-017 | Levé | Démontré : `Sector_is_stored_under_its_contract_code`, lecture SQL de la colonne |
| REV-01-018 | Levé | Les trois noms cités existent dans `AuditTrailTests.cs` ; dossiers livrés à jour |
| REV-01-019 | Levé | Démontré : champs de chaque événement comparés au catalogue ; champ renommé, manquant ou en trop détecté |
| REV-01-020 | Levé | Par lecture : A1, A2, A4, A6 et A9 cohérents avec le code. Le choix fait pour A2 reste à valider par l'utilisateur, comme la note l'indique |

### Validations rejouées par le relecteur

| Commande | Résultat |
|---|---|
| `dotnet build realisation/src/backend/Pnmt.sln -c Release` (Windows) | 0 avertissement, 0 erreur (compilation incrémentale) |
| `dotnet format … --verify-no-changes` (Windows) | code 0 |
| `dotnet test … -c Release --no-build --filter "Category!=Integration"` (Windows) | 570 réussis sur 570 (5 + 39 + 235 + 32 + 39 + 220) |
| `dotnet build … -c Release` (WSL2, SDK 10.0.403, copie neuve sans `bin` ni `obj`) | 0 avertissement, 0 erreur |
| `dotnet test … -c Release --no-build --filter "Category=Integration"` (même copie) | 125 réussis sur 125, 2 min 6 s |

Ces chiffres confirment ceux de la note (570 et 125).

### Sondes du relecteur

Ajoutées à la seule copie WSL, supprimée ensuite. « Refusée » : le handler renvoie un `Result` en échec.

| Sonde | Résultat observé |
|---|---|
| Établissement créé par `IUnitTree`, puis commande refusée ; même nom repris ensuite | 0 unité, 0 ligne de fermeture, audit `failed` ; la reprise réussit |
| Retour `(Result, message, OutgoingMessages)` | Refusée : rien. Acceptée : une ligne, deux messages |
| Message planifié (`ScheduleAsync`), avec et sans base de données | Refusée : jamais émis. Acceptée : émis une fois |
| Commande auditée reçue par une file locale durable, refusée | Une tentative, aucune ligne ni événement, une entrée `failed`, message `Handled`, aucun rejet |
| Refus puis succès sur le même bus | Le succès écrit et publie normalement |
| Commande interne refusée, commande appelante acceptée | Seule l'appelante écrit |
| Commande interne acceptée, commande appelante refusée | Écritures et messages internes conservés : REV-01-022 |
| Deux handlers pour une commande, un seul refuse | Réponse ou audit faux : REV-01-021 |
| `[Transactional]` sur une commande qui renvoie un `Result` | Démarrage refusé avec un message clair : REV-01-023 |

**Non vérifié** : CI GitHub Actions, gitleaks, licences et vulnérabilités des paquets, images Docker, Compose local, Valkey avec mot de passe ou TLS, charge, arrêt brutal d'un hôte, échec du `ROLLBACK` lui-même. Les mutations décrites dans la note n'ont pas été rejouées.

## Points

### REV-01-021 — Deux handlers pour une même commande faussent la réponse ou l'audit

- **Gravité** : Mineur
- **Emplacement** : `realisation/src/backend/src/BuildingBlocks/Pnmt.Infrastructure.Common/Messaging/ResultRollbackPolicy.cs:30-37` ; `Auditing/AuditPolicy.cs:29-36`
- **Référence** : REV-01-011 ; Guide A4 (« un fichier par cas d'usage ») ; Sécurité §10
- **Constat** : démontré. Wolverine réunit dans une même chaîne tous les handlers d'un type de message.
  - Le premier refuse, le second réussit : tout est annulé, mais l'appelant reçoit un **succès**. L'audit porte bien `failed`.
  - Le premier réussit, le second refuse : tout est annulé et l'appelant reçoit l'échec, mais **aucune entrée d'audit** n'est écrite. L'audit ne lit que le premier résultat, et son entrée `success` est abandonnée avec les autres messages.

  Aucun module n'a deux handlers pour une commande aujourd'hui ; il suffirait d'un doublon involontaire, que rien ne signale.
- **Correction attendue** : refuser au démarrage une chaîne qui produit plus d'un `Result`, comme pour `[Transactional]`.
- **Vérification** : test de démarrage avec deux handlers pour une même commande : exception qui nomme la commande.
- **Décision** : A corriger

### REV-01-022 — Une commande appelée depuis une autre n'est pas annulée avec elle

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Guide-Conception-Technique.md:142` ; `Auditing/AuditContext.cs:37-38` (commentaire « n'a rien changé »)
- **Référence** : REV-01-011 ; note de réalisation, « Groupe 2 — revue 1 », Limites
- **Constat** : démontré. Un handler appelle une autre commande par `IMessageBus.InvokeAsync`, puis renvoie un échec : les trois lignes de la commande interne restent en base et ses messages partent, alors que l'entrée d'audit de l'appelante porte `failed`. C'est le fonctionnement normal de Wolverine, chaque appel ayant sa transaction. La note l'évoque de façon générale (« un autre contexte »), mais le Guide, que suivront les tâches 9 à 11, ne cite que Keycloak et S3.
- **Correction attendue** : ajouter ce cas à la limite du Guide A4 : ne pas appeler une commande depuis un handler, ou le faire en sachant que son effet est définitif. Ajuster le commentaire d'`AuditContext`.
- **Vérification** : relecture du Guide.
- **Décision** : A corriger

### REV-01-023 — Le refus de `[Transactional]` au démarrage n'a pas de test

- **Gravité** : Mineur
- **Emplacement** : `Messaging/ResultRollbackPolicy.cs:39-45` ; `tests/Pnmt.IntegrationTests/Platform/RollbackOnFailureTests.cs`
- **Référence** : Guide A4 (« `[Transactional]` est refusé au démarrage ») ; note, Limites
- **Constat** : le garde-fou fonctionne (démontré par une sonde), mais aucun test du dépôt ne l'exerce. S'il disparaissait, une commande marquée `[Transactional]` pourrait de nouveau enregistrer malgré un échec, sans alerte.
- **Correction attendue** : test de démarrage, commun avec celui de REV-01-021.
- **Vérification** : retirer le contrôle fait échouer le test.
- **Décision** : A corriger

## Points vérifiés sans remarque

**Démontrés par exécution**
- Annulation d'un `SaveChanges` déjà fait, d'un SQL direct, d'un changement suivi, d'un événement et d'un message local ; témoin accepté complet dans chaque cas.
- Commande sans base de données : messages abandonnés sur refus, émis sur succès.
- Commande reçue de RabbitMQ et refusée : acquittée une fois, sans rejeu ni file de rejet.
- Exceptions du handler, à l'enregistrement et au commit : rien d'écrit, une seule entrée `failed`.
- Ordre de la chaîne générée : transaction, validation, audit, handler, annulation si échec, sinon enregistrement et commit, puis trace du refus.

**Vérifiés par lecture**
- Source de Wolverine 6.68.4 : `ClearAllAsync` vide les messages en attente et planifiés, puis annule la transaction ; les messages en cascade sont mis en file avant les post-traitements ; les politiques s'appliquent aussi aux handlers rattachés à une file précise.
- Appel d'une commande à travers RabbitMQ avec attente de réponse : la branche correspondante de `ResultRollback` n'est couverte par aucun test. Aucun usage prévu par l'architecture. En sonde, cet appel expire que la commande réussisse ou échoue : ce n'est pas un effet de la correction.
- Migration initiale d'Access modifiée avant toute livraison ; secteur corrigé sans changement de schéma.
- Note de réalisation à jour, limites comprises ; aucun secret ni donnée personnelle réelle relevé dans les fichiers ajoutés.
