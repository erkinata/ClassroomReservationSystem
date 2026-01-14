using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using ClassApp.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using ClassApp.Data;
using Microsoft.EntityFrameworkCore;

namespace ClassApp.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<LoginModel> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _dbContext;

        public LoginModel(
            SignInManager<ApplicationUser> signInManager, 
            ILogger<LoginModel> logger, 
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext dbContext)
        {
            _signInManager = signInManager;
            _logger = logger;
            _userManager = userManager;
            _dbContext = dbContext;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync(string returnUrl = null, bool registered = false)
        {
            if (User.Identity.IsAuthenticated)
            {
                var user = await _userManager.GetUserAsync(User);
                var roles = await _userManager.GetRolesAsync(user);

                if (roles.Contains("Admin"))
                {
                    Response.Redirect("/AdminPages/ControlPanel");
                }
                else if (roles.Contains("Instructor"))
                {
                    Response.Redirect("/UserPages/CurrentReservations");
                }
                else
                {
                    Response.Redirect("/");
                }

                return; // yönlendirmeden sonra devam etmesin
            }

            if (registered)
            {
                TempData["Success"] = "Kayıt başarılı! Giriş yapabilirsiniz.";
            }
            
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl ??= Url.Content("~/");

            // Clear the existing external cookie to ensure a clean login process
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            ReturnUrl = returnUrl;
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                // First check if the user exists and is active
                var user = await _userManager.FindByNameAsync(Input.Email);
                if (user != null && !user.IsActive)
                {
                    ModelState.AddModelError(string.Empty, "This account has been deactivated. Please contact the administrator.");
                    return Page();
                }

                // This doesn't count login failures towards account lockout
                // To enable password failures to trigger account lockout, set lockoutOnFailure: true
                var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);
                if (result.Succeeded)
                {
                    var loggedInUser = await _userManager.FindByNameAsync(Input.Email);

                    if (await _userManager.IsInRoleAsync(loggedInUser, "Admin"))
                        return LocalRedirect("/AdminPages/ControlPanel");
                    else if (await _userManager.IsInRoleAsync(loggedInUser, "Instructor"))
                        return LocalRedirect("/UserPages/CurrentReservations");
                    else
                        return LocalRedirect("/"); // rol yoksa anasayfaya
                }
                if (result.RequiresTwoFactor)
                {
                    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                }
                if (result.IsLockedOut)
                {
                    _logger.LogWarning("User account locked out.");
                    return RedirectToPage("./Lockout");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                    return Page();
                }
            }

            // If we got this far, something failed, redisplay form
            return Page();
        }

        public async Task<IActionResult> OnPostContactAsync(string name, string description)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description))
            {
                TempData["ContactError"] = "Name and message are required.";
                return RedirectToPage();
            }

            var contact = new Contact
            {
                Name = name,
                Description = description,
                Date = DateTime.Now
            };

            _dbContext.Add(contact);
            await _dbContext.SaveChangesAsync();

            TempData["ContactSuccess"] = "Thank you! Your message has been sent successfully.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostFeedbackAsync(int classroomId, string instructorId, int rating, string comment)
        {
            if (classroomId <= 0 || string.IsNullOrWhiteSpace(instructorId) || rating < 1 || rating > 5 || string.IsNullOrWhiteSpace(comment))
            {
                TempData["FeedbackError"] = "All fields are required.";
                return RedirectToPage();
            }

            var feedback = new Feedback
            {
                InstructorId = instructorId,
                ClassroomId = classroomId,
                Rating = rating,
                Comment = comment,
                Date = DateTime.Now,
                IsActive = true
            };

            _dbContext.Feedbacks.Add(feedback);
            await _dbContext.SaveChangesAsync();

            TempData["FeedbackSuccess"] = "Thank you! Your feedback has been submitted successfully.";
            return RedirectToPage();
        }

        public JsonResult OnGetInstructorsByClassroom(int classroomId)
        {
            // Get all instructors who have active reservations in the selected classroom
            var instructorIds = _dbContext.Reservations
                .Where(r => r.ClassroomId == classroomId && r.IsActive)
                .Select(r => r.InstructorId)
                .Distinct()
                .ToList();

            // Get the instructor details
            var instructors = _dbContext.Users
                .Where(u => instructorIds.Contains(u.Id) && u.IsActive)
                .Select(u => new { id = u.Id, name = u.Name })
                .ToList();

            return new JsonResult(instructors);
        }
    }
}