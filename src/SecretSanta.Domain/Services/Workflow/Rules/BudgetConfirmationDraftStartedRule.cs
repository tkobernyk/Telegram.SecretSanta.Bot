using SecretSanta.Domain.Enums;

namespace SecretSanta.Domain.Services.Workflow.Rules;

public sealed class BudgetConfirmationDraftStartedRule : EventWorkflowRuleBase
{
	protected override string CurrentState => EventWorkflowState.BudgetConfirmation;
	protected override string Trigger => nameof(EventWorkflowTrigger.DraftStarted);
	protected override string NextState => EventWorkflowState.Draft;
}
