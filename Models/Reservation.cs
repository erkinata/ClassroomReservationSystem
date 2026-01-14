namespace ClassApp.Models
{
   public class Reservation
{
    public int Id { get; set; }

    public string InstructorId { get; set; }
    public ApplicationUser? Instructor { get; set; }

    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    public int TermId { get; set; }
    public Term? Term { get; set; }

    public ReservationStatus Status { get; set; }

    public bool IsRecurring { get; set; } = false;

    public bool IsActive { get; set; } = true;

    public ReservationActionType ActionType { get; set; }

    public enum ReservationStatus
    {
        Pending,
        Approved,
        Rejected
    }

    public enum ReservationActionType
    {
        Create,
        Update,
        Delete
    }
}


}
