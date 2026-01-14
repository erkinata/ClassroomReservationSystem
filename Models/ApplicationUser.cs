using ClassApp.Models;
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;


public class ApplicationUser : IdentityUser
{
    [MaxLength(50)]
    public string? Name { get; set; }

    public bool IsActive { get; set; } = true;
}

