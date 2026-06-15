using RagBackend.Data;
using RagBackend.DTOs;
using RagBackend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace RagBackend.Controllers;

[ApiController]
[Route("api/dashboard")]
public class StatsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<StatsController> _logger;

    public StatsController(AppDbContext db, ILogger<StatsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats()
    {
        try
        {
            var totalDocuments = await _db.Documents.CountAsync();
            var totalQuestions = await _db.ChatHistories.CountAsync();
            var indexedDocuments = await _db.Documents.CountAsync(d => d.Status == DocumentStatus.Completed);
            var pendingDocuments = await _db.Documents.CountAsync(d => d.Status == DocumentStatus.Processing);

            var avgResponseMs = await _db.ChatHistories.AnyAsync()
                ? await _db.ChatHistories.AverageAsync(c => (double)c.ResponseTimeMs)
                : 0;

            var recentDocuments = await _db.Documents
                .OrderByDescending(d => d.UploadedAt)
                .Take(5)
                .Select(d => new RecentDocumentDto
                {
                    Id = d.Id,
                    Name = d.FileName,
                    SizeMb = (d.FileSize / 1024.0 / 1024.0).ToString("F2"),
                    UploadedAt = d.UploadedAt,
                    Status = d.Status.ToString().ToLower()
                })
                .ToListAsync();

            var recentQuestions = await _db.ChatHistories
                .OrderByDescending(c => c.CreatedAt)
                .Take(5)
                .Select(c => new RecentQuestionDto
                {
                    Id = c.Id,
                    Text = c.Question,
                    AskedAt = c.CreatedAt
                })
                .ToListAsync();

            var stats = new StatsDto
            {
                TotalDocuments = totalDocuments,
                TotalQuestions = totalQuestions,
                IndexedDocuments = indexedDocuments,
                PendingDocuments = pendingDocuments,
                AverageResponseSeconds = Math.Round(avgResponseMs / 1000.0, 2),
                RecentDocuments = recentDocuments,
                RecentQuestions = recentQuestions
            };

            return Ok(stats);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "İstatistikler alınırken hata oluştu.");
            return StatusCode(500, new { message = "İstatistikler alınamadı." });
        }
    }
}