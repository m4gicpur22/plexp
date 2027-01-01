-- Run once per environment, after the first `pulumi up`, signed in as a member of
-- plexp-admin and connected to the database (not master). See infra/README.md.
-- Pulumi can't do this part, because database users live inside the database.
-- Safe to run more than once. For another environment, change "dev" below.

-- Developers: read every table and run SELECT queries, with no changes.
IF DATABASE_PRINCIPAL_ID('plexp-developer') IS NULL
    CREATE USER [plexp-developer] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [plexp-developer];

-- API: read and write rows. It can't change tables, so migrations run separately.
IF DATABASE_PRINCIPAL_ID('id-plexp-api-dev') IS NULL
    CREATE USER [id-plexp-api-dev] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [id-plexp-api-dev];
ALTER ROLE db_datawriter ADD MEMBER [id-plexp-api-dev];
