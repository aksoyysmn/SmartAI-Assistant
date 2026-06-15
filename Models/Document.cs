using System.ComponentModel.DataAnnotations;

namespace RagBackend.Models;

public enum DocumentStatus
{
    Processing,
    Completed,
    Failed
}

public class Document
{
    public int Id { get; set; }

    [Required, MaxLength(500)]
    public string FileName { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, MaxLength(1000)]
    public string FilePath { get; set; } = string.Empty;

    [MaxLength(20)]
    public string FileType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public DocumentStatus Status { get; set; } = DocumentStatus.Processing;

    public bool IsIndexed { get; set; } = false;

    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    public int? PageCount { get; set; }

    public int ChunkCount { get; set; } = 0;

    public ICollection<DocumentChunk> Chunks { get; set; } = new List<DocumentChunk>();
}