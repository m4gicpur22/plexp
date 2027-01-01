-- Run once per environment, after the first `pulumi up`, signed in as a member of
-- plexp-admin and connected to the database (not master). See infra/README.md.
-- Pulumi can't do this part, because database users live inside the database.
-- Safe to run more than once. For another environment, change "dev" below.

-- Users
IF DATABASE_PRINCIPAL_ID('plexp-developer') IS NULL
    CREATE USER [plexp-developer] FROM EXTERNAL PROVIDER;
IF DATABASE_PRINCIPAL_ID('id-plexp-api-dev') IS NULL
    CREATE USER [id-plexp-api-dev] FROM EXTERNAL PROVIDER;

-- Stored procedures live in their own schema, so that changing procedures doesn't
-- also mean being able to change tables. Its separate owner makes each procedure run
-- with the caller's own table access instead of the owner's.
IF DATABASE_PRINCIPAL_ID('procedure_owner') IS NULL
    CREATE ROLE [procedure_owner];
IF SCHEMA_ID('procs') IS NULL
    EXEC ('CREATE SCHEMA [procs] AUTHORIZATION [procedure_owner]');

-- Developers: read every table, and create, change, delete and run procedures in procs.
ALTER ROLE db_datareader ADD MEMBER [plexp-developer];
GRANT CREATE PROCEDURE TO [plexp-developer];
GRANT ALTER, EXECUTE, VIEW DEFINITION ON SCHEMA::[procs] TO [plexp-developer];

-- API: read and write rows, and run procedures. It can't change tables, so
-- migrations run separately.
ALTER ROLE db_datareader ADD MEMBER [id-plexp-api-dev];
ALTER ROLE db_datawriter ADD MEMBER [id-plexp-api-dev];
GRANT EXECUTE ON SCHEMA::[procs] TO [id-plexp-api-dev];
