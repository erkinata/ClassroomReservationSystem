
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ClassApp.Data;

using System.Security.Claims;

using ClassApp.Models;

namespace ClassApp.Pages.AdminPages
{
    [Authorize(Roles = "Admin")]
    public class ControlPanelModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public ControlPanelModel(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public Term? ActiveTerm { get; set; }
        public List<Classroom> Classrooms { get; set; } = new List<Classroom>();

        public PaginatedList<ApplicationUser> Users { get; set; } = default!;

        // public List<ApplicationUser> Users { get; set; } = new List<ApplicationUser>(); //pagination added not necessary
        // public List<Log> Logs { get; set; } = new List<Log>();
        public PaginatedList<Log> Logs { get; set; } = default!;



        public async Task OnGetAsync(int? userPageIndex, int? logPageIndex)
        {
            int userPageSize = 10;
            int logPageSize = 10;

            // Get active term
            ActiveTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);

            // Get active classrooms
            Classrooms = await _context.Classrooms
                .Where(c => c.IsActive)
                .ToListAsync();

            // USERS
            var users = _userManager.Users.Where(u => u.IsActive);
            Users = await PaginatedList<ApplicationUser>.CreateAsync(
                users, userPageIndex ?? 1, userPageSize);

            // LOGS
            var logQuery = _context.Logs
                .Include(l => l.User)
                .OrderByDescending(l => l.Date);

            Logs = await PaginatedList<Log>.CreateAsync(
                logQuery, logPageIndex ?? 1, logPageSize);
        }



        //                                                        ACCOUNTS 

        // Get user data for editing
        public async Task<IActionResult> OnGetUserDataAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Instructor";

            return new JsonResult(new
            {
                id = user.Id,
                name = user.Name,
                email = user.Email,
                role = role
            });
        }

        

        



       



        






        //                                               TERM OPERATIONS



        // Save or update term
        public async Task<IActionResult> OnPostSaveTermAsync(int id, string name, DateTime startDate, DateTime endDate)
        {
            if (startDate >= endDate)
            {
                ModelState.AddModelError("", "End date must be after start date");
                return Page();
            }

            try
            {
                Term term;
                string logOperation;

                if (id == 0)
                {
                    // Create new term
                    term = new Term
                    {
                        Name = name,
                        StartDate = startDate,
                        EndDate = endDate,
                        IsActive = true
                    };

                    // Deactivate any other active terms
                    var activeTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);
                    if (activeTerm != null)
                    {
                        activeTerm.IsActive = false;
                        _context.Terms.Update(activeTerm);
                    }

                    _context.Terms.Add(term);
                    logOperation = "Term Creation";
                }
                else
                {
                    // Update existing term
                    term = await _context.Terms.FindAsync(id);
                    if (term == null)
                    {
                        return NotFound();
                    }

                    term.Name = name;
                    term.StartDate = startDate;
                    term.EndDate = endDate;

                    _context.Terms.Update(term);
                    logOperation = "Term Update";

                    // Handle reservations that fall outside the updated term period
                    await DeactivateReservationsOutsideTerm(term);
                }

                // Add log entry
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                _context.Logs.Add(new Log
                {
                    UserId = userId,
                    Operation = logOperation,
                    Date = DateTime.Now,
                    Success = true,
                    Description = $"{logOperation} for {name}"
                });

                await _context.SaveChangesAsync();
                return RedirectToPage();
            }
            catch (Exception ex)
            {
                // Log error
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                _context.Logs.Add(new Log
                {
                    UserId = userId,
                    Operation = "Term Operation",
                    Date = DateTime.Now,
                    Success = false,
                    Description = $"Error: {ex.Message}"
                });
                await _context.SaveChangesAsync();

                ModelState.AddModelError("", "An error occurred while saving the term.");
                return Page();
            }
        }

        // Terminate term
        public async Task<IActionResult> OnPostTerminateTermAsync(int termId)
        {
            try
            {
                var term = await _context.Terms.FindAsync(termId);
                if (term == null)
                {
                    return NotFound();
                }

                // Set term as inactive
                term.IsActive = false;
                _context.Terms.Update(term);

                // Deactivate all reservations in this term
                var reservations = await _context.Reservations
                    .Where(r => r.TermId == termId && r.IsActive)
                    .ToListAsync();

                foreach (var reservation in reservations)
                {
                    reservation.IsActive = false;
                    _context.Reservations.Update(reservation);
                }

                // Add log entry
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                _context.Logs.Add(new Log
                {
                    UserId = userId,
                    Operation = "Term Termination",
                    Date = DateTime.Now,
                    Success = true,
                    Description = $"Term '{term.Name}' terminated"
                });

                await _context.SaveChangesAsync();
                return RedirectToPage();
            }
            catch (Exception ex)
            {
                // Log error
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                _context.Logs.Add(new Log
                {
                    UserId = userId,
                    Operation = "Term Termination",
                    Date = DateTime.Now,
                    Success = false,
                    Description = $"Error: {ex.Message}"
                });
                await _context.SaveChangesAsync();

                ModelState.AddModelError("", "An error occurred while terminating the term.");
                return Page();
            }
        }




        //                                   Helper methods

        // Get user role
        public async Task<string> GetUserRole(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return "Unknown";
            }

            var roles = await _userManager.GetRolesAsync(user);
            return roles.FirstOrDefault() ?? "Instructor";
        }


        // Get feedback for a classroom
        public List<Feedback> GetFeedback(int classroomId)
        {
            return _context.Feedbacks
                .Include(f => f.Instructor)
                .Where(f => f.ClassroomId == classroomId && f.IsActive)
                .OrderByDescending(f => f.Date)
                .ToList();
        }

        // Get reservations for classroom by day and hour
        public List<Reservation> GetReservationsForClassroomDayHour(int classroomId, int dayOfWeek, int hour)
        {
            // First, get any active term
            var activeTerm = _context.Terms.FirstOrDefault(t => t.IsActive);
            if (activeTerm == null)
            {
                return new List<Reservation>();
            }

            // Get all recurrent reservations for this classroom, day, and hour
            return _context.Reservations
    .Include(r => r.Instructor)
    .Where(r => r.ClassroomId == classroomId &&
                r.IsActive &&
                r.Status == Reservation.ReservationStatus.Approved &&
                r.TermId == activeTerm.Id &&
                r.IsRecurring)
    .AsEnumerable() // Veritabanından verileri çeker ve ardından istemci tarafında işlem yapar.
    .Where(r =>
        (int)r.StartTime.DayOfWeek == dayOfWeek &&
        r.StartTime.Hour <= hour &&
        r.EndTime.Hour > hour)
    .ToList(); // Verileri listeye dönüştürür.
        }
        

        // Deactivate reservations outside term period
        private async Task DeactivateReservationsOutsideTerm(Term term)
        {
            var reservationsToDeactivate = await _context.Reservations
                .Where(r =>
                    r.TermId == term.Id &&
                    r.IsActive &&
                    (r.StartTime < term.StartDate || r.EndTime > term.EndDate))
                .ToListAsync();

            foreach (var reservation in reservationsToDeactivate)
            {
                reservation.IsActive = false;
                _context.Reservations.Update(reservation);
            }

            // Log if any reservations were deactivated
            if (reservationsToDeactivate.Any())
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                _context.Logs.Add(new Log
                {
                    UserId = userId,
                    Operation = "Reservations Deactivation",
                    Date = DateTime.Now,
                    Success = true,
                    Description = $"{reservationsToDeactivate.Count} reservations deactivated due to term date change"
                });
            }
        }

        /////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        //                                                     CLASS CRUD CODES - IF NECESSARY FOR FUTURE
        // Save or update classroom
        
            // // Get classroom data for editing
        // public async Task<IActionResult> OnGetClassroomDataAsync(int id)
        // {
        //     var classroom = await _context.Classrooms.FindAsync(id);
        //     if (classroom == null)
        //     {
        //         return NotFound();
        //     }

        //     return new JsonResult(new
        //     {
        //         id = classroom.Id,
        //         name = classroom.Name,
        //         capacity = classroom.Capacity,
        //         description = classroom.Description
        //     });
        // }

        // public async Task<IActionResult> OnPostSaveClassroomAsync(int id, string name, int capacity, string? description)
        // {
        //     try
        //     {
        //         Classroom classroom;
        //         string logOperation;

        //         if (id == 0)
        //         {
        //             // Check if name already exists
        //             if (await _context.Classrooms.AnyAsync(c => c.Name == name && c.IsActive))
        //             {
        //                 ModelState.AddModelError("", "A classroom with this name already exists.");
        //                 return Page();
        //             }

        //             // Create new classroom
        //             classroom = new Classroom
        //             {
        //                 Name = name,
        //                 Capacity = capacity,
        //                 Description = description,
        //                 IsActive = true
        //             };

        //             _context.Classrooms.Add(classroom);
        //             logOperation = "Classroom Creation";
        //         }
        //         else
        //         {
        //             // Update existing classroom
        //             classroom = await _context.Classrooms.FindAsync(id);
        //             if (classroom == null)
        //             {
        //                 return NotFound();
        //             }

        //             // Check if name already exists for other classrooms
        //             if (await _context.Classrooms.AnyAsync(c => c.Name == name && c.Id != id && c.IsActive))
        //             {
        //                 ModelState.AddModelError("", "A classroom with this name already exists.");
        //                 return Page();
        //             }

        //             classroom.Name = name;
        //             classroom.Capacity = capacity;
        //             classroom.Description = description;

        //             _context.Classrooms.Update(classroom);
        //             logOperation = "Classroom Update";
        //         }

        //         // Add log entry
        //         var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        //         _context.Logs.Add(new Log
        //         {
        //             UserId = userId,
        //             Operation = logOperation,
        //             Date = DateTime.Now,
        //             Success = true,
        //             Description = $"{logOperation} for {name}"
        //         });

        //         await _context.SaveChangesAsync();
        //         return RedirectToPage();
        //     }
        //     catch (Exception ex)
        //     {
        //         // Log error
        //         var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        //         _context.Logs.Add(new Log
        //         {
        //             UserId = userId,
        //             Operation = "Classroom Operation",
        //             Date = DateTime.Now,
        //             Success = false,
        //             Description = $"Error: {ex.Message}"
        //         });
        //         await _context.SaveChangesAsync();

        //         ModelState.AddModelError("", "An error occurred while saving the classroom.");
        //         return Page();
        //     }
        // }

        // // Delete classroom (set as inactive)
        // public async Task<IActionResult> OnPostDeleteClassroomAsync(int id)
        // {
        //     try
        //     {
        //         var classroom = await _context.Classrooms.FindAsync(id);
        //         if (classroom == null)
        //         {
        //             return NotFound();
        //         }

        //         // Set as inactive instead of deleting
        //         classroom.IsActive = false;
        //         _context.Classrooms.Update(classroom);

        //         // Add log entry
        //         var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        //         _context.Logs.Add(new Log
        //         {
        //             UserId = userId,
        //             Operation = "Classroom Deletion",
        //             Date = DateTime.Now,
        //             Success = true,
        //             Description = $"Classroom '{classroom.Name}' set as inactive"
        //         });

        //         await _context.SaveChangesAsync();
        //         return new JsonResult(new { success = true });
        //     }
        //     catch (Exception ex)
        //     {
        //         // Log error
        //         var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        //         _context.Logs.Add(new Log
        //         {
        //             UserId = userId,
        //             Operation = "Classroom Deletion",
        //             Date = DateTime.Now,
        //             Success = false,
        //             Description = $"Error: {ex.Message}"
        //         });
        //         await _context.SaveChangesAsync();

        //         return new JsonResult(new { success = false, message = "An error occurred." });
        //     }
        // }


        //Değiştirildi
        // Save or update user
        // public async Task<IActionResult> OnPostSaveUserAsync(string id, string name, string email, string? password, string role)
        // {
        //     try
        //     {
        //         ApplicationUser user;
        //         string logOperation;

        //         if (string.IsNullOrEmpty(id))
        //         {
        //             // Create new user
        //             user = new ApplicationUser
        //             {
        //                 UserName = email,
        //                 Email = email,
        //                 Name = name,
        //                 IsActive = true
        //             };

        //             var result = await _userManager.CreateAsync(user, password ?? "Password123!");
        //             if (!result.Succeeded)
        //             {
        //                 foreach (var error in result.Errors)
        //                 {
        //                     ModelState.AddModelError("", error.Description);
        //                 }
        //                 return Page();
        //             }

        //             // Assign role
        //             await _userManager.AddToRoleAsync(user, role);
        //             logOperation = "User Creation";
        //         }
        //         else
        //         {
        //             // Update existing user
        //             user = await _userManager.FindByIdAsync(id);
        //             if (user == null)
        //             {
        //                 return NotFound();
        //             }

        //             user.Email = email;
        //             user.UserName = email;
        //             user.Name = name;

        //             var result = await _userManager.UpdateAsync(user);
        //             if (!result.Succeeded)
        //             {
        //                 foreach (var error in result.Errors)
        //                 {
        //                     ModelState.AddModelError("", error.Description);
        //                 }
        //                 return Page();
        //             }

        //             // Update password if provided
        //             if (!string.IsNullOrEmpty(password))
        //             {
        //                 var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        //                 var passwordResult = await _userManager.ResetPasswordAsync(user, token, password);

        //                 if (!passwordResult.Succeeded)
        //                 {
        //                     foreach (var error in passwordResult.Errors)
        //                     {
        //                         ModelState.AddModelError("", error.Description);
        //                     }
        //                     return Page();
        //                 }
        //             }

        //             // Update role if needed
        //             var currentRoles = await _userManager.GetRolesAsync(user);
        //             if (!currentRoles.Contains(role))
        //             {
        //                 // Remove from current roles
        //                 await _userManager.RemoveFromRolesAsync(user, currentRoles);
        //                 // Add to new role
        //                 await _userManager.AddToRoleAsync(user, role);
        //             }

        //             logOperation = "User Update";
        //         }

        //         // Add log entry
        //         var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        //         _context.Logs.Add(new Log
        //         {
        //             UserId = userId,
        //             Operation = logOperation,
        //             Date = DateTime.Now,
        //             Success = true,
        //             Description = $"{logOperation} for {email}"
        //         });

        //         await _context.SaveChangesAsync();
        //         return RedirectToPage();
        //     }
        //     catch (Exception ex)
        //     {
        //         // Log error
        //         var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        //         _context.Logs.Add(new Log
        //         {
        //             UserId = userId,
        //             Operation = "User Operation",
        //             Date = DateTime.Now,
        //             Success = false,
        //             Description = $"Error: {ex.Message}"
        //         });
        //         await _context.SaveChangesAsync();

        //         ModelState.AddModelError("", "An error occurred while saving the user.");
        //         return Page();
        //     }
        // }
    }
}