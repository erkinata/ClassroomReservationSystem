using System.ComponentModel.DataAnnotations;

namespace ClassApp.Models
{
public class Term
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    public bool IsActive { get; set; } = true;
}

}
