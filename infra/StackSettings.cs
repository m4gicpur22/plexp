using Pulumi;

namespace Plexp.Infra;

/// <summary>The values set in Pulumi.[environment].yaml.</summary>
public class StackSettings
{
    private readonly Config config = new();

    public double MonthlyBudget => config.RequireDouble("monthlyBudget");

    public string BudgetStartDate => config.Require("budgetStartDate");

    // Set with --secret, because the repo is public.
    public Output<string> BudgetAlertEmail => config.RequireSecret("budgetAlertEmail");

    // Object ID of the plexp-admin Entra group. See README.md.
    public string AdminGroupId => config.Require("adminGroupId");

    public string ApiImage => config.Require("apiImage");
}
