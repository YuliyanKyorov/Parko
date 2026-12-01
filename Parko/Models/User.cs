using System.ComponentModel.DataAnnotations;

public class User
{
    private string email;

    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; }

    [EmailAddress]
    public string Email { get => email; set => email = value; }
}
