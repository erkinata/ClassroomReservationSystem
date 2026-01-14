using System.ComponentModel.DataAnnotations;

namespace ClassApp.Models
{
  public class Log
{
    public int Id { get; set; }

    public string UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [MaxLength(50)]
    public string Operation { get; set; } = string.Empty;

    public DateTime Date { get; set; }

    public bool Success { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; } // Optional: for detailed log
    }

}
