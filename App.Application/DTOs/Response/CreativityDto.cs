using App.Domain.Entities;

namespace App.Application.DTOs.Response;

public sealed record CreativityDto
{
    public int Id { get; init; }
    public int AuthorId { get; init; }
    public CreativityType Type { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string? Category { get; init; }
    public string? Tags { get; init; }
    public string? Dedication { get; init; }
    public string? Mood { get; init; }
    public string? MediaUrl { get; init; }
    public CreativityStatus Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
