using Pulumi;
using Pulumi.AzureNative.Consumption;
using Pulumi.AzureNative.Consumption.Inputs;

namespace Plexp.Infra.Components;

/// <summary>
/// Emails when spending nears the limit. It covers the whole subscription, so it also catches
/// anything created outside this resource group by accident. It does not stop resources.
/// </summary>
public class MonthlyBudget
{
    public MonthlyBudget(AzureContext azure, double amount, string startDate, Output<string> alertEmail)
    {
        NotificationArgs Alert(ThresholdType type, double percent) => new()
        {
            Enabled = true,
            Operator = OperatorType.GreaterThanOrEqualTo,
            Threshold = percent,
            ThresholdType = type,
            ContactEmails = { alertEmail },
        };

        var budget = new Budget("budget", new BudgetArgs
        {
            BudgetName = azure.NameFor("budget"),
            Scope = Output.Format($"/subscriptions/{azure.SubscriptionId}"),
            Category = CategoryType.Cost,
            Amount = amount,
            TimeGrain = TimeGrainType.Monthly,
            TimePeriod = new BudgetTimePeriodArgs { StartDate = $"{startDate}T00:00:00Z" },
            Notifications =
            {
                ["actual-50"] = Alert(ThresholdType.Actual, 50),
                ["actual-100"] = Alert(ThresholdType.Actual, 100),
                ["forecast-100"] = Alert(ThresholdType.Forecasted, 100),
            },
        });
    }
}
