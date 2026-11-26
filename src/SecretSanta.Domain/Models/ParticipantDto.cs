using System;
using System.Text.Json.Serialization;

namespace SecretSanta.Domain.Models
{
	public class ParticipantDto
	{
		[JsonPropertyName("id")]
		public string Id { get; set; }
		public string EventId { get; set; }
		public string TelegramUserId { get; set; }
		public string DisplayName { get; set; }
		public string? WishlistText { get; set; }
		public string? Hobbies { get; set; }
		public string? PreferredGiftCategories { get; set; }
		public string? AvoidCategories { get; set; }
		public string? PreferredColors { get; set; }
		public string? OtherPreferences { get; set; }
		public string RegistrationStatus { get; set; }
		public string GiftStatus { get; set; } = "NotStarted";
		public string BudgetStatus { get; set; } = "NotStarted";
		public string? DraftRecipientExclusionTelegramUserId { get; set; }
		public DateTime? DraftRecipientExclusionSelectedAtUtc { get; set; }
		public DateTime? GiftReadyAtUtc { get; set; }
		public DateTime CreatedAtUtc { get; set; }
		public DateTime UpdatedAtUtc { get; set; }

		public ParticipantDto()
		{
			Id = Guid.NewGuid().ToString("D");
			EventId = string.Empty;
			TelegramUserId = string.Empty;
			DisplayName = string.Empty;
			RegistrationStatus = "Registered";
			GiftStatus = "NotStarted";
			CreatedAtUtc = DateTime.UtcNow;
			UpdatedAtUtc = DateTime.UtcNow;
		}
	}
}
