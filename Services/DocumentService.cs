using RagBackend.Data;
using RagBackend.DTOs;
using RagBackend.Models;
using Microsoft.EntityFrameworkCore;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using Wordprocessing = DocumentFormat.OpenXml.Wordprocessing;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;

namespace RagBackend.Services;

public class DocumentService
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<DocumentService> _logger;
    private readonly DocumentProcessingService _processor;

    private static readonly string[] AllowedExtensions = { ".pdf", ".docx", ".txt", ".pptx" };
    private const long MaxFileSizeBytes = 200 * 1024 * 1024;

    public DocumentService(
        AppDbContext db,
        IWebHostEnvironment env,
        ILogger<DocumentService> logger,
        DocumentProcessingService processor)
    {
        _db = db;
        _env = env;
        _logger = logger;
        _processor = processor;
    }

    public async Task<List<DocumentDto>> GetAllAsync()
    {
        return await _db.Documents
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new DocumentDto
            {
                Id = d.Id,
                Name = d.FileName,
                Status = d.Status.ToString().ToLower(),
                SizeMb = (d.FileSize / 1024.0 / 1024.0).ToString("F2"),
                PageCount = d.PageCount,
                ChunkCount = d.ChunkCount,
                UploadedAt = d.UploadedAt
            })
            .ToListAsync();
    }

    public async Task<DocumentDto> UploadAsync(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!AllowedExtensions.Contains(ext))
            throw new InvalidOperationException($"Desteklenmeyen dosya türü: {ext}");

        if (file.Length > MaxFileSizeBytes)
            throw new InvalidOperationException("Dosya boyutu 200MB sınırını aşıyor.");

        var uploadsPath = Path.Combine(_env.ContentRootPath, "uploads");
        Directory.CreateDirectory(uploadsPath);

        var storedName = $"{Guid.NewGuid()}{ext}";
        var filePath = Path.Combine(uploadsPath, storedName);

        await using (var stream = new FileStream(filePath, FileMode.Create))
            await file.CopyToAsync(stream);

        var document = new Document
        {
            FileName = file.FileName,
            StoredFileName = storedName,
            FilePath = filePath,
            FileType = ext.TrimStart('.').ToUpper(),
            FileSize = file.Length,
            Status = DocumentStatus.Processing
        };

        _db.Documents.Add(document);
        await _db.SaveChangesAsync();

        _processor.QueueProcessing(document.Id);

        return new DocumentDto
        {
            Id = document.Id,
            Name = document.FileName,
            Status = "processing",
            SizeMb = (document.FileSize / 1024.0 / 1024.0).ToString("F2"),
            UploadedAt = document.UploadedAt
        };
    }

    public async Task DeleteAsync(int id)
    {
        var document = await _db.Documents
            .Include(d => d.Chunks)
            .FirstOrDefaultAsync(d => d.Id == id)
            ?? throw new KeyNotFoundException($"Doküman bulunamadı: {id}");

        if (File.Exists(document.FilePath))
            File.Delete(document.FilePath);

        _db.Documents.Remove(document);
        await _db.SaveChangesAsync();
    }

    public async Task<(string FilePath, string FileName)> GetFilePathAsync(int id)
    {
        var document = await _db.Documents.FindAsync(id)
            ?? throw new KeyNotFoundException($"Doküman bulunamadı: {id}");

        if (!File.Exists(document.FilePath))
            throw new FileNotFoundException("Dosya diskte bulunamadı.");

        return (document.FilePath, document.FileName);
    }
}

public class DocumentProcessingService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DocumentProcessingService> _logger;

    private const int ChunkSize = 400;
    private const int ChunkOverlap = 80;

    public DocumentProcessingService(IServiceProvider serviceProvider, ILogger<DocumentProcessingService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public void QueueProcessing(int documentId)
    {
        _ = Task.Run(() => ProcessAsync(documentId));
    }

    private async Task ProcessAsync(int documentId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var document = await db.Documents.FindAsync(documentId);
        if (document is null) return;

        try
        {
            string text;

            if (document.FileType == "PDF")
            {
                text = ExtractPdf(document.FilePath, out var pageCount);
                document.PageCount = pageCount;
            }
            else if (document.FileType == "DOCX")
            {
                text = ExtractDocx(document.FilePath);
            }
            else if (document.FileType == "PPTX")
            {
                text = ExtractPptx(document.FilePath, out var slideCount);
                document.PageCount = slideCount;
            }
            else
            {
                text = await File.ReadAllTextAsync(document.FilePath, System.Text.Encoding.UTF8);
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("Dosyadan metin çıkarılamadı.");
            }

            var chunks = SplitIntoChunks(text);

            var chunkEntities = chunks.Select((c, i) => new DocumentChunk
            {
                DocumentId = documentId,
                Content = c,
                ChunkIndex = i,
                CreatedAt = DateTime.UtcNow
            }).ToList();

            db.DocumentChunks.AddRange(chunkEntities);

            document.Status = DocumentStatus.Completed;
            document.IsIndexed = true;
            document.ChunkCount = chunkEntities.Count;

            await db.SaveChangesAsync();

            _logger.LogInformation(
                "Doküman işlendi: Id={Id}, Sayfa={Pages}, Chunk={Count}",
                documentId, document.PageCount, chunkEntities.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Doküman işlenirken hata: Id={Id}", documentId);

            var doc = await db.Documents.FindAsync(documentId);
            if (doc is not null)
            {
                doc.Status = DocumentStatus.Failed;
                doc.ErrorMessage = ex.Message[..Math.Min(ex.Message.Length, 1000)];
                await db.SaveChangesAsync();
            }
        }
    }

    private string ExtractPdf(string path, out int pageCount)
    {
        var sb = new System.Text.StringBuilder();

        using var reader = new PdfReader(path);
        using var pdfDoc = new PdfDocument(reader);

        pageCount = pdfDoc.GetNumberOfPages();

        for (int i = 1; i <= pageCount; i++)
        {
            var strategy = new LocationTextExtractionStrategy();
            var text = PdfTextExtractor.GetTextFromPage(pdfDoc.GetPage(i), strategy);
            if (!string.IsNullOrWhiteSpace(text))
            {
                sb.AppendLine($"[Sayfa {i}]");
                sb.AppendLine(text);
            }
        }

        return sb.ToString();
    }

    private string ExtractDocx(string path)
    {
        using var doc = WordprocessingDocument.Open(path, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body is null) return string.Empty;

        var sb = new System.Text.StringBuilder();
        foreach (var para in body.Elements<Wordprocessing.Paragraph>())
        {
            var text = para.InnerText.Trim();
            if (!string.IsNullOrWhiteSpace(text))
                sb.AppendLine(text);
        }

        return sb.ToString();
    }

    private string ExtractPptx(string path, out int slideCount)
    {
        using var prs = PresentationDocument.Open(path, false);
        var slides = prs.PresentationPart?.SlideParts?.ToList() ?? new();
        slideCount = slides.Count;

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < slides.Count; i++)
        {
            var slide = slides[i].Slide;
            if (slide is null) continue;

            sb.AppendLine($"[Slayt {i + 1}]");
            foreach (var para in slide.Descendants<DocumentFormat.OpenXml.Drawing.Paragraph>())
            {
                var text = para.InnerText.Trim();
                if (!string.IsNullOrWhiteSpace(text))
                    sb.AppendLine(text);
            }
        }

        return sb.ToString();
    }

    private List<string> SplitIntoChunks(string text)
    {
        var chunks = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return chunks;

        // Paragraflara böl, boş satırları temizle
        var paragraphs = text
            .Split(new[] { "\n\n", "\r\n\r\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => p.Length > 20)
            .ToList();

        var current = new System.Text.StringBuilder();

        foreach (var para in paragraphs)
        {
            // Mevcut chunk + yeni paragraf chunk limitini aşıyorsa kaydet
            var words = (current.ToString() + " " + para)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (words.Length > ChunkSize && current.Length > 0)
            {
                chunks.Add(current.ToString().Trim());

                // Overlap: son N kelimeyi bir sonraki chunk'a taşı
                var overlapWords = current.ToString()
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .TakeLast(ChunkOverlap);

                current.Clear();
                current.Append(string.Join(' ', overlapWords));
                current.Append(' ');
            }

            current.Append(para);
            current.Append("\n\n");
        }

        if (current.Length > 0)
            chunks.Add(current.ToString().Trim());

        return chunks;
    }
}