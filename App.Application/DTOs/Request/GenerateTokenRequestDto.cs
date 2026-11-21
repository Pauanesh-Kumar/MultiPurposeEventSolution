using System.ComponentModel.DataAnnotations;

namespace App.Application.DTOs.Request
{
    public class GenerateTokenRequestDto
    {
        [Required]
        public string Email { get; set; } = default!;

        [Required]
        public string Password { get; set; } = default!;
    }
}
