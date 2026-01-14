using ClassApp.Data;
using ClassApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ClassApp.Pages.AdminPages
{
    [Authorize(Roles = "Admin")]
    public class ReservationRequestsModel : PageModel
    {
        private readonly ApplicationDbContext _context;

        public ReservationRequestsModel(ApplicationDbContext context)
        {
            _context = context;
        }

        public List<Reservation> ApprovedReservations { get; set; } = new List<Reservation>();
        public List<Reservation> PendingReservations { get; set; } = new List<Reservation>();
        public List<Reservation> ConflictingReservations { get; set; } = new List<Reservation>();

        public async Task OnGetAsync()
        {
            // Approved and active reservations
            ApprovedReservations = await _context.Reservations
                .Include(r => r.Instructor)
                .Include(r => r.Classroom)
                .Include(r => r.Term)
                .Where(r => r.Status == Reservation.ReservationStatus.Approved && r.IsActive)
                .OrderBy(r => r.StartTime)
                .ToListAsync();

            // Pending and non-conflicting reservations
            var pendingReservations = await _context.Reservations
                .Include(r => r.Instructor)
                .Include(r => r.Classroom)
                .Include(r => r.Term)
                .Where(r => r.Status == Reservation.ReservationStatus.Pending && r.IsActive)
                .OrderBy(r => r.StartTime)
                .ToListAsync();

            // Detect conflicts
            var conflictingIds = DetectConflicts(pendingReservations);

            // Separate conflicting and non-conflicting reservations
            PendingReservations = pendingReservations.Where(r => !conflictingIds.Contains(r.Id)).ToList();
            
            // Conflicting reservations (both pending and approved)
            ConflictingReservations = await _context.Reservations
                .Include(r => r.Instructor)
                .Include(r => r.Classroom)
                .Include(r => r.Term)
                .Where(r => (conflictingIds.Contains(r.Id) && r.Status == Reservation.ReservationStatus.Pending) || 
                           (r.IsActive && r.Status == Reservation.ReservationStatus.Approved && 
                            conflictingIds.Contains(r.Id)))
                .OrderBy(r => r.StartTime)
                .ToListAsync();
        }

        private HashSet<int> DetectConflicts(List<Reservation> pendingReservations)
        {
            var conflictingIds = new HashSet<int>();

            // Get approved reservations
            var approvedReservations = _context.Reservations
                .Where(r => r.Status == Reservation.ReservationStatus.Approved && r.IsActive)
                .ToList();

            // Conflict checking
            foreach (var pending in pendingReservations)
            {
                // Skip deletion requests from conflict detection (since they target existing reservations)
                if (pending.ActionType == Reservation.ReservationActionType.Delete)
                    continue;

                // Check conflict with approved reservations
                bool hasConflict = approvedReservations.Any(approved => 
                    approved.Id != pending.Id &&
                    approved.ClassroomId == pending.ClassroomId &&
                    pending.StartTime < approved.EndTime &&
                    approved.StartTime < pending.EndTime);

                // Check conflict with other pending reservations
                if (!hasConflict)
                {
                    hasConflict = pendingReservations.Any(other => 
                        other.Id != pending.Id &&
                        other.ClassroomId == pending.ClassroomId &&
                        pending.StartTime < other.EndTime &&
                        other.StartTime < pending.EndTime);
                }

                if (hasConflict)
                {
                    conflictingIds.Add(pending.Id);

                    // Also include conflicting approved reservations
                    var conflictingApproved = approvedReservations.Where(approved => 
                        approved.ClassroomId == pending.ClassroomId && 
                        pending.StartTime < approved.EndTime && 
                        approved.StartTime < pending.EndTime)
                        .Select(a => a.Id);

                    foreach (var id in conflictingApproved)
                    {
                        conflictingIds.Add(id);
                    }
                }
            }

            return conflictingIds;
        }

        public async Task<IActionResult> OnPostApproveAsync(int id)
        {
            // var reservation = await _context.Reservations.FindAsync(id);
            var reservation = await _context.Reservations
            .Include(r => r.Instructor) // Kullanıcının bilgilerine erişebilmek için
            .FirstOrDefaultAsync(r => r.Id == id);
            
            if (reservation == null)
            {
                return NotFound();
            }

            // Fix: Get proper user ID from claims
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Log entry
            var log = new Log
            {
                UserId = userId, // Use the proper user ID
                Operation = "Approve Reservation",
                Date = DateTime.Now,
                Success = true,
                Description = $"Approved Reservation by {reservation.Instructor?.Name ?? "Unknown"}: {reservation.StartTime:yyyy-MM-dd HH:mm} - {reservation.EndTime:yyyy-MM-dd HH:mm}"
            };
            _context.Logs.Add(log);

            // Handle approval based on action type
            switch (reservation.ActionType)
            {
                case Reservation.ReservationActionType.Create:
                    reservation.Status = Reservation.ReservationStatus.Approved;
                    break;
                
                case Reservation.ReservationActionType.Update:
                    // If update is approved, deactivate the old one, approve the new one
                    var oldReservation = await _context.Reservations
                        .Where(r => r.ClassroomId == reservation.ClassroomId &&
                                   r.InstructorId == reservation.InstructorId &&
                                   r.Status == Reservation.ReservationStatus.Approved &&
                                   r.IsActive)
                        .FirstOrDefaultAsync();
                    
                    if (oldReservation != null)
                    {
                        oldReservation.IsActive = false;
                    }
                    
                    reservation.Status = Reservation.ReservationStatus.Approved;
                    break;
                
                case Reservation.ReservationActionType.Delete:
                    // If delete is approved, deactivate the reservation
                    reservation.IsActive = false;
                    break;
            }

            await _context.SaveChangesAsync();
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostRejectAsync(int id)
        {
            var reservation = await _context.Reservations
        .Include(r => r.Instructor)
        .FirstOrDefaultAsync(r => r.Id == id);
        
            
            if (reservation == null)
            {
                return NotFound();
            }

            // Fix: Get proper user ID from claims
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Log entry
            var log = new Log
            {
                UserId = userId, // Use the proper user ID
                Operation = "Reject Reservation",
                Date = DateTime.Now,
                Success = true,
                 Description = $"Rejected Reservation by {reservation.Instructor?.Name ?? "Unknown"}: " +
                      $"{reservation.StartTime:yyyy-MM-dd HH:mm} - {reservation.EndTime:yyyy-MM-dd HH:mm}"
            };
            _context.Logs.Add(log);

            // Rejecting a reservation deactivates it
            reservation.Status = Reservation.ReservationStatus.Rejected;
            reservation.IsActive = false;
            
            await _context.SaveChangesAsync();
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteApprovedAsync(int id)
        {
            var reservation = await _context.Reservations
        .Include(r => r.Instructor)
        .FirstOrDefaultAsync(r => r.Id == id);

            
            if (reservation == null)
            {
                return NotFound();
            }

            // Fix: Get proper user ID from claims
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Log entry
            var log = new Log
            {
                UserId = userId, // Use the proper user ID
                Operation = "Delete Reservation",
                Date = DateTime.Now,
                Success = true,
                 Description = $"Deleted Reservation by {reservation.Instructor?.Name ?? "Unknown"}: " +
                      $"{reservation.StartTime:yyyy-MM-dd HH:mm} - {reservation.EndTime:yyyy-MM-dd HH:mm}"
            };
            _context.Logs.Add(log);

            // Deleting means deactivating the reservation
            reservation.IsActive = false;
            
            await _context.SaveChangesAsync();
            return RedirectToPage();
        }
    }
}