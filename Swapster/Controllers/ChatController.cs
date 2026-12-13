using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swapster.Data;
using Swapster.Models;

namespace Swapster.Controllers
{
    public class ChatController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ChatController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Returns the logged-in user's id, or null if there is no session
        // or the account has been blocked or deactivated
        // (same rule as the other controllers).
        private async Task<int?> GetCurrentUserIdAsync()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return null;
            }

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserId == userId.Value);

            if (user == null ||
                user.IsBlocked ||
                user.IsDeactivated)
            {
                HttpContext.Session.Clear();
                return null;
            }

            return user.UserId;
        }

        public async Task<IActionResult> Conversation(int userId)
        {
            int? currentUserId = await GetCurrentUserIdAsync();

            if (currentUserId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (currentUserId.Value == userId)
            {
                return RedirectToAction("Dashboard", "Home");
            }

            var otherUser = await _context.Users
                .FirstOrDefaultAsync(u => u.UserId == userId);

            if (otherUser == null)
            {
                return NotFound();
            }

            var messages = await _context.Messages
                .Where(m =>
                    (m.SenderId == currentUserId.Value &&
                     m.ReceiverId == userId)
                    ||
                    (m.SenderId == userId &&
                     m.ReceiverId == currentUserId.Value))
                .OrderBy(m => m.SentAt)
                .ToListAsync();

            var unreadMessages = messages
                .Where(m =>
                    m.ReceiverId == currentUserId.Value &&
                    !m.IsRead)
                .ToList();

            foreach (var message in unreadMessages)
            {
                message.IsRead = true;
            }

            if (unreadMessages.Any())
            {
                await _context.SaveChangesAsync();
            }

            var model = new ChatViewModel
            {
                CurrentUserId = currentUserId.Value,
                OtherUserId = otherUser.UserId,
                OtherUsername = otherUser.Username,
                Messages = messages,
                CanReply = !otherUser.IsBlocked && !otherUser.IsDeactivated
            };

            return View(model);
        }

        public async Task<IActionResult> Index()
        {
            int? currentUserId = await GetCurrentUserIdAsync();

            if (currentUserId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var messages = await _context.Messages
                .Include(m => m.Sender)
                .Include(m => m.Receiver)
                .Where(m =>
                    m.SenderId == currentUserId.Value ||
                    m.ReceiverId == currentUserId.Value)
                .OrderByDescending(m => m.SentAt)
                .ToListAsync();

            const string sharedPostPrefix = "[[SHARED_POST:";

            var conversations = messages
                .Where(m => m.Sender != null && m.Receiver != null)
                .GroupBy(m => m.SenderId == currentUserId.Value
                    ? m.ReceiverId
                    : m.SenderId)
                .Select(group =>
                {
                    // Messages are already sorted newest first.
                    var lastMessage = group.First();

                    var otherUser =
                        lastMessage.SenderId == currentUserId.Value
                            ? lastMessage.Receiver
                            : lastMessage.Sender;

                    string preview = lastMessage.Content ?? string.Empty;

                    if (preview.StartsWith(sharedPostPrefix))
                    {
                        preview = "Shared a post";
                    }

                    return new ConversationSummaryViewModel
                    {
                        OtherUserId = otherUser.UserId,
                        OtherUsername = otherUser.Username,
                        LastMessage = preview,
                        LastSentAt = lastMessage.SentAt,
                        LastMessageIsMine =
                            lastMessage.SenderId == currentUserId.Value,
                        UnreadCount = group.Count(m =>
                            m.ReceiverId == currentUserId.Value &&
                            !m.IsRead),
                        IsActive =
                            !otherUser.IsBlocked &&
                            !otherUser.IsDeactivated
                    };
                })
                .OrderByDescending(c => c.LastSentAt)
                .ToList();

            return View(conversations);
        }

        // Called every few seconds by the open conversation page.
        // Returns the id of the newest message between the two users,
        // so the page only reloads its messages when something new arrived.
        [HttpGet]
        public async Task<IActionResult> LatestMessageId(int userId)
        {
            int? currentUserId = await GetCurrentUserIdAsync();

            if (currentUserId == null)
            {
                return Unauthorized();
            }

            int latestId = await _context.Messages
                .AsNoTracking()
                .Where(m =>
                    (m.SenderId == currentUserId.Value &&
                     m.ReceiverId == userId)
                    ||
                    (m.SenderId == userId &&
                     m.ReceiverId == currentUserId.Value))
                .Select(m => m.MessageId)
                .OrderByDescending(id => id)
                .FirstOrDefaultAsync();

            return Json(new { latestId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]

        public async Task<IActionResult> Send(
            int receiverId,
            string content)
        {
            int? senderId = await GetCurrentUserIdAsync();

            if (senderId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                return RedirectToAction(
                    "Conversation",
                    new { userId = receiverId });
            }

            if (senderId.Value == receiverId)
            {
                return RedirectToAction("Dashboard", "Home");
            }

            var receiver = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserId == receiverId);

            if (receiver == null)
            {
                return NotFound();
            }

            // Blocked or deactivated users cannot receive new messages.
            if (receiver.IsBlocked ||
                receiver.IsDeactivated)
            {
                return RedirectToAction(
                    "Conversation",
                    new { userId = receiverId });
            }

            var message = new Message
            {
                SenderId = senderId.Value,
                ReceiverId = receiverId,
                Content = content.Trim(),
                SentAt = DateTime.UtcNow
            };

            _context.Messages.Add(message);

            await _context.SaveChangesAsync();

            return RedirectToAction(
                "Conversation",
                new { userId = receiverId });
        }
    }
}