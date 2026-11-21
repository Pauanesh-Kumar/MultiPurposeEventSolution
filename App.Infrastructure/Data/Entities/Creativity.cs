namespace App.Infrastructure.Data.Entities;

public partial class Creativity
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public string Type { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Content { get; set; } = null!;
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string? Dedication { get; set; }
    public string? Mood { get; set; }
    public string? MediaUrl { get; set; }
    public int Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public virtual User Author { get; set; } = null!;
}
