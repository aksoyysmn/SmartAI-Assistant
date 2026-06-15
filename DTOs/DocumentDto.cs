namespace RagBackend.DTOs;

public class DocumentDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string SizeMb { get; set; } = string.Empty;
    public int? PageCount { get; set; }
    public int ChunkCount { get; set; }
    public DateTime UploadedAt { get; set; }
}