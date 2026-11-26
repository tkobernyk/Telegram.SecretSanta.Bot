using SecretSanta.Domain.Abstractions;
using SecretSanta.DAL.Entities;

namespace SecretSanta.Domain.Services;

public class DraftService : IDraftService
{
	public IReadOnlyList<Assignment> BuildAssignments(string eventId, IReadOnlyList<string> participantTelegramUserIds)
	{
		return BuildAssignments(eventId, participantTelegramUserIds, new Dictionary<string, string?>());
	}

	public IReadOnlyList<Assignment> BuildAssignments(string eventId, IReadOnlyList<string> participantTelegramUserIds, IReadOnlyDictionary<string, string?> excludedRecipientBySanta)
	{
		if (participantTelegramUserIds.Count < 1)
		{
			throw new InvalidOperationException("Not enough participants to run draft.");
		}

		var ids = participantTelegramUserIds.ToList();
		var recipientBySanta = new Dictionary<string, string>(ids.Count);
		var usedRecipients = new HashSet<string>(StringComparer.Ordinal);
		var rng = new Random();

		bool TryAssignAt(int index)
		{
			if (index == ids.Count)
			{
				return true;
			}

			var santaId = ids[index];
			excludedRecipientBySanta.TryGetValue(santaId, out var excludedRecipient);
			var candidates = ids
				.Where(recipientId => !usedRecipients.Contains(recipientId)
					&& !string.Equals(recipientId, santaId, StringComparison.Ordinal)
					&& (string.IsNullOrWhiteSpace(excludedRecipient) || !string.Equals(recipientId, excludedRecipient, StringComparison.Ordinal)))
				.OrderBy(_ => rng.Next())
				.ToList();

			foreach (var candidate in candidates)
			{
				recipientBySanta[santaId] = candidate;
				usedRecipients.Add(candidate);
				if (TryAssignAt(index + 1))
				{
					return true;
				}

				usedRecipients.Remove(candidate);
				recipientBySanta.Remove(santaId);
			}

			return false;
		}

		if (!TryAssignAt(0))
		{
			throw new InvalidOperationException("Failed to compute assignments with configured recipient exclusions.");
		}

		var draftRunId = Guid.NewGuid().ToString();
		var assignments = new List<Assignment>(ids.Count);
		foreach (var santaId in ids)
		{
			assignments.Add(new Assignment
			{
				EventId = eventId,
				DraftRunId = draftRunId,
				SantaTelegramUserId = long.Parse(santaId),
				RecipientTelegramUserId = long.Parse(recipientBySanta[santaId])
			});
		}

		return assignments;
	}
}
