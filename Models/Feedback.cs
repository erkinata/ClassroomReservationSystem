using System.ComponentModel.DataAnnotations;

namespace ClassApp.Models
{
  public class Feedback
{
    public int Id { get; set; }

    public string InstructorId { get; set; }
    public ApplicationUser? Instructor { get; set; }

    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [MaxLength(500)]
    public string Comment { get; set; } = string.Empty;

    public DateTime Date { get; set; }

    public bool IsActive { get; set; } = true;
}

}
