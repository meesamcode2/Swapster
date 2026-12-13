using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swapster.Data;
using Swapster.Models;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Swapster.Controllers
{
    public class SkillController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SkillController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        // =====================================================
        // CURRENT USER
        // =====================================================

        private int? GetCurrentUserId()
        {
            return HttpContext.Session.GetInt32("UserId");
        }

        private async Task<User?> GetAuthenticatedUserAsync()
        {
            int? userId =
                GetCurrentUserId();

            if (userId == null)
            {
                return null;
            }

            var user =
                await _context.Users
                    .FirstOrDefaultAsync(item =>
                        item.UserId == userId.Value);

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
        // EXPLORE ACTIVE OFFERED SKILLS
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            int? currentUserId =
                GetCurrentUserId();

            var query =
                _context.UserSkills
                    .AsNoTracking()
                    .Include(skill => skill.User)
                    .Where(skill =>
                        skill.IsActive &&
                        !skill.IsDeleted &&
                        skill.User != null &&
                        !skill.User.IsBlocked &&
                        !skill.User.IsDeactivated);

            if (currentUserId.HasValue)
            {
                query =
                    query.Where(skill =>
                        skill.UserId != currentUserId.Value);
            }

            var skills =
                await query
                    .OrderByDescending(skill =>
                        skill.SkillId)
                    .ToListAsync();

            return View(skills);
        }

        // =====================================================
        // SEARCH ACTIVE OFFERED SKILLS
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Search(
            string? searchTerm,
            string? location,
            string? gender,
            int? dayOfWeek,
            TimeSpan? availableAt)
        {
            int? currentUserId =
                GetCurrentUserId();

            string cleanedSearch =
                searchTerm?.Trim() ?? string.Empty;

            string cleanedLocation =
                location?.Trim() ?? string.Empty;

            string cleanedGender =
                gender?.Trim() ?? string.Empty;

            var query =
                _context.UserSkills
                    .AsNoTracking()
                    .Include(skill => skill.User)
                    .Where(skill =>
                        skill.IsActive &&
                        !skill.IsDeleted &&
                        skill.User != null &&
                        !skill.User.IsBlocked &&
                        !skill.User.IsDeactivated);

            // Do not show the current user's own offered skills.
            if (currentUserId.HasValue)
            {
                query =
                    query.Where(skill =>
                        skill.UserId != currentUserId.Value);
            }

            // Search by skill name, description, or username.
            if (!string.IsNullOrWhiteSpace(
                    cleanedSearch))
            {
                query =
                    query.Where(skill =>
                        skill.SkillName.Contains(
                            cleanedSearch
                        )
                        ||
                        (
                            skill.Description != null &&
                            skill.Description.Contains(
                                cleanedSearch
                            )
                        )
                        ||
                        (
                            skill.User != null &&
                            skill.User.Username.Contains(
                                cleanedSearch
                            )
                        ));
            }

            // Location is stored in UserProfiles.
            if (!string.IsNullOrWhiteSpace(
                    cleanedLocation))
            {
                var locationUserIds =
                    _context.UserProfiles
                        .AsNoTracking()
                        .Where(profile =>
                            profile.Location.Contains(
                                cleanedLocation
                            ))
                        .Select(profile =>
                            profile.UserId);

                query =
                    query.Where(skill =>
                        locationUserIds.Contains(
                            skill.UserId
                        ));
            }

            // Gender is optional and stored in UserProfiles.
            if (!string.IsNullOrWhiteSpace(
                    cleanedGender))
            {
                var genderUserIds =
                    _context.UserProfiles
                        .AsNoTracking()
                        .Where(profile =>
                            profile.Gender ==
                                cleanedGender)
                        .Select(profile =>
                            profile.UserId);

                query =
                    query.Where(skill =>
                        genderUserIds.Contains(
                            skill.UserId
                        ));
            }

            // Availability can be filtered by day, time, or both.
            if (dayOfWeek.HasValue ||
                availableAt.HasValue)
            {
                var availabilityQuery =
                    _context.UserAvailabilities
                        .AsNoTracking()
                        .Where(item =>
                            item.IsActive);

                if (dayOfWeek.HasValue &&
                    dayOfWeek.Value >= 0 &&
                    dayOfWeek.Value <= 6)
                {
                    availabilityQuery =
                        availabilityQuery.Where(item =>
                            item.DayOfWeek ==
                                dayOfWeek.Value);
                }

                if (availableAt.HasValue)
                {
                    TimeSpan requestedTime =
                        availableAt.Value;

                    availabilityQuery =
                        availabilityQuery.Where(item =>
                            item.StartTime <=
                                requestedTime &&
                            item.EndTime >=
                                requestedTime);
                }

                var availableUserIds =
                    availabilityQuery
                        .Select(item =>
                            item.UserId);

                query =
                    query.Where(skill =>
                        availableUserIds.Contains(
                            skill.UserId
                        ));
            }

            var skills =
                await query
                    .OrderByDescending(skill =>
                        skill.SkillId)
                    .ToListAsync();

            ViewBag.SearchTerm =
                cleanedSearch;

            ViewBag.Location =
                cleanedLocation;

            ViewBag.Gender =
                cleanedGender;

            ViewBag.DayOfWeek =
                dayOfWeek;

            ViewBag.AvailableAt =
                availableAt.HasValue
                    ? availableAt.Value.ToString(
                        @"hh\:mm"
                    )
                    : string.Empty;

            return View(
                "Index",
                skills
            );
        }

        // =====================================================
        // CREATE SKILL GET
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Create()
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

            if (!user.IsEmailVerified)
            {
                TempData["Error"] =
                    "Please verify your email before adding skills.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            return View(
                new AddSkillViewModel()
            );
        }

        // =====================================================
        // CREATE OFFERED + WANTED SKILL
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            AddSkillViewModel model,
            string? returnUrl = null)
        {
            var currentUser =
                await GetAuthenticatedUserAsync();

            if (currentUser == null)
            {
                return RedirectToAction(
                    "Login",
                    "Account"
                );
            }

            if (!currentUser.IsEmailVerified)
            {
                TempData["Error"] =
                    "Please verify your email before publishing a skill swap entry.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            string offeredSkillName =
                model.OfferedSkillName?.Trim()
                ?? string.Empty;

            string wantedSkillName =
                model.WantedSkillName?.Trim()
                ?? string.Empty;

            string description =
                model.Description?.Trim()
                ?? string.Empty;

            // =================================================
            // VALIDATION
            // =================================================

            if (string.IsNullOrWhiteSpace(
                    offeredSkillName))
            {
                ModelState.AddModelError(
                    nameof(model.OfferedSkillName),
                    "Offered skill name is required."
                );
            }

            if (string.IsNullOrWhiteSpace(
                    wantedSkillName))
            {
                ModelState.AddModelError(
                    nameof(model.WantedSkillName),
                    "Wanted skill name is required."
                );
            }

            if (model.ProficiencyLevel < 1 ||
                model.ProficiencyLevel > 5)
            {
                ModelState.AddModelError(
                    nameof(model.ProficiencyLevel),
                    "Proficiency level must be between 1 and 5."
                );
            }

            if (model.DesiredLevel < 1 ||
                model.DesiredLevel > 5)
            {
                ModelState.AddModelError(
                    nameof(model.DesiredLevel),
                    "Desired level must be between 1 and 5."
                );
            }

            if (!ModelState.IsValid)
            {
                return HandleInvalidCreateModel(
                    model,
                    returnUrl
                );
            }

            int userId =
                currentUser.UserId;

            // =================================================
            // DUPLICATE ACTIVE OFFERED SKILL CHECK
            // =================================================

            bool offeredSkillExists =
                await _context.UserSkills
                    .AnyAsync(skill =>
                        skill.UserId == userId &&
                        skill.IsActive &&
                        !skill.IsDeleted &&
                        skill.SkillName.ToLower() ==
                        offeredSkillName.ToLower());

            if (offeredSkillExists)
            {
                ModelState.AddModelError(
                    nameof(model.OfferedSkillName),
                    "You have already added this teaching skill."
                );
            }

            // =================================================
            // DUPLICATE ACTIVE WANTED SKILL CHECK
            // =================================================

            bool wantedSkillExists =
                await _context.UserWantedSkills
                    .AnyAsync(skill =>
                        skill.UserId == userId &&
                        skill.IsActive &&
                        !skill.IsDeleted &&
                        skill.SkillName.ToLower() ==
                        wantedSkillName.ToLower());

            if (wantedSkillExists)
            {
                ModelState.AddModelError(
                    nameof(model.WantedSkillName),
                    "You have already added this learning goal."
                );
            }

            if (!ModelState.IsValid)
            {
                return HandleInvalidCreateModel(
                    model,
                    returnUrl
                );
            }

            // =================================================
            // CREATE OFFERED SKILL
            // =================================================

            var userSkill =
                new UserSkill
                {
                    SkillName =
                        offeredSkillName,

                    ProficiencyLevel =
                        model.ProficiencyLevel,

                    Description =
                        description,

                    UserId =
                        userId,

                    IsActive =
                        true,

                    IsDeleted =
                        false,

                    AdminNote =
                        null
                };

            // =================================================
            // CREATE WANTED SKILL
            // =================================================

            var userWantedSkill =
                new UserWantedSkill
                {
                    SkillName =
                        wantedSkillName,

                    DesiredLevel =
                        model.DesiredLevel,

                    UserId =
                        userId,

                    CreatedAt =
                        DateTime.UtcNow,

                    IsActive =
                        true,

                    IsDeleted =
                        false,

                    AdminNote =
                        null
                };

            _context.UserSkills.Add(
                userSkill
            );

            _context.UserWantedSkills.Add(
                userWantedSkill
            );

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Skill swap entry published successfully.";

            if (string.Equals(
                    returnUrl,
                    "MyAccount",
                    StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            return RedirectToAction(
                "Dashboard",
                "Home"
            );
        }

        // =====================================================
        // USER SOFT DELETE OFFERED SKILL
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(
            int id)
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

            var skill =
                await _context.UserSkills
                    .FirstOrDefaultAsync(item =>
                        item.SkillId == id &&
                        item.UserId == user.UserId &&
                        !item.IsDeleted);

            if (skill == null)
            {
                TempData["Error"] =
                    "Teaching skill was not found.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            skill.IsActive =
                false;

            skill.IsDeleted =
                true;

            skill.AdminNote =
                "Removed by the skill owner.";

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Teaching skill removed successfully.";

            return RedirectToAction(
                "MyAccount",
                "Account"
            );
        }

        // =====================================================
        // USER SOFT DELETE WANTED SKILL
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteWantedSkill(
            int id)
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

            var wantedSkill =
                await _context.UserWantedSkills
                    .FirstOrDefaultAsync(item =>
                        item.WantedSkillId == id &&
                        item.UserId == user.UserId &&
                        !item.IsDeleted);

            if (wantedSkill == null)
            {
                TempData["Error"] =
                    "Learning goal was not found.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            wantedSkill.IsActive =
                false;

            wantedSkill.IsDeleted =
                true;

            wantedSkill.AdminNote =
                "Removed by the skill owner.";

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Learning goal removed successfully.";

            return RedirectToAction(
                "MyAccount",
                "Account"
            );
        }

        // =====================================================
        // USER EDIT OFFERED SKILL
        // Name, description and level can be changed from
        // My Account instead of deleting and adding again.
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            string skillName,
            string? description,
            int proficiencyLevel)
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

            var skill =
                await _context.UserSkills
                    .FirstOrDefaultAsync(item =>
                        item.SkillId == id &&
                        item.UserId == user.UserId &&
                        !item.IsDeleted);

            if (skill == null)
            {
                TempData["Error"] =
                    "Teaching skill was not found.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            skillName =
                skillName?.Trim() ?? string.Empty;

            description =
                description?.Trim() ?? string.Empty;

            string? error = null;

            if (skillName.Length < 2 ||
                skillName.Length > 50)
            {
                error = "Skill name must be between 2 and 50 characters.";
            }
            else if (description.Length > 500)
            {
                error = "Description cannot exceed 500 characters.";
            }
            else if (proficiencyLevel < 1 ||
                     proficiencyLevel > 5)
            {
                error = "Please choose a valid level.";
            }
            else
            {
                string nameLower =
                    skillName.ToLower();

                bool duplicate =
                    await _context.UserSkills
                        .AnyAsync(item =>
                            item.UserId == user.UserId &&
                            item.SkillId != id &&
                            item.IsActive &&
                            !item.IsDeleted &&
                            item.SkillName.ToLower() == nameLower);

                if (duplicate)
                {
                    error = "You already teach a skill with this name.";
                }
            }

            if (error != null)
            {
                TempData["Error"] =
                    error;

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            skill.SkillName =
                skillName;

            skill.Description =
                description;

            skill.ProficiencyLevel =
                proficiencyLevel;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Teaching skill updated successfully.";

            return RedirectToAction(
                "MyAccount",
                "Account"
            );
        }

        // =====================================================
        // USER EDIT WANTED SKILL
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditWantedSkill(
            int id,
            string skillName,
            int desiredLevel)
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

            var wantedSkill =
                await _context.UserWantedSkills
                    .FirstOrDefaultAsync(item =>
                        item.WantedSkillId == id &&
                        item.UserId == user.UserId &&
                        !item.IsDeleted);

            if (wantedSkill == null)
            {
                TempData["Error"] =
                    "Learning goal was not found.";

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            skillName =
                skillName?.Trim() ?? string.Empty;

            string? error = null;

            if (skillName.Length < 2 ||
                skillName.Length > 50)
            {
                error = "Skill name must be between 2 and 50 characters.";
            }
            else if (desiredLevel < 1 ||
                     desiredLevel > 5)
            {
                error = "Please choose a valid target level.";
            }
            else
            {
                string nameLower =
                    skillName.ToLower();

                bool duplicate =
                    await _context.UserWantedSkills
                        .AnyAsync(item =>
                            item.UserId == user.UserId &&
                            item.WantedSkillId != id &&
                            item.IsActive &&
                            !item.IsDeleted &&
                            item.SkillName.ToLower() == nameLower);

                if (duplicate)
                {
                    error = "You already have a learning goal with this name.";
                }
            }

            if (error != null)
            {
                TempData["Error"] =
                    error;

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            wantedSkill.SkillName =
                skillName;

            wantedSkill.DesiredLevel =
                desiredLevel;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Learning goal updated successfully.";

            return RedirectToAction(
                "MyAccount",
                "Account"
            );
        }

        // =====================================================
        // INVALID CREATE MODEL HELPER
        // =====================================================

        private IActionResult HandleInvalidCreateModel(
            AddSkillViewModel model,
            string? returnUrl)
        {
            if (string.Equals(
                    returnUrl,
                    "MyAccount",
                    StringComparison.OrdinalIgnoreCase))
            {
                string errorMessage =
                    ModelState.Values
                        .SelectMany(value =>
                            value.Errors)
                        .Select(error =>
                            error.ErrorMessage)
                        .FirstOrDefault()
                    ?? "Please enter valid skill information.";

                TempData["Error"] =
                    errorMessage;

                return RedirectToAction(
                    "MyAccount",
                    "Account"
                );
            }

            return View(
                "Create",
                model
            );
        }
    }
}