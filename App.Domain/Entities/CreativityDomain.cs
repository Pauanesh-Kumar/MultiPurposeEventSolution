namespace App.Domain.Entities;

public enum CreativityType
{
    Poetry,
    Story,
    Song,
    VisualArt,
    Photography,
    Other
}

public enum CreativityStatus
{
    Public,
    Private,
    Draft
}

public sealed class CreativityDomain
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public CreativityType Type { get; set; }
    public required string Title { get; set; }
    public required string Content { get; set; }
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string? Dedication { get; set; }
    public string? Mood { get; set; }
    public string? MediaUrl { get; set; }
    public CreativityStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
