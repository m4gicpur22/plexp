using Pulumi;
using Pulumi.AzureNative.Authorization;
using Pulumi.AzureNative.Consumption;
using Pulumi.AzureNative.Consumption.Inputs;
using Pulumi.AzureNative.Resources;

namespace Plexp.Infra;

public class PlexpStack : Stack
{
    [Output]
    public Output<string> ResourceGroupName { get; private set; }

    public PlexpStack()
    {
        var config = new Config();
        var env = Pulumi.Deployment.Instance.StackName;

        // Naming pattern: <type>-plexp-<env>. The location comes from azure-native:location.
        var resourceGroup = new ResourceGroup("rg", new ResourceGroupArgs
        {
            ResourceGroupName = $"rg-plexp-{env}",
        });

        // The budget covers the whole subscription, not just this resource group, so it
        // also catches anything created elsewhere by accident. It only sends email; it
        // does not stop resources.
        var subscriptionId = GetClientConfig.Invoke().Apply(c => c.SubscriptionId);

        // Set with --secret, because the repo is public.
        var alertEmail = config.RequireSecret("budgetAlertEmail");

        NotificationArgs Alert(ThresholdType type, double percent) => new()
        {
            Enabled = true,
            Operator = OperatorType.GreaterThanOrEqualTo,
            Threshold = percent,
            ThresholdType = type,
            ContactEmails = { alertEmail },
        };

        var monthlyBudget = new Budget("budget", new BudgetArgs
        {
            BudgetName = $"budget-plexp-{env}",
            Scope = Output.Format($"/subscriptions/{subscriptionId}"),
            Category = CategoryType.Cost,
            Amount = config.RequireDouble("monthlyBudget"),
            TimeGrain = TimeGrainType.Monthly,
            TimePeriod = new BudgetTimePeriodArgs
            {
                StartDate = $"{config.Require("budgetStartDate")}T00:00:00Z",
            },
            Notifications =
            {
                ["actual-50"] = Alert(ThresholdType.Actual, 50),
                ["actual-100"] = Alert(ThresholdType.Actual, 100),
                ["forecast-100"] = Alert(ThresholdType.Forecasted, 100),
            },
        });

        ResourceGroupName = resourceGroup.Name;
    }
}
