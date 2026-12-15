namespace Swapster.Models
{
    public class AdminDashboardViewModel
    {
        public string AdminName { get; set; } = string.Empty;

        public int TotalUsers { get; set; }

        public int NewUsersThisWeek { get; set; }

        public int BlockedUsers { get; set; }

        public int UnverifiedUsers { get; set; }

        public int TotalSkills { get; set; }

        public int TotalPosts { get; set; }

        public int PendingRequests { get; set; }

        public int ActiveSwaps { get; set; }

        public int CompletedSwaps { get; set; }

        public int RejectedRequests { get; set; }

        public List<User> RecentUsers { get; set; } = new();

        public List<SkillRequest> RecentExchanges { get; set; } = new();
    }
}
