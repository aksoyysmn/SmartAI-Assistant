namespace RagBackend.DTOs;

public class StatsDto
{
    public int TotalDocuments { get; set; }
    public int TotalQuestions { get; set; }
    public int IndexedDocuments { get; set; }
    public int PendingDocuments { get; set; }
    public double AverageResponseSeconds { get; set; }
    public List<RecentDocumentDto> RecentDocuments { get; set; } = new();
    public List<RecentQuestionDto> RecentQuestions { get; set; } = new();
}

public class RecentDocumentDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SizeMb { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class RecentQuestionDto
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime AskedAt { get; set; }
}