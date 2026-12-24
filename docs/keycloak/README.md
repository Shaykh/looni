# Configuration Keycloak de développement

`realm-pnmt-dev.json` est importé par le Keycloak local (`realisation/infra/local-dev`, option `--import-realm`).

- **Aucun secret ni utilisateur** n'est versionné : Keycloak génère les secrets des clients confidentiels (`pnmt-portal`, `pnmt-partner-demo`) à l'import ; les comptes de démonstration sont créés par le script `realisation/infra/local-dev/seed-users` (itération 01), avec des mots de passe lus dans `.env` (non suivi).
- Rôles applicatifs = rôles du client `pnmt-api` (voir `PNMT-CI-Securite.md` §2). Rôles par défaut d'un compte inscrit : `reader`, `depositor`.
- Le flux d'authentification avec **MFA conditionnelle** (OTP obligatoire pour les rôles sensibles, claim `acr`) sera ajouté à l'itération 01 ; il n'est pas encore dans l'export.
- Environnements de recette et de production : configuration gérée par IaC (Terraform provider Keycloak ou `keycloak-config-cli`), jamais par import manuel.
