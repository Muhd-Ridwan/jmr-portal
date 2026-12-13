namespace api.Data;

public class Parent
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<ParentPhone> ExtraPhones { get; set; } = [];
    public List<Child> Children { get; set; } = [];
}

public class ParentPhone
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Number { get; set; } = string.Empty;
}
