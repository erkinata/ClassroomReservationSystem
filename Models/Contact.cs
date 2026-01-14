using System.ComponentModel.DataAnnotations;

public class Contact
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    public DateTime Date { get; set; } = DateTime.Now;
}