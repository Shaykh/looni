# Configuration Keycloak de développement

`realm-pnmt-dev.json` est importé par le Keycloak local (`realisation/infra/local-dev`, option `--import-realm`), avec `password-blacklist.txt` monté dans `data/password-blacklists/`. L'import est ignoré si le realm existe déjà : après une modification, supprimer le realm `pnmt` puis redémarrer Keycloak.

- **Aucun secret ni utilisateur humain** n'est versionné : Keycloak génère les secrets des clients confidentiels (`pnmt-portal`, `pnmt-partner-demo`) à l'import ; celui de `pnmt-api-admin` est lu dans la variable `PNMT_KC_ADMIN_CLIENT_SECRET`. Le seul utilisateur déclaré est le compte de service de ce client ; les comptes de démonstration sont créés par la commande `Pnmt.Api --seed-demo` (itération 01), refusée si `Pnmt:Seed:Enabled` n'est pas vrai, avec des mots de passe lus dans les variables d'environnement `PNMT_SEED_NATIONAL_ADMIN_PASSWORD` et `PNMT_SEED_ACCOUNT_PASSWORD` (12 caractères au moins ; jamais versionnées). Leur second facteur s'enrôle à la première connexion.
- Rôles applicatifs = rôles du client `pnmt-api` (voir `PNMT-CI-Securite.md` §2). Rôles par défaut d'un compte inscrit : `reader`, `depositor`.
- **MFA par élévation** : le flux `browser-pnmt` demande le mot de passe (niveau 1, `acr=pwd`) puis, seulement si le client demande `acr_values=mfa`, le TOTP (niveau 2, `acr=mfa`), avec enrôlement imposé à défaut. *Max Age* des deux niveaux : 28800 s. Keycloak ne connaît pas la liste des rôles sensibles : c'est l'API qui refuse (`auth.mfa-required`) un jeton sans `acr=mfa`.
- **Réinitialisation du mot de passe** (RG-021) : le flux `reset-credentials-pnmt` (choix du compte, envoi du courriel, nouveau mot de passe) ne comporte aucune étape OTP : le lien ne change que le mot de passe et la session qu'il ouvre reste en `acr=pwd`. Le flux intégré *reset credentials* n'est pas utilisé, car il fait enregistrer un nouveau TOTP à un compte qui en a déjà un.
- **Perte du second facteur** : un administrateur technique le retire dans la console Keycloak (compte, onglet *Credentials*) après vérification de l'identité ; l'enrôlement est de nouveau imposé à la connexion suivante demandant `acr_values=mfa` (`PNMT-CI-Securite.md` §11).
- **Administration des comptes** : le client `pnmt-api-admin` (client credentials) n'a que `manage-users`, `view-users` et `query-users` de `realm-management`. La portée `kc-admin-api` est nécessaire : sans elle, l'API d'administration de Keycloak 26.8 répond `401`.
- **Identifiant du client `pnmt-api`** : fixé dans le realm à `8f0c2b6e-4d1a-4c57-9a3e-2b7d5e91c604`. Le compte de service ne peut pas le rechercher (`GET /clients` : `403`), alors qu'il le faut pour attribuer un rôle (`/users/{id}/role-mappings/clients/{uuid}`). Ce n'est pas un secret. Les environnements gérés par IaC doivent fixer le même identifiant ou fournir le leur par configuration.
- **Actions désactivées** : `webauthn-register`, `webauthn-register-passwordless` et `CONFIGURE_RECOVERY_AUTHN_CODES` ne servent pas et ouvraient leur page d'enregistrement sans demander le second facteur. Le realm déclare donc la liste complète `requiredActions` : une action absente de cette liste ne serait plus enregistrée à l'import.
- **Ordre à l'activation** : `UPDATE_PASSWORD` a la priorité 52, avant `CONFIGURE_TOTP` (54) : le lien d'activation demande le mot de passe puis le second facteur (CT-01-023).
- **Inscription** : avec la vérification du courriel, Keycloak 26.8 ne demande le mot de passe qu'après le clic sur le lien reçu ; la politique de mot de passe s'applique à cette étape.
- **Durées des liens** : 30 minutes pour ceux demandés par l'utilisateur (réinitialisation, vérification du courriel), 72 heures pour ceux envoyés par un administrateur.
- **Journalisation** : événements de connexion conservés 1 an et événements d'administration activés.
- **Portées OAuth intégrées déclarées explicitement** (`basic`, `profile`, `email`, `roles`, `web-origins`, `acr`, `offline_access`) : quand un import déclare `clientScopes`, Keycloak ne crée pas ses portées par défaut ; sans elles, les jetons n'auraient ni `sub` (portée `basic`, Keycloak ≥ 25), ni `resource_access.pnmt-api.roles`, ni `email`, ni `acr` (claims requis par `PNMT-CI-Securite.md` §8). Correction du 2026-12-24 (itération 00), vérifiée sur un Keycloak réel par les tests d'intégration d'identité (itération 01).
- **Rôle par défaut** : `default-roles-pnmt` est déclaré dans `roles.realm` ; déclaré par le seul bloc `defaultRole`, ses rôles `reader` et `depositor` étaient ignorés à l'import.
- Environnements de recette et de production : configuration gérée par IaC (Terraform provider Keycloak ou `keycloak-config-cli`), jamais par import manuel.

## Liste des mots de passe refusés

`password-blacklist.txt` (politique `passwordBlacklist`, RG-020) est dérivée de `Passwords/Common-Credentials/xato-net-10-million-passwords-1000000.txt` du dépôt [SecLists](https://github.com/danielmiessler/SecLists), tag `2026.2`, licence **MIT** (© 2018 Daniel Miessler). SHA-256 du fichier source : `424a3e03a17df0a2bc2b3ca749d81b04e79d59cb7aeec8876a5a3f308d0caf51`.

Traitement : passage en minuscules (Keycloak compare le mot de passe en minuscules), conservation des seules entrées ASCII d'au moins 12 caractères (les autres sont déjà refusées par la longueur), retrait des entrées ayant la forme d'une adresse électronique, tri sans doublon. Résultat : 46 146 entrées.

```bash
tr -d '\r' < xato-net-10-million-passwords-1000000.txt | tr 'A-Z' 'a-z' \
  | LC_ALL=C awk 'length($0)>=12 && /^[ -~]+$/ && !/@[a-z0-9.-]+\.[a-z][a-z]+/' \
  | LC_ALL=C sort -u > password-blacklist.txt
```
