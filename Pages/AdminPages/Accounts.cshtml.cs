using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using ClassApp.Data;
using ClassApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClassApp.Pages.AdminPages
{
    [Authorize(Roles = "Admin")]
    public class AccountsModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;

        public AccountsModel(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        public PaginatedList<UserViewModel> Users { get; set; }
        public string CurrentFilter { get; set; }
        public string CurrentSort { get; set; }
        public int PageSize { get; set; } = 10;
        public List<SelectListItem> AvailableRoles { get; set; }

        public class InputModel
        {
            [Required]
            [StringLength(50, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 2)]
            public string Name { get; set; }

            [Required]
            [EmailAddress]
            public string Email { get; set; }

            [Required] // Changed to required
            [StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 6)]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            [Required]
            public string RoleId { get; set; }

            public string UserId { get; set; }
        }

        public class UserViewModel
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Email { get; set; }
            public string Role { get; set; }
            public double Score { get; set; }
            public bool IsCurrentUser { get; set; }
            public bool IsSpecialAdmin { get; set; }
        }


        public async Task<IActionResult> OnGetAsync(string sortOrder, string currentFilter, string searchString, int? pageNumber)
        {
            CurrentSort = sortOrder;
            
            if (searchString != null)
            {
                pageNumber = 1;
            }
            else
            {
                searchString = currentFilter;
            }

            CurrentFilter = searchString;

            // Get available roles
            AvailableRoles = await _roleManager.Roles
                .Select(r => new SelectListItem { Value = r.Id, Text = r.Name })
                .ToListAsync();

            // Get all active users
            var activeUsers = _userManager.Users.Where(u => u.IsActive);

            // Apply search filter if provided
            if (!string.IsNullOrEmpty(searchString))
            {
                activeUsers = activeUsers.Where(u => 
                    u.Name.Contains(searchString) || 
                    u.Email.Contains(searchString)
                );
            }

            // Sort users by name by default
            activeUsers = activeUsers.OrderBy(u => u.Name);

            // Create list of users with roles and scores
            var userList = new List<UserViewModel>();
            var currentUserId = _userManager.GetUserId(User);

            foreach (var user in await activeUsers.ToListAsync())
            {
                var roles = await _userManager.GetRolesAsync(user);
                var role = roles.FirstOrDefault() ?? "No Role";

                // Calculate average feedback score
                var avgScore = await _context.Feedbacks
                    .Where(f => f.InstructorId == user.Id && f.IsActive)
                    .Select(f => f.Rating)
                    .DefaultIfEmpty()
                    .AverageAsync();

                userList.Add(new UserViewModel
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = role,
                    Score = avgScore,
                    IsCurrentUser = user.Id == currentUserId,
                    IsSpecialAdmin = user.Email == "admin@example.com"
                });
            }

            int pageSize = PageSize;
            pageNumber ??= 1;

            Users = await PaginatedList<UserViewModel>.CreateFromListAsync(
            userList, pageNumber.Value, pageSize);

            return Page();
        }

        public async Task<IActionResult> OnPostCreateAsync([FromBody] InputModel input)
        {
            // Clear ModelState to handle validation manually
            ModelState.Clear();
            
            // Manual validation
            if (string.IsNullOrEmpty(input.Name))
                ModelState.AddModelError("Name", "Name is required");
                
            if (string.IsNullOrEmpty(input.Email))
                ModelState.AddModelError("Email", "Email is required");
            
            if (string.IsNullOrEmpty(input.Password))
                ModelState.AddModelError("Password", "Password is required");
                
            if (string.IsNullOrEmpty(input.RoleId))
                ModelState.AddModelError("RoleId", "Role is required");

            if (!ModelState.IsValid)
            {
                return new JsonResult(new { success = false, message = "Invalid input data", errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage) });
            }

            // Check if email already exists
            var existingUser = await _userManager.FindByEmailAsync(input.Email);
            if (existingUser != null)
            {
                return new JsonResult(new { success = false, message = "Email is already in use." });
            }

            var role = await _roleManager.FindByIdAsync(input.RoleId);
            if (role == null)
            {
                return new JsonResult(new { success = false, message = "Selected role is invalid." });
            }

            var user = new ApplicationUser
            {
                UserName = input.Email,
                Email = input.Email,
                Name = input.Name,
                IsActive = true
            };

            // Always use provided password - remove random password generation
            var result = await _userManager.CreateAsync(user, input.Password);

            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(user, role.Name);
                
                // Log the action
                _context.Logs.Add(new Log
                {
                    UserId = _userManager.GetUserId(User),
                    Operation = "Account Creation",
                    Date = DateTime.Now,
                    Success = true,
                    Description = $"Created account for {user.Email} with role {role.Name}"
                });
                await _context.SaveChangesAsync();

                return new JsonResult(new { success = true, message = "User created successfully." });
            }

            return new JsonResult(new { success = false, message = "Failed to create user.", errors = result.Errors.Select(e => e.Description) });
        }

        public async Task<IActionResult> OnPostEditAsync([FromBody] InputModel input)
        {
            // For edit, password is optional, so we'll only validate other fields
            ModelState.Clear();
            
            if (string.IsNullOrEmpty(input.Name))
                ModelState.AddModelError("Name", "Name is required");
                
            if (string.IsNullOrEmpty(input.Email))
                ModelState.AddModelError("Email", "Email is required");
                
            if (string.IsNullOrEmpty(input.RoleId))
                ModelState.AddModelError("RoleId", "Role is required");
                
            if (string.IsNullOrEmpty(input.UserId))
                ModelState.AddModelError("UserId", "User ID is required");

            if (!ModelState.IsValid)
            {
                return new JsonResult(new { success = false, message = "Invalid input data", errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage) });
            }

            var user = await _userManager.FindByIdAsync(input.UserId);
            if (user == null)
            {
                return new JsonResult(new { success = false, message = "User not found." });
            }

            // Check if this is the special admin account
            if (user.Email == "admin@example.com")
            {
                return new JsonResult(new { success = false, message = "Cannot modify the special admin account." });
            }

            // Check if email already exists (but not for this user)
            var existingUser = await _userManager.FindByEmailAsync(input.Email);
            if (existingUser != null && existingUser.Id != user.Id)
            {
                return new JsonResult(new { success = false, message = "Email is already in use by another account." });
            }

            user.Name = input.Name;
            
            // Update email if changed
            if (user.Email != input.Email)
            {
                user.Email = input.Email;
                user.UserName = input.Email; // Username is the same as email in this application
            }

            var result = await _userManager.UpdateAsync(user);

            // Update password if provided
            if (!string.IsNullOrEmpty(input.Password))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var passwordResult = await _userManager.ResetPasswordAsync(user, token, input.Password);
                
                if (!passwordResult.Succeeded)
                {
                    return new JsonResult(new { success = false, message = "Failed to update password.", errors = passwordResult.Errors.Select(e => e.Description) });
                }
            }

            // Update role if needed
            var currentRole = (await _userManager.GetRolesAsync(user)).FirstOrDefault();
            var newRole = await _roleManager.FindByIdAsync(input.RoleId);
            
            if (newRole != null && currentRole != newRole.Name)
            {
                if (currentRole != null)
                {
                    await _userManager.RemoveFromRoleAsync(user, currentRole);
                }
                await _userManager.AddToRoleAsync(user, newRole.Name);
            }

            if (result.Succeeded)
            {
                // Log the action
                _context.Logs.Add(new Log
                {
                    UserId = _userManager.GetUserId(User),
                    Operation = "Account Edit",
                    Date = DateTime.Now,
                    Success = true,
                    Description = $"Updated account for {user.Email}"
                });
                await _context.SaveChangesAsync();

                return new JsonResult(new { success = true, message = "User updated successfully." });
            }

            return new JsonResult(new { success = false, message = "Failed to update user.", errors = result.Errors.Select(e => e.Description) });
        }


        public async Task<IActionResult> OnPostDeleteAsync([FromBody] string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return new JsonResult(new { success = false, message = "Invalid user ID." });
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return new JsonResult(new { success = false, message = "User not found." });
            }

            // Check if this is the special admin account //User cant see the button anyway
            if (user.Email == "admin@example.com")
            {
                return new JsonResult(new { success = false, message = "Cannot delete the special admin account." });
            }

            // Check if trying to delete current user
            if (user.Id == _userManager.GetUserId(User))
            {
                return new JsonResult(new { success = false, message = "Cannot delete your own account." });
            }

            // Set as inactive instead of deleting
            user.IsActive = false;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {

                // deactivate the user's reservations.
                var reservations = _context.Reservations
            .Where(r => r.InstructorId == user.Id && r.IsActive)
            .ToList();

                foreach (var reservation in reservations)
                 {
                 reservation.IsActive = false;
                 reservation.ActionType = Reservation.ReservationActionType.Delete;
                }

                // Save to the db
                _context.Reservations.UpdateRange(reservations);

                // Log the action
                _context.Logs.Add(new Log
                {
                    UserId = _userManager.GetUserId(User),
                    Operation = "Account Deletion",
                    Date = DateTime.Now,
                    Success = true,
                    Description = $"Deleted account for {user.Email} and deleted {reservations.Count} reservations."
                });
                await _context.SaveChangesAsync();

                return new JsonResult(new { success = true, message = "User Deleted successfully." });
            }

            return new JsonResult(new { success = false, message = "Failed to Delete user.", errors = result.Errors.Select(e => e.Description) });
        }


        public async Task<IActionResult> OnGetUserDetailsAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return new JsonResult(new { success = false, message = "User not found." });
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault();
            var roleId = "";

            if (!string.IsNullOrEmpty(role))
            {
                var roleEntity = await _roleManager.FindByNameAsync(role);
                roleId = roleEntity?.Id;
            }

            return new JsonResult(new
            {
                success = true,
                user = new
                {
                    id = user.Id,
                    name = user.Name,
                    email = user.Email,
                    roleId = roleId
                }
            });
        }

       
    }
}