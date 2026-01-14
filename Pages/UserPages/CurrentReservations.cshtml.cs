using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClassApp.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using static ClassApp.Models.Reservation;
using ClassApp.Models;

namespace ClassApp.Pages.UserPages
{
    [Authorize(Roles = "Instructor")]
    public class CurrentReservationsModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CurrentReservationsModel(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public List<Reservation> ApprovedReservations { get; set; } = new();
        public List<Reservation> PendingReservations { get; set; } = new();

        public async Task<IActionResult> OnGetAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Check if there's an active term
            var activeTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);
            if (activeTerm == null)
            {
                TempData["ErrorMessage"] = "No active academic term is defined. Please contact an administrator.";
                return Page();
            }

            // Get approved reservations
            ApprovedReservations = await _context.Reservations
                .Include(r => r.Classroom)
                .Where(r => r.InstructorId == userId && 
                       r.IsActive && 
                       r.Status == ReservationStatus.Approved &&
                       r.TermId == activeTerm.Id)
                .OrderBy(r => r.StartTime)
                .ToListAsync();

            // Get pending reservations
            PendingReservations = await _context.Reservations
                .Include(r => r.Classroom)
                .Where(r => r.InstructorId == userId && 
                       r.IsActive && 
                       r.Status == ReservationStatus.Pending &&
                       r.TermId == activeTerm.Id)
                .OrderBy(r => r.StartTime)
                .ToListAsync();

            return Page();
        }

        public async Task<IActionResult> OnPostDeleteAsync(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            
            // Check if there's an active term
            var activeTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);
            if (activeTerm == null)
            {
                TempData["ErrorMessage"] = "No active academic term is defined.";
                return RedirectToPage();
            }

            // Find the reservation to delete
            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(r => r.Id == id && 
                                   r.InstructorId == userId && 
                                   r.IsActive && 
                                   r.Status == ReservationStatus.Approved);

            if (reservation == null)
            {
                return NotFound();
            }

            // Instead of direct deletion, create a deletion request
            var deleteRequest = new Reservation
            {
                InstructorId = userId,
                ClassroomId = reservation.ClassroomId,
                StartTime = reservation.StartTime,
                EndTime = reservation.EndTime,
                IsRecurring = reservation.IsRecurring,
                Status = ReservationStatus.Pending,
                TermId = activeTerm.Id,
                ActionType = ReservationActionType.Delete,
                IsActive = true
            };

            _context.Reservations.Add(deleteRequest);

            // Create log entry
            var log = new Log
            {
                UserId = userId,
                Operation = "Delete Reservation Request",
                Date = DateTime.Now,
                Success = true,
                Description = $"Delete request for reservation ID: {reservation.Id}, Classroom ID: {reservation.ClassroomId}"
            };
            _context.Logs.Add(log);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Delete request has been submitted for approval.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostCancelRequestAsync(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Find the pending reservation request
            var pendingRequest = await _context.Reservations
                .FirstOrDefaultAsync(r => r.Id == id && 
                                   r.InstructorId == userId && 
                                   r.IsActive && 
                                   r.Status == ReservationStatus.Pending);

            if (pendingRequest == null)
            {
                return NotFound();
            }

            // Set the request to inactive (soft delete)
            pendingRequest.IsActive = false;

            // Create log entry
            var log = new Log
            {
                UserId = userId,
                Operation = "Cancel Reservation Request",
                Date = DateTime.Now,
                Success = true,
                Description = $"Cancelled reservation request ID: {pendingRequest.Id}, Classroom ID: {pendingRequest.ClassroomId}"
            };
            _context.Logs.Add(log);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Reservation request has been cancelled.";
            return RedirectToPage();
        }
    }
}