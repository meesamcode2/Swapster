using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swapster.Data;
using Swapster.Models;
using Swapster.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Swapster.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly EmailService _emailService;
        private readonly LoginAttemptTracker _loginAttempts;

        public AccountController(
            ApplicationDbContext context,
            EmailService emailService,
            LoginAttemptTracker loginAttempts)
        {
            _context = context;
            _emailService = emailService;
            _loginAttempts = loginAttempts;
            _passwordHasher = new PasswordHasher<User>();
        }

        // =====================================================
        // SESSION HELPERS
        // =====================================================

        private void SetUserSession(User user)
        {
            HttpContext.Session.SetInt32(
                "UserId",
                user.UserId
            );

            HttpContext.Session.SetString(
                "Username",
                user.Username ?? "User"
            );

            HttpContext.Session.SetString(
                "Email",
                user.Email ?? "Not available"
            );

            HttpContext.Session.SetInt32(
                "AccessLevel",
                user.AccessLevel
            );
        }

        private async Task<User?> GetAuthenticatedUserAsync()
        {
            int? userId =
                HttpContext.Session.GetInt32(
                    "UserId"
                );

            if (userId == null)
            {
                return null;
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.UserId ==
                        userId.Value);

            if (user == null)
            {
                HttpContext.Session.Clear();
                return null;
            }

            if (user.IsBlocked ||
                user.IsDeactivated)
            {
                HttpContext.Session.Clear();
                return null;
            }

            return user;
        }

        // =====================================================
        // RESET PASSWORD EMAIL HELPER
        // Used by Forgot Password + Settings Change Password
        // =====================================================

        private async Task<bool> CreateAndSendPasswordResetEmailAsync(
            User user)
        {
            string token =
                Guid.NewGuid().ToString("N");

            user.VerificationToken =
                token;

            user.TokenExpiry =
                DateTime.UtcNow.AddMinutes(15);

            await _context.SaveChangesAsync();

            string? resetLink =
                Url.Action(
                    "ResetPassword",
                    "Account",
                    new
                    {
                        token
                    },
                    Request.Scheme
                );

            if (string.IsNullOrWhiteSpace(
                    resetLink))
            {
                return false;
            }

            string subject =
                "Reset your Swapster password 🔐";

            string body =
                EmailTemplates.PasswordReset(
                    user.Username,
                    resetLink,
                    15
                );

            return _emailService.SendEmail(
                user.Email,
                subject,
                body
            );
        }

        // =====================================================
        // WELCOME + VERIFICATION EMAIL HELPER
        // Used by Signup, Login (unverified) and Resend.
        // =====================================================

        private const int VerificationExpiryHours = 24;

        private async Task<bool> CreateAndSendVerificationEmailAsync(
            User user)
        {
            user.EmailVerificationToken =
                Guid.NewGuid().ToString("N");

            user.EmailVerificationTokenExpiry =
                DateTime.UtcNow.AddHours(
                    VerificationExpiryHours);

            await _context.SaveChangesAsync();

            string? verificationLink =
                Url.Action(
                    "VerifyEmail",
                    "Account",
                    new
                    {
                        token =
                            user.EmailVerificationToken
                    },
                    Request.Scheme
                );

            if (string.IsNullOrWhiteSpace(
                    verificationLink))
            {
                return false;
            }

            string body =
                EmailTemplates.WelcomeVerification(
                    user.Username,
                    verificationLink,
                    VerificationExpiryHours
                );

            return _emailService.SendEmail(
                user.Email,
                "Welcome to Swapster! Please verify your email 🎉",
                body
            );
        }

        // A fresh link was sent less than a minute ago.
        // Stops the resend button from spamming the inbox.
        private static bool VerificationSentRecently(
            User user)
        {
            return user.EmailVerificationTokenExpiry.HasValue &&
                   user.EmailVerificationTokenExpiry.Value >
                       DateTime.UtcNow
                           .AddHours(VerificationExpiryHours)
                           .AddSeconds(-60);
        }

        // =====================================================
        // USER LOGIN
        // =====================================================

        [HttpGet]
        public IActionResult Login()
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string email,
            string password)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            email =
                email?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error =
                    "Please enter email and password.";

                return View();
            }

            int? lockedMinutes =
                _loginAttempts.GetMinutesLeft(email);

            if (lockedMinutes != null)
            {
                ViewBag.Error =
                    $"Too many wrong attempts. Please try again in {lockedMinutes} minute(s) or reset your password.";

                return View();
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.Email == email);

            if (user == null)
            {
                _loginAttempts.RecordFailure(email);

                ViewBag.Error =
                    "Invalid email or password.";

                return View();
            }

            // Blocked / deactivated accounts get a clear
            // message even if the password is wrong, so the
            // user knows why they cannot sign in.
            if (user.IsBlocked)
            {
                ViewBag.AccountStatus =
                    "blocked";

                ViewBag.Email =
                    user.Email;

                return View();
            }

            // Self-deactivated account stays disabled until
            // an administrator reactivates it.
            if (user.IsDeactivated)
            {
                ViewBag.AccountStatus =
                    "deactivated";

                ViewBag.Email =
                    user.Email;

                return View();
            }

            var passwordResult =
                _passwordHasher
                    .VerifyHashedPassword(
                        user,
                        user.PasswordHash,
                        password
                    );

            if (passwordResult ==
                PasswordVerificationResult.Failed)
            {
                int attemptsLeft =
                    _loginAttempts.RecordFailure(email);

                ViewBag.Error = attemptsLeft == 0
                    ? "Too many wrong attempts. Your login is locked for 10 minutes. You can reset your password meanwhile."
                    : attemptsLeft <= 2
                        ? $"Invalid email or password. {attemptsLeft} attempt(s) left before a 10-minute lock."
                        : "Invalid email or password.";

                return View();
            }

            _loginAttempts.Reset(email);

            // New users must confirm their email before
            // they can sign in. Admins are not affected.
            if (!user.IsEmailVerified &&
                user.AccessLevel != 1)
            {
                return RedirectToAction(
                    "CheckEmail",
                    "Account",
                    new
                    {
                        email = user.Email,
                        reason = "unverified"
                    }
                );
            }

            SetUserSession(user);

            return RedirectToAction(
                "Dashboard",
                "Home"
            );
        }

        // =====================================================
        // ADMIN LOGIN
        // =====================================================

        [HttpGet]
        public IActionResult AdminLogin()
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminLogin(
            string email,
            string password)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            email =
                email?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error =
                    "Please enter admin email and password.";

                return View();
            }

            int? adminLockedMinutes =
                _loginAttempts.GetMinutesLeft("admin:" + email);

            if (adminLockedMinutes != null)
            {
                ViewBag.Error =
                    $"Too many wrong attempts. Please try again in {adminLockedMinutes} minute(s).";

                return View();
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.Email == email);

            if (user == null)
            {
                _loginAttempts.RecordFailure("admin:" + email);

                ViewBag.Error =
                    "Invalid admin email or password.";

                return View();
            }

            var passwordResult =
                _passwordHasher
                    .VerifyHashedPassword(
                        user,
                        user.PasswordHash,
                        password
                    );

            if (passwordResult ==
                PasswordVerificationResult.Failed)
            {
                _loginAttempts.RecordFailure("admin:" + email);

                ViewBag.Error =
                    "Invalid admin email or password.";

                return View();
            }

            _loginAttempts.Reset("admin:" + email);

            if (user.IsBlocked)
            {
                ViewBag.Error =
                    "This administrator account has been blocked.";

                return View();
            }

            if (user.AccessLevel != 1)
            {
                ViewBag.Error =
                    "You are not authorized as administrator.";

                return View();
            }

            SetUserSession(user);

            return RedirectToAction(
                "AdminDashboard",
                "Home"
            );
        }

        // =====================================================
        // SIGNUP
        // =====================================================

        [HttpGet]
        public IActionResult Signup()
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Signup(
            User user,
            string password,
            string confirmPassword)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            if (user == null)
            {
                ViewBag.Error =
                    "Invalid signup data.";

                return View();
            }

            user.Username =
                user.Username?.Trim()
                ?? string.Empty;

            user.Email =
                user.Email?.Trim()
                ?? string.Empty;

            if (string.IsNullOrWhiteSpace(
                    user.Username) ||
                string.IsNullOrWhiteSpace(
                    user.Email) ||
                string.IsNullOrWhiteSpace(
                    password))
            {
                ViewBag.Error =
                    "Please fill all required fields.";

                return View(user);
            }

            // Same minimum length as Reset Password.
            if (password.Length < 6)
            {
                ViewBag.Error =
                    "Your password must be at least 6 characters long.";

                return View(user);
            }

            if (password !=
                confirmPassword)
            {
                ViewBag.Error =
                    "Password and confirm password do not match.";

                return View(user);
            }

            var existingUser =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.Email ==
                        user.Email);

            if (existingUser != null)
            {
                // Registered before but never verified:
                // send a fresh welcome/verification email
                // instead of a dead-end error.
                if (!existingUser.IsEmailVerified &&
                    existingUser.AccessLevel != 1)
                {
                    if (!VerificationSentRecently(
                            existingUser))
                    {
                        await CreateAndSendVerificationEmailAsync(
                            existingUser);
                    }

                    return RedirectToAction(
                        "CheckEmail",
                        "Account",
                        new
                        {
                            email = existingUser.Email,
                            reason = "pending"
                        }
                    );
                }

                ViewBag.Error =
                    "Email already exists.";

                return View(user);
            }

            // Usernames are shown in chat, exchanges and posts,
            // so two accounts cannot have the same one.
            string usernameLower =
                user.Username.ToLower();

            bool usernameTaken =
                await _context.Users
                    .AnyAsync(item =>
                        item.Username.ToLower() ==
                        usernameLower);

            if (usernameTaken)
            {
                ViewBag.Error =
                    "This username is already taken. Please choose another one.";

                return View(user);
            }

            user.AccessLevel =
                2;

            user.PasswordHash =
                _passwordHasher.HashPassword(
                    user,
                    password
                );

            user.IsEmailVerified =
                false;

            user.IsBlocked =
                false;

            user.IsDeactivated =
                false;

            user.DeactivatedAt =
                null;

            user.CreatedAt =
                DateTime.UtcNow;

            _context.Users.Add(user);

            await _context.SaveChangesAsync();

            // Send the welcome + verification email right away.
            bool emailSent =
                await CreateAndSendVerificationEmailAsync(
                    user);

            return RedirectToAction(
                "CheckEmail",
                "Account",
                new
                {
                    email = user.Email,
                    reason = emailSent
                        ? "sent"
                        : "failed"
                }
            );
        }

        // =====================================================
        // VERIFY EMAIL
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> VerifyEmail(
            string token)
        {
            if (string.IsNullOrWhiteSpace(
                    token))
            {
                TempData["Error"] =
                    "Invalid email verification link.";

                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.EmailVerificationToken ==
                            token &&
                        item.EmailVerificationTokenExpiry >
                            DateTime.UtcNow);

            if (user == null)
            {
                TempData["Error"] =
                    "The email verification link is invalid or has expired.";

                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            user.IsEmailVerified =
                true;

            user.EmailVerificationToken =
                null;

            user.EmailVerificationTokenExpiry =
                null;

            await _context.SaveChangesAsync();

            if (user.IsBlocked ||
                user.IsDeactivated)
            {
                TempData["Success"] =
                    "Email verified successfully.";

                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            // Verified -> sign the user straight in.
            SetUserSession(user);

            TempData["Success"] =
                "Your email is verified. Welcome to Swapster!";

            return RedirectToAction(
                "Dashboard",
                "Home"
            );
        }

        // =====================================================
        // RESEND EMAIL VERIFICATION
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            ResendVerification()
        {
            var user =
                await GetAuthenticatedUserAsync();

            if (user == null)
            {
                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            if (user.IsEmailVerified)
            {
                TempData["Success"] =
                    "Your email is already verified.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            bool emailSent =
                await CreateAndSendVerificationEmailAsync(
                    user);

            if (!emailSent)
            {
                TempData["Error"] =
                    "Verification email could not be sent. Check SMTP settings.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            TempData["Success"] =
                "A new verification link has been sent to your email.";

            return RedirectToAction(
                "MyAccount",
                "Account"
            );
        }

        // =====================================================
        // CHECK YOUR EMAIL (shown after signup)
        // =====================================================

        [HttpGet]
        public IActionResult CheckEmail(
            string? email,
            string? reason)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            ViewBag.Email =
                email?.Trim() ?? string.Empty;

            ViewBag.Reason =
                reason ?? "sent";

            return View();
        }

        // =====================================================
        // RESEND VERIFICATION (no login needed)
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            ResendVerificationEmail(
                string email)
        {
            email =
                email?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(
                    email))
            {
                return RedirectToAction(
                    "Signup",
                    "Account"
                );
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.Email == email);

            if (user != null &&
                user.IsEmailVerified)
            {
                TempData["Success"] =
                    "Your email is already verified. Please log in.";

                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            string reason =
                "resent";

            if (user != null)
            {
                if (VerificationSentRecently(user))
                {
                    reason = "wait";
                }
                else
                {
                    bool sent =
                        await CreateAndSendVerificationEmailAsync(
                            user);

                    reason = sent
                        ? "resent"
                        : "failed";
                }
            }

            return RedirectToAction(
                "CheckEmail",
                "Account",
                new
                {
                    email,
                    reason
                }
            );
        }

        // =====================================================
        // FORGOT PASSWORD
        // =====================================================

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(
            string email)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            email =
                email?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(
                    email))
            {
                ViewBag.Error =
                    "Please enter your email.";

                return View();
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.Email == email);

            if (user == null)
            {
                ViewBag.Error =
                    "Email not found.";

                return View();
            }

            bool emailSent =
                await CreateAndSendPasswordResetEmailAsync(
                    user
                );

            if (!emailSent)
            {
                ViewBag.Error =
                    "Email could not be sent. Check Gmail app password or SMTP settings.";

                var env = HttpContext.RequestServices
                    .GetService<IWebHostEnvironment>();

                if (env != null && env.IsDevelopment() &&
                    !string.IsNullOrEmpty(_emailService.LastError))
                {
                    ViewBag.Error += " Details: " + _emailService.LastError;
                }

                return View();
            }

            ViewBag.Message =
                "Reset link has been sent to your email.";

            return View();
        }

        // =====================================================
        // SETTINGS -> CHANGE PASSWORD
        // Sends reset link to logged-in user's current email.
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            SendPasswordResetLink()
        {
            var user =
                await GetAuthenticatedUserAsync();

            if (user == null)
            {
                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            bool emailSent =
                await CreateAndSendPasswordResetEmailAsync(
                    user
                );

            if (!emailSent)
            {
                TempData["Error"] =
                    "Password reset email could not be sent. Please try again.";

                return RedirectToAction(
                    "Settings",
                    "Home"
                );
            }

            TempData["Success"] =
                "A password reset link has been sent to your email. The link will expire in 15 minutes.";

            return RedirectToAction(
                "Settings",
                "Home"
            );
        }

        // =====================================================
        // RESET PASSWORD GET
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> ResetPassword(
            string token)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            if (string.IsNullOrWhiteSpace(
                    token))
            {
                ViewBag.Invalid = true;

                return View();
            }

            var user =
                await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(item =>
                        item.VerificationToken ==
                            token &&
                        item.TokenExpiry >
                            DateTime.UtcNow);

            if (user == null)
            {
                ViewBag.Invalid = true;

                return View();
            }

            ViewBag.Token =
                token;

            return View();
        }

        // =====================================================
        // RESET PASSWORD POST
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(
            string token,
            string newPassword,
            string confirmPassword)
        {
            ViewData["HideNavbar"] = true;
            ViewData["BodyClass"] = "auth-page";

            if (string.IsNullOrWhiteSpace(
                    token))
            {
                ViewBag.Invalid = true;

                return View();
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.VerificationToken ==
                            token &&
                        item.TokenExpiry >
                            DateTime.UtcNow);

            if (user == null)
            {
                ViewBag.Invalid = true;

                return View();
            }

            ViewBag.Token =
                token;

            if (string.IsNullOrWhiteSpace(
                    newPassword) ||
                newPassword.Length < 6)
            {
                ViewBag.Error =
                    "Your new password must be at least 6 characters long.";

                return View();
            }

            if (newPassword !=
                confirmPassword)
            {
                ViewBag.Error =
                    "Passwords do not match. Please try again.";

                return View();
            }

            user.PasswordHash =
                _passwordHasher.HashPassword(
                    user,
                    newPassword
                );

            // A new password ends any login lock on this email.
            _loginAttempts.Reset(user.Email);

            user.VerificationToken =
                null;

            user.TokenExpiry =
                null;

            // The reset link reached their inbox,
            // so the email is confirmed as well.
            if (!user.IsEmailVerified)
            {
                user.IsEmailVerified =
                    true;

                user.EmailVerificationToken =
                    null;

                user.EmailVerificationTokenExpiry =
                    null;
            }

            await _context.SaveChangesAsync();

            if (user.IsBlocked)
            {
                HttpContext.Session.Clear();

                TempData["Error"] =
                    "Password reset successfully, but your account is blocked by the administrator.";

                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            // Password reset does not reactivate a
            // deactivated account.
            if (user.IsDeactivated)
            {
                HttpContext.Session.Clear();

                TempData["Success"] =
                    "Password reset successfully. Your account is still deactivated and must be reactivated by an administrator.";

                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            SetUserSession(user);

            TempData["Success"] =
                "Your password has been reset. Welcome back!";

            if (user.AccessLevel == 1)
            {
                return RedirectToAction(
                    "AdminDashboard",
                    "Home"
                );
            }

            return RedirectToAction(
                "Dashboard",
                "Home"
            );
        }

        // =====================================================
        // MY ACCOUNT
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> MyAccount()
        {
            ViewData["HideNavbar"] = true;
            ViewData["FullWidth"] = true;
            ViewData["BodyClass"] = "dashboard-page";

            var user =
                await GetAuthenticatedUserAsync();

            if (user == null)
            {
                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            ViewBag.IsEmailVerified =
                user.IsEmailVerified;

            // =====================================================
            // CURRENT PROFILE + AVAILABILITY
            // =====================================================

            var userProfile =
                await _context.UserProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(profile =>
                        profile.UserId ==
                            user.UserId);

            var storedAvailability =
                await _context.UserAvailabilities
                    .AsNoTracking()
                    .Where(item =>
                        item.UserId ==
                            user.UserId &&
                        item.IsActive)
                    .OrderBy(item =>
                        item.StartTime)
                    .ToListAsync();

            int[] orderedDays =
            {
                1, // Monday
                2, // Tuesday
                3, // Wednesday
                4, // Thursday
                5, // Friday
                6, // Saturday
                0  // Sunday
            };

            var availability =
                orderedDays
                    .Select(day =>
                    {
                        var stored =
                            storedAvailability
                                .FirstOrDefault(item =>
                                    item.DayOfWeek ==
                                        day);

                        return new AvailabilityDayViewModel
                        {
                            DayOfWeek =
                                day,

                            DayName =
                                ((DayOfWeek)day)
                                    .ToString(),

                            IsAvailable =
                                stored != null,

                            StartTime =
                                stored?.StartTime,

                            EndTime =
                                stored?.EndTime
                        };
                    })
                    .ToList();

            // Current user's active offered skills
            var mySkills =
                await _context.UserSkills
                    .AsNoTracking()
                    .Where(skill =>
                        skill.UserId ==
                            user.UserId &&
                        skill.IsActive &&
                        !skill.IsDeleted)
                    .OrderByDescending(skill =>
                        skill.SkillId)
                    .ToListAsync();

            // Current user's active wanted skills
            var wantedSkills =
                await _context.UserWantedSkills
                    .AsNoTracking()
                    .Where(skill =>
                        skill.UserId ==
                            user.UserId &&
                        skill.IsActive &&
                        !skill.IsDeleted)
                    .OrderByDescending(skill =>
                        skill.CreatedAt)
                    .ToListAsync();

            // Other users' active offered skills
            var otherOfferedSkills =
                await _context.UserSkills
                    .AsNoTracking()
                    .Include(skill =>
                        skill.User)
                    .Where(skill =>
                        skill.UserId !=
                            user.UserId &&
                        skill.IsActive &&
                        !skill.IsDeleted &&
                        skill.User != null &&
                        !skill.User.IsBlocked &&
                        !skill.User.IsDeactivated)
                    .ToListAsync();

            // Other users' active wanted skills
            var otherWantedSkills =
                await _context.UserWantedSkills
                    .AsNoTracking()
                    .Include(skill =>
                        skill.User)
                    .Where(skill =>
                        skill.UserId !=
                            user.UserId &&
                        skill.IsActive &&
                        !skill.IsDeleted &&
                        skill.User != null &&
                        !skill.User.IsBlocked &&
                        !skill.User.IsDeactivated)
                    .ToListAsync();

            var myWantedNames =
                new HashSet<string>(
                    wantedSkills
                        .Where(skill =>
                            !string.IsNullOrWhiteSpace(
                                skill.SkillName
                            ))
                        .Select(skill =>
                            skill.SkillName.Trim()),
                    StringComparer.OrdinalIgnoreCase
                );

            var myOfferedNames =
                new HashSet<string>(
                    mySkills
                        .Where(skill =>
                            !string.IsNullOrWhiteSpace(
                                skill.SkillName
                            ))
                        .Select(skill =>
                            skill.SkillName.Trim()),
                    StringComparer.OrdinalIgnoreCase
                );

            var candidateUserIds =
                otherOfferedSkills
                    .Where(skill =>
                        myWantedNames.Contains(
                            skill.SkillName.Trim()
                        ))
                    .Select(skill =>
                        skill.UserId)
                    .Distinct()
                    .ToList();

            var recommendedProfiles =
                new List<ProfileRecommendationViewModel>();

            foreach (int candidateUserId
                in candidateUserIds)
            {
                var candidateOffered =
                    otherOfferedSkills
                        .Where(skill =>
                            skill.UserId ==
                            candidateUserId)
                        .ToList();

                var candidateWanted =
                    otherWantedSkills
                        .Where(skill =>
                            skill.UserId ==
                            candidateUserId)
                        .ToList();

                var candidateUser =
                    candidateOffered
                        .Select(skill =>
                            skill.User)
                        .FirstOrDefault(item =>
                            item != null)
                    ??
                    candidateWanted
                        .Select(skill =>
                            skill.User)
                        .FirstOrDefault(item =>
                            item != null);

                if (candidateUser == null)
                {
                    continue;
                }

                var theyTeach =
                    candidateOffered
                        .Where(skill =>
                            myWantedNames.Contains(
                                skill.SkillName.Trim()
                            ))
                        .Select(skill =>
                            skill.SkillName.Trim())
                        .Distinct(
                            StringComparer.OrdinalIgnoreCase
                        )
                        .ToList();

                var youTeach =
                    candidateWanted
                        .Where(skill =>
                            myOfferedNames.Contains(
                                skill.SkillName.Trim()
                            ))
                        .Select(skill =>
                            skill.SkillName.Trim())
                        .Distinct(
                            StringComparer.OrdinalIgnoreCase
                        )
                        .ToList();

                if (!theyTeach.Any())
                {
                    continue;
                }

                recommendedProfiles.Add(
                    new ProfileRecommendationViewModel
                    {
                        UserId =
                            candidateUser.UserId,

                        Username =
                            candidateUser.Username
                            ?? "User",

                        TheyTeach =
                            string.Join(
                                ", ",
                                theyTeach
                            ),

                        YouTeach =
                            youTeach.Any()
                                ? string.Join(
                                    ", ",
                                    youTeach
                                )
                                : "No mutual teaching skill yet",

                        MatchType =
                            youTeach.Any()
                                ? "Mutual Skill Match"
                                : "Learning Match"
                    }
                );
            }

            recommendedProfiles =
                recommendedProfiles
                    .OrderByDescending(profile =>
                        profile.MatchType ==
                        "Mutual Skill Match")
                    .ThenBy(profile =>
                        profile.Username)
                    .Take(8)
                    .ToList();

            var model =
                new MyAccountViewModel
                {
                    Username =
                        user.Username ?? "User",

                    Email =
                        user.Email
                        ?? "Not available",

                    Bio =
                        userProfile?.Bio
                        ?? string.Empty,

                    Interests =
                        userProfile?.Interests
                        ?? string.Empty,

                    Location =
                        userProfile?.Location
                        ?? string.Empty,

                    Gender =
                        userProfile?.Gender
                        ?? string.Empty,

                    Availability =
                        availability,

                    MySkills =
                        mySkills,

                    WantedSkills =
                        wantedSkills,

                    RecommendedProfiles =
                        recommendedProfiles
                };

            return View(model);
        }

        // =====================================================
        // UPDATE PROFILE SEARCH DETAILS + AVAILABILITY
        // Existing profile is updated; missing profile is created.
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(
            MyAccountViewModel model)
        {
            var user =
                await GetAuthenticatedUserAsync();

            if (user == null)
            {
                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            string bio =
                model.Bio?.Trim()
                ?? string.Empty;

            string interests =
                model.Interests?.Trim()
                ?? string.Empty;

            string location =
                model.Location?.Trim()
                ?? string.Empty;

            string gender =
                model.Gender?.Trim()
                ?? string.Empty;

            if (bio.Length > 1000)
            {
                TempData["Error"] =
                    "Bio cannot exceed 1000 characters.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            if (interests.Length > 500)
            {
                TempData["Error"] =
                    "Interests cannot exceed 500 characters.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            if (location.Length > 100)
            {
                TempData["Error"] =
                    "Location cannot exceed 100 characters.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            var allowedGenders =
                new HashSet<string>(
                    new[]
                    {
                        "Male",
                        "Female",
                        "Other",
                        "Prefer not to say"
                    },
                    StringComparer.OrdinalIgnoreCase
                );

            if (!string.IsNullOrWhiteSpace(gender) &&
                !allowedGenders.Contains(gender))
            {
                TempData["Error"] =
                    "Please select a valid gender option.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            if (!string.IsNullOrWhiteSpace(gender))
            {
                gender =
                    allowedGenders
                        .First(item =>
                            string.Equals(
                                item,
                                gender,
                                StringComparison.OrdinalIgnoreCase
                            ));
            }

            var submittedAvailability =
                model.Availability
                ?? new List<AvailabilityDayViewModel>();

            var activeDays =
                submittedAvailability
                    .Where(item =>
                        item.IsAvailable)
                    .GroupBy(item =>
                        item.DayOfWeek)
                    .Select(group =>
                        group.First())
                    .ToList();

            foreach (var day in activeDays)
            {
                if (day.DayOfWeek < 0 ||
                    day.DayOfWeek > 6)
                {
                    TempData["Error"] =
                        "Invalid availability day.";

                    return RedirectToAction(
                        "MyAccount",
                        "Account"
                    );
                }

                if (!day.StartTime.HasValue ||
                    !day.EndTime.HasValue)
                {
                    TempData["Error"] =
                        $"{((DayOfWeek)day.DayOfWeek)} requires both start and end time.";

                    return RedirectToAction(
                        "MyAccount",
                        "Account"
                    );
                }

                if (day.StartTime.Value >=
                    day.EndTime.Value)
                {
                    TempData["Error"] =
                        $"{((DayOfWeek)day.DayOfWeek)} end time must be later than start time.";

                    return RedirectToAction(
                        "MyAccount",
                        "Account"
                    );
                }
            }

            var profile =
                await _context.UserProfiles
                    .FirstOrDefaultAsync(item =>
                        item.UserId ==
                            user.UserId);

            if (profile == null)
            {
                profile =
                    new UserProfile
                    {
                        UserId =
                            user.UserId,

                        Bio =
                            bio,

                        Interests =
                            interests,

                        Location =
                            location,

                        Gender =
                            gender
                    };

                _context.UserProfiles.Add(
                    profile
                );
            }
            else
            {
                // Keep ExperienceLevel and the legacy Skills field
                // exactly as they already are. Actual offered/wanted skills
                // continue to be managed in their dedicated tables.
                profile.Bio =
                    bio;

                profile.Interests =
                    interests;

                profile.Location =
                    location;

                profile.Gender =
                    gender;
            }

            var oldAvailability =
                await _context.UserAvailabilities
                    .Where(item =>
                        item.UserId ==
                            user.UserId)
                    .ToListAsync();

            if (oldAvailability.Any())
            {
                _context.UserAvailabilities
                    .RemoveRange(
                        oldAvailability
                    );
            }

            foreach (var day in activeDays)
            {
                _context.UserAvailabilities.Add(
                    new UserAvailability
                    {
                        UserId =
                            user.UserId,

                        DayOfWeek =
                            day.DayOfWeek,

                        StartTime =
                            day.StartTime!.Value,

                        EndTime =
                            day.EndTime!.Value,

                        IsActive =
                            true
                    }
                );
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Profile details and availability updated successfully.";

            return RedirectToAction(
                "MyAccount",
                "Account"
            );
        }

        // =====================================================
        // LOGOUT
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();

            return RedirectToAction(
                "Login",
                "Account"
            );
        }
    }
}