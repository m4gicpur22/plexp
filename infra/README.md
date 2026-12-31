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

```bash
pulumi preview         # shows what would change, without changing anything
pulumi up              # shows the same list, then asks before applying it
```

If the budget fails to create on a new subscription, wait and run `pulumi up` again. Azure can take up to 48 hours to turn on cost features.
