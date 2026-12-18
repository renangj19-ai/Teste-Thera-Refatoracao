-- O entrypoint do PostgreSQL executa este arquivo somente ao criar o volume.
\getenv senha_api SENHA_API
CREATE ROLE leitor_api LOGIN PASSWORD :'senha_api';
GRANT USAGE ON SCHEMA public TO leitor_api;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO leitor_api;
