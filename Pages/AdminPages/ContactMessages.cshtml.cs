using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClassApp.Data;
using ClassApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ClassApp.Pages.AdminPages
{
    [Authorize(Roles = "Admin")]
    public class ContactMessagesModel : PageModel
    {
        private readonly ApplicationDbContext _context;

        public ContactMessagesModel(ApplicationDbContext context)
        {
            _context = context;
        }

        public PaginatedList<ContactViewModel> Messages { get; set; }
        public string CurrentFilter { get; set; }
        public string CurrentSort { get; set; }
        public int PageSize { get; set; } = 10;

        public class ContactViewModel
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public DateTime Date { get; set; }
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

            // Get contact messages
            var contactMessages = _context.Set<Contact>().AsQueryable();

            // Apply search filter if provided
            if (!string.IsNullOrEmpty(searchString))
            {
                contactMessages = contactMessages.Where(c => 
                    c.Name.Contains(searchString) || 
                    c.Description.Contains(searchString)
                );
            }

            // Sort by date descending by default
            switch (sortOrder)
            {
                case "name_asc":
                    contactMessages = contactMessages.OrderBy(c => c.Name);
                    break;
                case "name_desc":
                    contactMessages = contactMessages.OrderByDescending(c => c.Name);
                    break;
                case "date_asc":
                    contactMessages = contactMessages.OrderBy(c => c.Date);
                    break;
                default: // date_desc
                    contactMessages = contactMessages.OrderByDescending(c => c.Date);
                    break;
            }

            // Map to view model
            var mappedMessages = await contactMessages.Select(c => new ContactViewModel
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                Date = c.Date
            }).ToListAsync();

            // Create paginated list
            int pageSize = PageSize;
            pageNumber ??= 1;

            Messages = await PaginatedList<ContactViewModel>.CreateFromListAsync(
                mappedMessages, pageNumber.Value, pageSize);

            return Page();
        }

        public async Task<IActionResult> OnGetMessageDetailsAsync(int id)
        {
            var message = await _context.Set<Contact>().FindAsync(id);
            
            if (message == null)
            {
                return new JsonResult(new { success = false, message = "Message not found." });
            }

            return new JsonResult(new
            {
                success = true,
                message = new
                {
                    id = message.Id,
                    name = message.Name,
                    description = message.Description,
                    date = message.Date.ToString("yyyy-MM-dd HH:mm")
                }
            });
        }
    }
}