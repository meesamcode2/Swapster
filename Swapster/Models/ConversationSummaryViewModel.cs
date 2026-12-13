using System;

namespace Swapster.Models
{
    public class ConversationSummaryViewModel
    {
        public int OtherUserId { get; set; }

        public string OtherUsername { get; set; } = string.Empty;

        public string LastMessage { get; set; } = string.Empty;

        public DateTime LastSentAt { get; set; }

        public bool LastMessageIsMine { get; set; }

        public int UnreadCount { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
