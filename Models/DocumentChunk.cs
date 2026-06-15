using System.ComponentModel.DataAnnotations;

namespace RagBackend.Models;

public class DocumentChunk
{
    public int Id { get; set; }

    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;

    [Required]
    public string Content { get; set; } = string.Empty;

    public int ChunkIndex { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}