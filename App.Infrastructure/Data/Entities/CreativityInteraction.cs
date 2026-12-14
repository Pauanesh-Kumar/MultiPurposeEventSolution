namespace App.Infrastructure.Data.Entities;

public sealed class CreativityLike
{
    public int CreativityId { get; set; }
    public Guid VisitorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string Reaction { get; set; } = "Like";
    public Creativity Creativity { get; set; } = null!;
}

public sealed class CreativityComment
{
    public int Id { get; set; }
    public int CreativityId { get; set; }
    public int? ParentId { get; set; }
    public CreativityComment? Parent { get; set; }
    public string Name { get; set; } = null!;
    public string Content { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public Creativity Creativity { get; set; } = null!;
}
