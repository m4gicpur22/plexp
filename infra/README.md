# Infrastructure

Azure resources for Plate Expectations, defined in C# with Pulumi. State is stored in Pulumi Cloud, with one stack per environment.

| Resource | Name in `dev` | Notes |
| --- | --- | --- |
| Resource group | `rg-plexp-dev` | Holds every resource for the environment |
| Monthly budget | `budget-plexp-dev` | $10 across the whole subscription. Emails at 50% and 100% of actual cost, and when the forecast reaches 100%. It does not stop resources. |
| Log Analytics workspace | `log-plexp-dev` | 30-day retention and a 0.15 GB daily cap, to stay in the free allowance |
| Application Insights | `appi-plexp-dev` | Connected to the API |
| Managed identity | `id-plexp-api-dev` | How the API signs in to SQL, storage and Key Vault, without passwords |
| SQL server and database | `sql-plexp-dev`, `sqldb-plexp-dev` | Entra sign-in only, free offer. If the monthly allowance runs out, the database pauses until the next month. |
| Storage account | `stplexpdev` | Private `photos` container |
| Key Vault | `kv-plexp-dev` | App secrets. The API can read them, and `plexp-admin` can manage them. |
| Container Apps environment | `cae-plexp-dev` | Sends logs to Log Analytics |
| API container app | `plexp-api-dev` | Scales to zero. Runs a public sample until the API has its own image (`plexp:apiImage`). |

## When a free allowance runs out

Nothing moves to a bigger or paid SKU automatically.

| Resource | Monthly allowance | After that |
| --- | --- | --- |
| SQL database | 100,000 vCore seconds, 32 GB (about 55 hours awake at the smallest size) | It goes offline until the 1st of the next month. The API keeps running, but anything that needs the database fails. |
| API container app | 180,000 vCPU seconds, 360,000 GiB seconds, 2 million requests (about 200 hours awake) | It keeps running and Azure charges for the extra use. It is limited to one small copy, so heavy traffic makes it slow rather than expensive. |
| Logs and Application Insights | 5 GB, held to 0.15 GB a day | New logs stop until the daily reset. The app isn't affected. |
| Storage and Key Vault | None assumed | Always pay per use, and very cheap at this size. |

To keep the database online and pay for the extra use, change `FreeLimitExhaustionBehavior` in `Components/Database.cs` to `BillOverUsage`. Azure doesn't allow changing it back. To let the API handle more traffic, raise `MaxReplicas` in `Components/ApiApp.cs`.

## Code layout

- `PlexpStack.cs` creates every component and connects them. Start here.
- `Components/` has one class per part of the environment.
- `Constants.cs` and `RoleIds.cs` have fixed values shared by every class, and `StackSettings.cs` reads the values in `Pulumi.dev.yaml`.

## First-time setup

Needs the .NET 10 SDK, the Azure CLI and the Pulumi CLI.

```bash
az login
az account show        # check that this is the right subscription
pulumi login

cd infra
pulumi stack init dev
pulumi config set --secret budgetAlertEmail you@example.com
```

The last command adds an encrypted value to `Pulumi.dev.yaml`, which is safe to commit. Always use `--secret` for emails, keys and passwords, because this repo is public.

## Making changes

New resources are created by the pipeline ([`infra.yml`](../.github/workflows/infra.yml)), not from a laptop.

1. Edit the code on a branch and run `pulumi preview` locally to check it.
2. Open a pull request. The pipeline runs a preview and posts it as a comment.
3. Merge to `main`. This changes nothing in Azure.
4. When the resources should be created or updated, merge `main` into `dev`. This changes nothing in Azure either.
5. Go to **Actions > Infrastructure > Run workflow**, change the branch to `dev`, and choose `up`. The pipeline previews once more, then creates or updates the resources.

`pulumi up` never runs automatically. It only applies changes from `dev`; on any other branch the run stops after the preview.

To correct something by hand, run `pulumi up` locally. It uses the same state as the pipeline. Commit the same change afterwards, or the next `up` from the pipeline will undo it.

If the budget fails to create on a new subscription, wait and run the workflow again. Azure can take up to 48 hours to turn on cost features.

## Before the first `pulumi up`

- **Check the budget start date.** `plexp:budgetStartDate` in `Pulumi.dev.yaml` is January 1, 2027, which works for a first run in January. In February or later, change it to the first day of that month, because Azure won't create a budget that starts in a past month.
- **Confirm the region.** `azure-native:location` is East US 2. Azure ties every free SQL database in the subscription to the region of the first one, and that can't be changed later.
- **Create the Entra groups and extend the pipeline's access.** See the next section. The preview fails until `adminGroupId` is set.

## Entra groups and pipeline access (once)

Run these from the `infra` folder, signed in with `az login` and `pulumi login`.

1. Create the groups, and add yourself to `plexp-admin`:

   ```bash
   az ad group create --display-name plexp-admin --mail-nickname plexp-admin
   az ad group create --display-name plexp-developer --mail-nickname plexp-developer
   az ad group member add --group plexp-admin --member-id "$(az ad signed-in-user show --query id -o tsv)"
   ```

2. Tell Pulumi which group is the SQL admin, then commit the change to `Pulumi.dev.yaml`. The ID isn't a secret.

   ```bash
   pulumi stack select dev
   pulumi config set adminGroupId "$(az ad group show --group plexp-admin --query id -o tsv)"
   ```

3. Let the pipeline assign roles. Its Contributor role can't. `pipeline-role-condition.txt` is an Azure rule that limits it to the three roles in `RoleIds.cs`, so a leaked or misused pipeline can't make anyone an owner. To use another role later, add its ID to both files and run this step again.

   ```bash
   SUB_ID=$(az account show --query id -o tsv)
   SP_ID=$(az ad sp list --display-name plexp-github-actions --query "[0].id" -o tsv)
   az role assignment create --assignee-object-id "$SP_ID" --assignee-principal-type ServicePrincipal \
     --role "Role Based Access Control Administrator" --scope "/subscriptions/$SUB_ID" \
     --condition "$(cat pipeline-role-condition.txt)" --condition-version 2.0
   ```

4. Turn on the Azure services the stack uses. New subscriptions have most of them off.

   ```bash
   for NS in App OperationalInsights Insights Sql Storage KeyVault ManagedIdentity; do
     az provider register --namespace "Microsoft.$NS"
   done
   ```

## Database access (once, after the first `pulumi up`)

Members of `plexp-admin` have full access to the SQL server as soon as it exists. Developers and the API need access granted inside the database:

1. In the Azure portal, open `sqldb-plexp-dev` and choose **Query editor**. Sign in with Microsoft Entra. If it says your IP address isn't allowed, choose the option to add it.
2. Paste in [`sql/grant-access.sql`](sql/grant-access.sql) and run it.

| Who | Tables | Stored procedures in the `procs` schema |
| --- | --- | --- |
| `plexp-admin` | Full access | Full access |
| `plexp-developer` | Read | Create, change, delete and run |
| API | Read and write rows | Run |

Create procedures as `procs.Name`, because developers can't create them in `dbo`. A procedure runs with the table access of whoever calls it: one that changes data works for the API and admins, and is denied for developers.

## Secrets

App secrets, such as third-party API keys, go in Key Vault. The four GitHub secrets below stay in GitHub, because the pipeline needs them to sign in before it can reach Key Vault.

## Pipeline setup (once)

GitHub signs in to Azure with OIDC, so there is no Azure password to store. Run these in one terminal, from the repo folder, signed in with `az login` and `gh auth login`.

Create the pipeline's identity and let it manage the subscription:

```bash
SUB_ID=$(az account show --query id -o tsv)
TENANT_ID=$(az account show --query tenantId -o tsv)
APP_ID=$(az ad app create --display-name plexp-github-actions --query appId -o tsv)
SP_ID=$(az ad sp create --id "$APP_ID" --query id -o tsv)

az role assignment create --assignee-object-id "$SP_ID" --assignee-principal-type ServicePrincipal \
  --role Contributor --scope "/subscriptions/$SUB_ID"
```

Trust this repo's two GitHub environments. The numbers are the GitHub owner and repo IDs, which GitHub includes for repos created after July 15, 2026:

```bash
for ENV in dev dev-preview; do
  az ad app federated-credential create --id "$APP_ID" --parameters "{
    \"name\": \"plexp-$ENV\",
    \"issuer\": \"https://token.actions.githubusercontent.com\",
    \"subject\": \"repo:m4gicpur22@32723725/plexp@1503987379:environment:$ENV\",
    \"audiences\": [\"api://AzureADTokenExchange\"]
  }"
done
```

Save the values the workflow needs. The last command asks for a token from [Pulumi Cloud](https://app.pulumi.com/account/tokens):

```bash
gh secret set AZURE_CLIENT_ID --body "$APP_ID"
gh secret set AZURE_TENANT_ID --body "$TENANT_ID"
gh secret set AZURE_SUBSCRIPTION_ID --body "$SUB_ID"
gh secret set PULUMI_ACCESS_TOKEN
```

If the Azure login step fails with "No matching federated identity record found", the error shows the subject GitHub sent. Make the credential's subject match it.
