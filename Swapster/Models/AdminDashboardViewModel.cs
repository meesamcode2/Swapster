namespace Swapster.Models
{
    public class AdminDashboardViewModel
    {
        public string AdminName { get; set; } = string.Empty;

        // Users
        public int TotalUsers { get; set; }

        public int NewUsersThisWeek { get; set; }

        public int BlockedUsers { get; set; }

        public int UnverifiedUsers { get; set; }

        // Skills and community
        public int TotalSkills { get; set; }

        public int TotalPosts { get; set; }

        // Exchanges
        public int PendingRequests { get; set; }

        public int ActiveSwaps { get; set; }

        public int CompletedSwaps { get; set; }

        public int RejectedRequests { get; set; }

        // Recent activity
        public List<User> RecentUsers { get; set; } = new();

        public List<SkillRequest> RecentExchanges { get; set; } = new();
    }
}
