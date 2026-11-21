using System.ComponentModel.DataAnnotations;
using App.Domain.Entities;

namespace App.Application.DTOs.Request;

public sealed record CreateCreativityDto
{
    [Required]
    public CreativityType? Type { get; init; }

    [Required, StringLength(200, MinimumLength = 1)]
    public string? Title { get; init; }

    [Required, StringLength(20000, MinimumLength = 1)]
    public string? Content { get; init; }

    [StringLength(100)]
    public string? Category { get; init; }

    [StringLength(1000)]
    public string? Tags { get; init; }

    [StringLength(500)]
    public string? Dedication { get; init; }

    [StringLength(100)]
    public string? Mood { get; init; }

    [Url, StringLength(2048)]
    public string? MediaUrl { get; init; }

    public CreativityStatus Status { get; init; } = CreativityStatus.Public;
}
