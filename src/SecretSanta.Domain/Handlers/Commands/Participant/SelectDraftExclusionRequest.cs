using MediatR;
using SecretSanta.Domain.Handlers.Common;

namespace SecretSanta.Domain.Handlers.Commands.Participant;

public sealed class SelectDraftExclusionRequest : IRequest<CommandResponse>
{
	public string EventId { get; set; } = string.Empty;
	public long TelegramUserId { get; set; }
	public string? ExcludedRecipientTelegramUserId { get; set; }
}
