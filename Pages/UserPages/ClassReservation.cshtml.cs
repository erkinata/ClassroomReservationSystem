using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClassApp.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ClassApp.Models;
using static ClassApp.Models.Reservation;
using System.Net.Http;
using System.Text.Json;

namespace ClassApp.Pages.UserPages
{
    [Authorize(Roles = "Instructor")]
    public class ClassReservationModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHttpClientFactory _clientFactory;

        public ClassReservationModel(
            ApplicationDbContext context, 
            UserManager<ApplicationUser> userManager,
            IHttpClientFactory clientFactory)
        {
            _context = context;
            _userManager = userManager;
            _clientFactory = clientFactory;
        }

        [BindProperty]
        public Reservation Reservation { get; set; } = new();

        [BindProperty]
        public bool IsModification { get; set; } = false;

        public SelectList ClassroomList { get; set; }
        public List<CalendarEvent> CalendarEvents { get; set; } = new();
        public List<Holiday> Holidays { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            // Check if there's an active term
            var activeTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);
            if (activeTerm == null)
            {
                TempData["ErrorMessage"] = "No active academic term is defined. Please contact an administrator.";
                return RedirectToPage("./CurrentReservations");
            }

            // Prepare the classroom dropdown
            ClassroomList = new SelectList(
                await _context.Classrooms.Where(c => c.IsActive).ToListAsync(),
                "Id",
                "Name"
            );

            // Load existing reservations for the calendar
            await LoadCalendarEvents();
            
            // Load Turkish holidays
            await LoadTurkishHolidays();

            // If ID is provided, this is a modification request
            if (id.HasValue)
            {
                var existingReservation = await _context.Reservations
                    .FirstOrDefaultAsync(r => r.Id == id && r.IsActive && r.InstructorId == User.FindFirstValue(ClaimTypes.NameIdentifier));

                if (existingReservation == null)
                {
                    return NotFound();
                }

                Reservation = existingReservation;
                IsModification = true;
            }
            else
            {
                // New reservation
                Reservation.InstructorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                Reservation.Status = ReservationStatus.Pending;
                Reservation.TermId = activeTerm.Id;
                Reservation.ActionType = ReservationActionType.Create;
                
                // Set default start and end times
                var currentDate = DateTime.Today;
                Reservation.StartTime = new DateTime(currentDate.Year, currentDate.Month, currentDate.Day, 9, 0, 0);
                Reservation.EndTime = new DateTime(currentDate.Year, currentDate.Month, currentDate.Day, 10, 0, 0);
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            // Existing validation code remains the same...

            // After validating reservation times and before creating the log entry, add this:

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var activeTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);

            // Create log entry
            var log = new Log
            {
                UserId = userId,
                Date = DateTime.Now,
                Success = true
            };

            if (IsModification)
            {
                // Update existing reservation (existing code)
                var existingReservation = await _context.Reservations
                    .FirstOrDefaultAsync(r => r.Id == Reservation.Id && r.IsActive);

                if (existingReservation == null)
                {
                    return NotFound();
                }

                // Create a new reservation request rather than updating the existing one
                var newReservation = new Reservation
                {
                    InstructorId = userId,
                    ClassroomId = Reservation.ClassroomId,
                    StartTime = Reservation.StartTime,
                    EndTime = Reservation.EndTime,
                    IsRecurring = Reservation.IsRecurring,
                    Status = ReservationStatus.Pending,
                    TermId = activeTerm.Id,
                    ActionType = ReservationActionType.Update,
                    IsActive = true
                };

                _context.Reservations.Add(newReservation);
                log.Operation = "Update Reservation Request";
                var classroom = await _context.Classrooms
                .FirstOrDefaultAsync(c => c.Id == newReservation.ClassroomId);

                log.Description = $"Update request for Classroom: {classroom?.Name}";


            }
            else
            {
                var classroom = await _context.Classrooms
                .FirstOrDefaultAsync(c => c.Id == Reservation.ClassroomId);
                
                // New reservation
                Reservation.InstructorId = userId;
                Reservation.Status = ReservationStatus.Pending;
                Reservation.TermId = activeTerm.Id;
                Reservation.ActionType = ReservationActionType.Create;
                Reservation.IsActive = true;

                _context.Reservations.Add(Reservation);
                log.Operation = "New Reservation Request";
                log.Description = $"New reservation request for Classroom: {classroom?.Name}";
    
            }

            _context.Logs.Add(log);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Your reservation request has been submitted for approval.";
            return RedirectToPage("./CurrentReservations");
        }

        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OnPostCheckConflictAsync()
        {
            if (!ModelState.IsValid)
            {
                return new JsonResult(new { hasConflict = false });
            }

            var hasConflict = await CheckForConflicts();

            // Also check if the date is a holiday
            var isHolidayDate = await IsHoliday(Reservation.StartTime.Date);

            return new JsonResult(new
            {
                hasConflict = hasConflict,
                isHoliday = isHolidayDate,
                isRecurring = Reservation.IsRecurring,
                message = hasConflict
                    ? Reservation.IsRecurring
                        ? "This recurring reservation conflicts with existing reservations."
                        : "This time slot conflicts with an existing reservation."
                    : isHolidayDate
                        ? Reservation.IsRecurring
                            ? "This date falls on a public holiday in Turkey. All occurrences on holidays will be affected."
                            : "This date falls on a public holiday in Turkey."
                        : ""
            });
        }



        private async Task<bool> CheckForConflicts()
        {
            // For single (non-recurring) reservations, check for conflicts with existing reservations
            if (!Reservation.IsRecurring)
            {
                return await CheckForSingleConflict(Reservation.StartTime, Reservation.EndTime);
            }

            // For recurring reservations, check conflicts for all occurrences until end of term
            var activeTerm = await _context.Terms.FirstOrDefaultAsync(t => t.IsActive);
            if (activeTerm == null)
            {
                return false; // Can't check properly without a term
            }

            // Calculate all occurrences of this recurring reservation
            var startDate = Reservation.StartTime.Date;
            var endDate = activeTerm.EndDate.Date;
            var dayOfWeek = startDate.DayOfWeek;

            // Check each weekly occurrence for conflicts
            var currentDate = startDate;
            while (currentDate <= endDate)
            {
                // Calculate start and end times for this occurrence
                var occurrenceStart = new DateTime(
                    currentDate.Year,
                    currentDate.Month,
                    currentDate.Day,
                    Reservation.StartTime.Hour,
                    Reservation.StartTime.Minute,
                    0);

                var occurrenceEnd = new DateTime(
                    currentDate.Year,
                    currentDate.Month,
                    currentDate.Day,
                    Reservation.EndTime.Hour,
                    Reservation.EndTime.Minute,
                    0);

                // Check for conflicts with this occurrence
                var hasConflict = await CheckForSingleConflict(occurrenceStart, occurrenceEnd);
                if (hasConflict)
                {
                    return true; // Found a conflict
                }

                // Move to next week
                currentDate = currentDate.AddDays(7);
            }

            return false; // No conflicts found
        }


        private async Task<bool> CheckForSingleConflict(DateTime start, DateTime end)
        {
            // Check for conflicts with approved reservations
            return await _context.Reservations
                .Where(r => r.IsActive &&
                       r.Status == ReservationStatus.Approved &&
                       r.ClassroomId == Reservation.ClassroomId &&
                       r.Id != Reservation.Id &&
                       ((r.StartTime <= start && r.EndTime > start) ||
                        (r.StartTime < end && r.EndTime >= end) ||
                        (r.StartTime >= start && r.EndTime <= end)))
                .AnyAsync();
        }


        private async Task<bool> IsHoliday(DateTime date)
        {
            if (Holidays == null || !Holidays.Any())
            {
                await LoadTurkishHolidays();
            }

            return Holidays.Any(h => h.Date.Date == date.Date);
        }

        private async Task LoadCalendarEvents()
        {
            // Get all approved reservations
            var approvedReservations = await _context.Reservations
                .Include(r => r.Classroom)
                .Include(r => r.Instructor)
                .Include(r => r.Term)
                .Where(r => r.IsActive && r.Status == ReservationStatus.Approved)
                .ToListAsync();

            CalendarEvents = new List<CalendarEvent>();

            foreach (var reservation in approvedReservations)
            {
                if (!reservation.IsRecurring)
                {
                    // Single event - add as normal
                    CalendarEvents.Add(new CalendarEvent
                    {
                        Title = $"{reservation.Classroom.Name} - {reservation.Instructor.Name}",
                        Start = reservation.StartTime.ToString("yyyy-MM-ddTHH:mm:ss"),
                        End = reservation.EndTime.ToString("yyyy-MM-ddTHH:mm:ss"),
                        Color = reservation.InstructorId == User.FindFirstValue(ClaimTypes.NameIdentifier) ? "#28a745" : "#007bff",
                        IsRecurring = false
                    });
                }
                else
                {
                    // Recurring event - generate all occurrences
                    var startDate = reservation.StartTime.Date;
                    var endOfTerm = reservation.Term.EndDate.Date;
                    var timeStart = reservation.StartTime.TimeOfDay;
                    var timeEnd = reservation.EndTime.TimeOfDay;
                    var dayOfWeek = startDate.DayOfWeek;

                    // Generate all weekly occurrences
                    var currentDate = startDate;
                    while (currentDate <= endOfTerm)
                    {
                        var occurrenceStart = currentDate.Add(timeStart);
                        var occurrenceEnd = currentDate.Add(timeEnd);

                        CalendarEvents.Add(new CalendarEvent
                        {
                            Title = $"{reservation.Classroom.Name} - {reservation.Instructor.Name} (Weekly)",
                            Start = occurrenceStart.ToString("yyyy-MM-ddTHH:mm:ss"),
                            End = occurrenceEnd.ToString("yyyy-MM-ddTHH:mm:ss"),
                            Color = reservation.InstructorId == User.FindFirstValue(ClaimTypes.NameIdentifier) ? "#28a745" : "#007bff",
                            IsRecurring = true,
                            // Add groupId to link recurring events
                            GroupId = $"recurring-{reservation.Id}"
                        });

                        // Move to next week
                        currentDate = currentDate.AddDays(7);
                    }
                }
            }

            // Add holidays to calendar events (existing code remains unchanged)
        }

        
        private async Task LoadTurkishHolidays()
        {
            Holidays = new List<Holiday>();
            
            try
            {
                var client = _clientFactory.CreateClient();
                var currentYear = DateTime.Now.Year;
                var response = await client.GetAsync($"https://date.nager.at/api/v3/PublicHolidays/{currentYear}/TR");
                
                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    var holidays = JsonSerializer.Deserialize<List<ApiHoliday>>(content, new JsonSerializerOptions 
                    { 
                        PropertyNameCaseInsensitive = true 
                    });
                    
                    if (holidays != null)
                    {
                        foreach (var apiHoliday in holidays)
                        {
                            Holidays.Add(new Holiday
                            {
                                Date = DateTime.Parse(apiHoliday.Date),
                                LocalName = apiHoliday.LocalName,
                                Name = apiHoliday.Name
                            });
                            
                            // Add holiday to calendar events
                            CalendarEvents.Add(new CalendarEvent
                            {
                                Title = apiHoliday.LocalName,
                                Start = DateTime.Parse(apiHoliday.Date).ToString("yyyy-MM-dd"),
                                AllDay = true,
                                Color = "#dc3545", // Bootstrap danger red
                                IsHoliday = true
                            });
                        }
                    }
                    else
                    {
                        AddFallbackTurkishHolidays();
                    }
                }
                else
                {
                    // If API fails, add some major Turkish holidays manually
                    AddFallbackTurkishHolidays();
                }
            }
            catch (Exception)
            {
                // If there's an error, add fallback holidays
                AddFallbackTurkishHolidays();
            }
        }
        
        private void AddFallbackTurkishHolidays()
        {
            var currentYear = DateTime.Now.Year;
            
            var fallbackHolidays = new List<Holiday>
            {
                new Holiday { Date = new DateTime(currentYear, 1, 1), LocalName = "Yılbaşı", Name = "New Year's Day" },
                new Holiday { Date = new DateTime(currentYear, 4, 23), LocalName = "Ulusal Egemenlik ve Çocuk Bayramı", Name = "National Sovereignty and Children's Day" },
                new Holiday { Date = new DateTime(currentYear, 5, 1), LocalName = "Emek ve Dayanışma Günü", Name = "Labour Day" },
                new Holiday { Date = new DateTime(currentYear, 5, 19), LocalName = "Atatürk'ü Anma, Gençlik ve Spor Bayramı", Name = "Commemoration of Atatürk, Youth and Sports Day" },
                new Holiday { Date = new DateTime(currentYear, 7, 15), LocalName = "Demokrasi ve Milli Birlik Günü", Name = "Democracy and National Unity Day" },
                new Holiday { Date = new DateTime(currentYear, 8, 30), LocalName = "Zafer Bayramı", Name = "Victory Day" },
                new Holiday { Date = new DateTime(currentYear, 10, 29), LocalName = "Cumhuriyet Bayramı", Name = "Republic Day" }
            };
            
            // Add religious holidays (These dates change every year, this is just for example)
            // In a real application, you'd want to calculate these properly based on the Islamic calendar
            // Or use a more complete API that includes religious holidays
            
            Holidays.AddRange(fallbackHolidays);
            
            // Add holidays to calendar events
            foreach (var holiday in fallbackHolidays)
            {
                CalendarEvents.Add(new CalendarEvent
                {
                    Title = holiday.LocalName,
                    Start = holiday.Date.ToString("yyyy-MM-dd"),
                    AllDay = true,
                    Color = "#dc3545", // Bootstrap danger red
                    IsHoliday = true
                });
            }
        }

        // Model classes for calendar and holidays
        public class CalendarEvent
        {
            public string Title { get; set; }
            public string Start { get; set; }
            public string End { get; set; }
            public string Color { get; set; }
            public bool AllDay { get; set; }
            public bool IsHoliday { get; set; }
            public bool IsRecurring { get; set; }
            public string GroupId { get; set; } // To link recurring events
        }

        
        public class Holiday
        {
            public DateTime Date { get; set; }
            public string LocalName { get; set; }
            public string Name { get; set; }
        }
        
        // Class to deserialize API response
        private class ApiHoliday
        {
            public string Date { get; set; }
            public string LocalName { get; set; }
            public string Name { get; set; }
            public string CountryCode { get; set; }
            public bool Fixed { get; set; }
            public bool Global { get; set; }
            public string[] Counties { get; set; }
            public int? LaunchYear { get; set; }
            public string[] Types { get; set; }
        }
    }
}