-- Execute par psql au premier demarrage (volume vide), en tant que superutilisateur postgres.
-- L'application n'utilise pas le superutilisateur : son role possede la base pnmt (schemas des migrations
-- et schema wolverine cree au demarrage des hotes).
\getenv app_password PNMT_DB_PASSWORD
\getenv keycloak_password KEYCLOAK_DB_PASSWORD

CREATE ROLE keycloak LOGIN PASSWORD :'keycloak_password';
CREATE DATABASE keycloak OWNER keycloak;

CREATE ROLE pnmt LOGIN PASSWORD :'app_password';
CREATE DATABASE pnmt OWNER pnmt;
\connect pnmt
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE EXTENSION IF NOT EXISTS citext;
CREATE EXTENSION IF NOT EXISTS pgcrypto;
