using System;
using System.Collections.Generic;

namespace Swapster.Models
{
    public class DashboardViewModel
    {
        public string UserName { get; set; } = string.Empty;
        public int CompletedSwaps { get; set; }
        public int IncomingRequests { get; set; }
        public int OutgoingRequests { get; set; }
        public int TotalRequests => IncomingRequests + OutgoingRequests;
        public List<UserSkill> PostedSkills { get; set; } = new();
        public List<SkillRequest> SkillRequests { get; set; } = new();
        public List<UserSkill> RecommendedSkills { get; set; } = new();
        public List<Post> CommunityPosts { get; set; } = new();
        public int ActiveSwaps { get; set; }
        public int SkillsOffered { get; set; }
        public int SkillsWanted { get; set; }
        public List<UserWantedSkill> WantedSkills { get; set; } = new();
        public bool HasProfile { get; set; }
        public bool HasBio { get; set; }
        public string Location { get; set; } = string.Empty;
        public DateTime? MemberSince { get; set; }
    }
}