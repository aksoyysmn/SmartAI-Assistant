using System.ComponentModel.DataAnnotations;

namespace RagBackend.Models;

public class ChatHistory
{
    public int Id { get; set; }

    [Required]
    public string Question { get; set; } = string.Empty;

    [Required]
    public string Answer { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public long ResponseTimeMs { get; set; }
}