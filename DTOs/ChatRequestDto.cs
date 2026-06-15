using System.ComponentModel.DataAnnotations;

namespace RagBackend.DTOs;

public class ChatRequestDto
{
    [Required, MinLength(1)]
    public string Question { get; set; } = string.Empty;
}