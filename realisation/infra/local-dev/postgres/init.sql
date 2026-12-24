-- Execute par psql au premier demarrage (volume vide), en tant que superutilisateur postgres.
\getenv keycloak_password KEYCLOAK_DB_PASSWORD

CREATE ROLE keycloak LOGIN PASSWORD :'keycloak_password';
CREATE DATABASE keycloak OWNER keycloak;

CREATE DATABASE pnmt;
\connect pnmt
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE EXTENSION IF NOT EXISTS citext;
CREATE EXTENSION IF NOT EXISTS pgcrypto;
