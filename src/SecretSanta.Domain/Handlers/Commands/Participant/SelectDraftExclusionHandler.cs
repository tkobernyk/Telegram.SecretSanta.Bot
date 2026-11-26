using MediatR;
using SecretSanta.DAL.Abstractions.Repositories;
using SecretSanta.Domain.Abstractions;
using SecretSanta.Domain.Enums;
using SecretSanta.Domain.Handlers.Commands.Workflow;
using SecretSanta.Domain.Handlers.Common;
using SecretSanta.Infrastructure.Telegram;
using Telegram.Bot.Types.ReplyMarkups;

namespace SecretSanta.Domain.Handlers.Commands.Participant;

public sealed class SelectDraftExclusionHandler : IRequestHandler<SelectDraftExclusionRequest, CommandResponse>
{
	private readonly IParticipantRepository _participantRepository;
	private readonly IEventRepository _eventRepository;
	private readonly IAssignmentRepository _assignmentRepository;
	private readonly IDraftService _draftService;
	private readonly IMediator _mediator;
	private readonly ITelegramSender _telegramSender;

	public SelectDraftExclusionHandler(IParticipantRepository participantRepository, IEventRepository eventRepository, IAssignmentRepository assignmentRepository, IDraftService draftService, IMediator mediator, ITelegramSender telegramSender)
	{
		_participantRepository = participantRepository;
		_eventRepository = eventRepository;
		_assignmentRepository = assignmentRepository;
		_draftService = draftService;
		_mediator = mediator;
		_telegramSender = telegramSender;
	}

	public async Task<CommandResponse> Handle(SelectDraftExclusionRequest request, CancellationToken cancellationToken)
	{
		var ev = await _eventRepository.GetByEventIdAsync(request.EventId, cancellationToken);
		if (ev == null)
		{
			return new CommandResponse { StatusCode = System.Net.HttpStatusCode.NotFound, ResponseMessage = "Подію не знайдено." };
		}

		if (!string.Equals(ev.State, EventWorkflowState.BudgetConfirmation, StringComparison.OrdinalIgnoreCase))
		{
			return new CommandResponse { StatusCode = System.Net.HttpStatusCode.NoContent };
		}

		var participant = await _participantRepository.GetByTelegramUserIdAsync(request.EventId, request.TelegramUserId.ToString(), cancellationToken);
		if (participant == null)
		{
			return new CommandResponse { StatusCode = System.Net.HttpStatusCode.Forbidden, ResponseMessage = "Лише учасники події можуть вибирати виключення." };
		}

		if (participant.DraftRecipientExclusionSelectedAtUtc.HasValue)
		{
			return new CommandResponse { StatusCode = System.Net.HttpStatusCode.Conflict, ResponseMessage = "Вибір отримувача-виключення вже збережено." };
		}

		if (!string.IsNullOrWhiteSpace(request.ExcludedRecipientTelegramUserId)
			&& string.Equals(request.ExcludedRecipientTelegramUserId, participant.TelegramUserId, StringComparison.Ordinal))
		{
			return new CommandResponse { StatusCode = System.Net.HttpStatusCode.BadRequest, ResponseMessage = "Не можна виключити себе." };
		}

		if (!string.IsNullOrWhiteSpace(request.ExcludedRecipientTelegramUserId))
		{
			var excludedExists = await _participantRepository.GetByTelegramUserIdAsync(request.EventId, request.ExcludedRecipientTelegramUserId, cancellationToken);
			if (excludedExists == null)
			{
				return new CommandResponse { StatusCode = System.Net.HttpStatusCode.BadRequest, ResponseMessage = "Обраний учасник не знайдений у події." };
			}
		}

		participant.DraftRecipientExclusionTelegramUserId = request.ExcludedRecipientTelegramUserId;
		participant.DraftRecipientExclusionSelectedAtUtc = DateTime.UtcNow;
		participant.UpdatedAtUtc = DateTime.UtcNow;
		await _participantRepository.UpdateAsync(participant, cancellationToken);

		var participants = (await _participantRepository.GetAllByEventAsync(request.EventId, cancellationToken)).ToList();
		if (participants.Any(item => !item.DraftRecipientExclusionSelectedAtUtc.HasValue))
		{
			return new CommandResponse { StatusCode = System.Net.HttpStatusCode.OK, ResponseMessage = "Вибір збережено. Очікуємо відповіді інших учасників." };
		}

		var excludedBySanta = participants.ToDictionary(item => item.TelegramUserId, item => item.DraftRecipientExclusionTelegramUserId);
		IReadOnlyList<SecretSanta.DAL.Entities.Assignment> generatedAssignments;
		try
		{
			generatedAssignments = _draftService.BuildAssignments(request.EventId, participants.Select(item => item.TelegramUserId).ToList(), excludedBySanta);
		}
		catch (InvalidOperationException)
		{
			return new CommandResponse
			{
				StatusCode = System.Net.HttpStatusCode.Conflict,
				ResponseMessage = "Не вдалося виконати жеребкування з обраними виключеннями. Попросіть організатора перезапустити голосування бюджету."
			};
		}

		await _assignmentRepository.CreateAssignmentsAsync(generatedAssignments, cancellationToken);
		var draftTransition = await _mediator.Send(new ApplyEventTransitionRequest
		{
			EventId = request.EventId,
			Trigger = EventWorkflowTrigger.DraftStarted,
			ChangedByTelegramId = ev.OrganizerTelegramId,
			Note = "Draft started after exclusions selected"
		}, cancellationToken);
		if (draftTransition.StatusCode != System.Net.HttpStatusCode.OK)
		{
			return draftTransition;
		}

		var assignments = await _assignmentRepository.GetAssignmentsByEventAsync(request.EventId, cancellationToken);
		var participantsById = participants.ToDictionary(item => item.TelegramUserId);
		var deadlineText = ev.GiftPreparationDeadlineUtc.HasValue
			? $"Підготуйте подарунок до {ev.GiftPreparationDeadlineUtc.Value:dd.MM.yyyy}."
			: null;
		foreach (var assignment in assignments.GroupBy(item => item.SantaTelegramUserId).Select(group => group.First()))
		{
			if (!participantsById.TryGetValue(assignment.SantaTelegramUserId.ToString(), out var santa) || !participantsById.TryGetValue(assignment.RecipientTelegramUserId.ToString(), out var recipient))
			{
				continue;
			}

			var keyboard = new InlineKeyboardMarkup(
			[
				[InlineKeyboardButton.WithCallbackData("💬Уточнити в Отримувача", "chat:recipient")],
				[InlineKeyboardButton.WithCallbackData("🎅Написати Миколайкові", "chat:santa")],
				[InlineKeyboardButton.WithCallbackData("🎁Подарунок вже готовий", "gift:ready")]
			]);

			var message = $"""
				Бюджет узгоджено: {ev.BudgetConfirmed} грн
				Ваш отримувач: {recipient.DisplayName}
				Список побажань: {recipient.WishlistText ?? "Не заповнений"}
				Хобі: {recipient.Hobbies ?? "Не заповнені"}
				Улюблені категорії подарунків: {recipient.PreferredGiftCategories ?? "Не заповнені"}
				Улюблені кольори: {recipient.PreferredColors ?? "Не заповнені"}
				Уникати категорії: {recipient.AvoidCategories ?? "Не заповнені"}
				Інші побажання: {recipient.OtherPreferences ?? "Не заповнені"}
				{deadlineText}

				Використайте кнопки нижче для анонімного спілкування та оновлення статусу подарунка.
				""";

			await _telegramSender.SendMessageAsync(santa.TelegramUserId, message, keyboard);
		}

		return new CommandResponse { StatusCode = System.Net.HttpStatusCode.NoContent };
	}
}
