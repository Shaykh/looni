# Iteration 01 - Groupe 1 (taches 1 a 4) - Revue 2

- **Base** : `51cb1053ffa488f04e9f0408720524278b855836` (travail non commité : `git diff 51cb105` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-25. Contre-revue de `iteration-01-g1-revue-1.md`, produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Conforme** (aucun bloquant ni majeur ; 3 points mineurs nouveaux)

## Synthèse

Les sept points de la revue 1 sont levés. Le contournement de la MFA par la boîte aux lettres n'est plus reproductible : après réinitialisation d'un compte `national-admin` enrôlé, la session porte `acr=pwd` et `acr_values=mfa` redemande le mot de passe, puis le code du facteur d'origine. Aucune régression n'a été trouvée.

Les trois points nouveaux sont mineurs. Aucun ne permet d'obtenir `acr=mfa`.

### État des points de la revue 1

| Point | État | Preuve |
|---|---|---|
| REV-01-001 | Levé | Flux `reset-credentials-pnmt` sans étape OTP, lié au realm. Sonde du relecteur sur `national-admin`, avec et sans `acr_values=mfa` : un seul TOTP après l'opération, suppression du facteur soumise à l'OTP. Avec le flux intégré, les deux cas du test échouent |
| REV-01-002 | Levé | Realm dégradé sur une copie : `loa-max-age` à 300, politique sans `notUsername` ni `notEmail`, blocage de 30 à 60 s. Chaque dégradation fait échouer le test qui lui correspond |
| REV-01-003 | Levé | DAT §8.2 conforme à Sécurité §3.1 |
| REV-01-004 | Levé | `id` fixe honoré à l'import ; `validator` attribué avec le seul jeton de `pnmt-api-admin`, droits inchangés. Sans cet `id`, le test échoue |
| REV-01-005 | Levé | `x-abac` de `assignRole` et `revokeRole` complétés ; lint valide, `schema.d.ts` inchangé |
| REV-01-006 | Levé | Valeur `updated` définie pour `updateAffiliation` |
| REV-01-007 | Levé | Guide A8 : exigence unique `RequireUsableRole`, cohérente avec Sécurité §9 et DAT §12 |

### Validations rejouées

| Commande | Résultat |
|---|---|
| `dotnet build Pnmt.sln -c Release` | 0 avertissement, 0 erreur |
| `dotnet format … --verify-no-changes` | code 0 |
| `dotnet test … --filter "Category!=Integration"` | 245 réussis (5 + 29 + 190 + 21) |
| `dotnet test … --filter "Category=Integration"` (WSL2, copie jetable) | 33 réussis sur 33, dont 27 `Identity` |
| `Identity` sur realm dégradé (copie jetable) | 7 échecs sur 27, tous attendus |
| `npx @redocly/cli@2.99.0 lint docs/api-reference/openapi.yaml` | valide, 29 avertissements |
| `pnpm gen:api`, `lint`, `format:check`, `typecheck`, `test`, `build` | code 0 ; 13 tests ; `schema.d.ts` inchangé (même SHA-1) |

Le realm dégradé cumulait cinq modifications en une seule exécution : les trois de REV-01-002, le retrait de `resetCredentialsFlow` et celui de l'`id` de `pnmt-api`.

Non vérifié : CI GitHub Actions, gitleaks, démarrage du Compose, navigateur réel et application TOTP sur téléphone, ouverture d'un lien après 30 minutes, retrait du facteur dans la console Keycloak (CT-01-050).

## Points

### REV-01-008 — Une session par mot de passe peut ouvrir l'enregistrement d'autres facteurs

- **Gravité** : Mineur
- **Emplacement** : `docs/keycloak/realm-pnmt-dev.json` (aucun `requiredActions` déclaré, les actions intégrées restent actives) ; `docs/keycloak/README.md` (« Réinitialisation du mot de passe »)
- **Référence** : RG-021 (« ne peut être ni remplacé ni ajouté par ce lien »)
- **Constat** : sur un compte déjà enrôlé, après réinitialisation puis connexion par mot de passe seul, `kc_action=webauthn-register` et `kc_action=CONFIGURE_RECOVERY_AUTHN_CODES` affichent leur page d'enregistrement sans demander l'OTP. `CONFIGURE_TOTP` et `delete_credential` le demandent bien. L'enregistrement n'a pas été mené à son terme. **Sans effet sur `acr`** dans le realm livré : le niveau 2 n'accepte que `auth-otp-form`. Le risque apparaîtrait si WebAuthn ou les codes de secours étaient ajoutés au niveau 2.
- **Correction attendue** : désactiver ces deux actions dans le realm, puisqu'elles ne servent pas en 01. À défaut, consigner la limite dans le README et la note : ne pas étendre le niveau 2 sans traiter ce cas.
- **Vérification** : les deux `kc_action` n'affichent plus de page d'enregistrement, et l'import garde actives les autres actions (`UPDATE_PASSWORD`, `VERIFY_EMAIL`, `CONFIGURE_TOTP`) ; ou limite consignée.
- **Décision** : A corriger

### REV-01-009 — La limite décrite en Sécurité §11 omet le retrait par un administrateur

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Securite.md:287`
- **Référence** : RG-019, RG-021
- **Constat** : la limite ne cite que le compte qui « n'a jamais enrôlé de facteur ». Un compte dont l'administrateur vient de retirer le facteur est dans la même situation jusqu'au nouvel enrôlement : l'accès à sa boîte aux lettres suffit alors à en enregistrer un. La procédure de `recette.md` (Task 17) s'appuiera sur ce texte.
- **Correction attendue** : écrire « tant qu'un compte n'a pas de facteur enrôlé (jamais enrôlé, ou facteur retiré) » et recommander un nouvel enrôlement immédiat par le titulaire. La décision de l'utilisateur n'est pas remise en cause.
- **Vérification** : relecture de Sécurité §11.
- **Décision** : A corriger

### REV-01-010 — Reports documentaires incomplets après les corrections

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/recette/iteration-01.md:529` et `:582` ; `planning/iteration-01-referentiel-identite.md:395-397` ; `PNMT-CI-Guide-Conception-Technique.md:3` ; `PNMT-CI-Securite.md:3`
- **Référence** : note, Task 3 (« alignés sur le code à chaque groupe ») ; `PNMT-CI-Securite.md` §9
- **Constat** :
  1. CT-01-040 ne cite pas `US008_registration_refuses_the_email_as_password` et ne prévoit pas le cas du courriel ; CT-01-044 ne cite pas `US009_lockout_starts_at_five_failures_and_lasts_from_1_to_15_minutes`.
  2. L'identifiant fixe de `pnmt-api`, nécessaire à la recopie des rôles, est décrit dans le README et la note, mais pas dans la Task 10 du plan.
  3. Les en-têtes de version ne mentionnent ni A8 (Guide) ni la perte du second facteur (Sécurité §11).
- **Correction attendue** : compléter ces trois reports.
- **Vérification** : relecture ; le cahier reste à 71 CT.
- **Décision** : A corriger

## Points vérifiés sans remarque

- **Flux de réinitialisation** : lien de 30 minutes à usage unique, message neutre et changement du mot de passe sans second facteur toujours verts ; l'ancien mot de passe est refusé.
- **Suppression du second facteur** : `kc_action=delete_credential` depuis une session par mot de passe demande l'OTP.
- **Helpers de test** : `EnrolNewDeviceAsync` et `EnrolTotpAsync`, dans `KeycloakBrowser`, servent aux deux classes sans copie restante ; tests existants verts.
- **RG-021, Sécurité §11, README Keycloak, plan (Tasks 16 et 17)** : cohérents avec la décision de l'utilisateur.
- **Recette** : 71 CT numérotés sans trou, 57 automatiques et 14 manuels ; 44 critères ; correspondance exacte entre le cahier et la matrice dans les deux sens, contrôlée par script. Aucun numéro de CT cité hors du dossier de recette.
- **Note** : comptes exacts (27 `Identity`, 33 d'intégration, 245 hors intégration) ; les 20 et 26 tests de la section Task 4 décrivent l'état avant la revue 1.
- **Dépôt** : fins de ligne LF, aucun `.env` suivi ; l'`id` de `pnmt-api` n'est pas un secret.
