# Infrastructure

Azure resources for Plate Expectations, defined in C# with Pulumi. State is stored in Pulumi Cloud, with one stack per environment.

| Resource | Name in `dev` | Notes |
| --- | --- | --- |
| Resource group | `rg-plexp-dev` | Holds every resource for the environment |
| Monthly budget | `budget-plexp-dev` | $10 across the whole subscription. Emails at 50% and 100% of actual cost, and when the forecast reaches 100%. It does not stop resources. |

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
- **Protect the `dev` branch.** The repo's [branch rules](https://github.com/m4gicpur22/plexp/rules) only cover `main`. Add `dev` to both, `main-pull-requests` and `main-status-checks`, because `pulumi up` applies whatever is on `dev`.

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
