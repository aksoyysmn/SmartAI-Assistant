using RagBackend.DTOs;
using RagBackend.Services;
using Microsoft.AspNetCore.Mvc;

namespace RagBackend.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentController : ControllerBase
{
    private readonly DocumentService _documentService;
    private readonly ILogger<DocumentController> _logger;

    public DocumentController(DocumentService documentService, ILogger<DocumentController> logger)
    {
        _documentService = documentService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            var docs = await _documentService.GetAllAsync();
            return Ok(docs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Doküman listesi alınırken hata oluştu.");
            return StatusCode(500, new { message = "Dokümanlar alınamadı." });
        }
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload([FromForm] IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Geçerli bir dosya gönderilmedi." });

        try
        {
            var result = await _documentService.UploadAsync(file);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dosya yüklenirken hata oluştu: {FileName}", file.FileName);
            return StatusCode(500, new { message = "Dosya yüklenemedi." });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _documentService.DeleteAsync(id);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Doküman silinirken hata oluştu: Id={Id}", id);
            return StatusCode(500, new { message = "Doküman silinemedi." });
        }
    }

    [HttpGet("{id:int}/download")]
    public async Task<IActionResult> Download(int id)
    {
        try
        {
            var (filePath, fileName) = await _documentService.GetFilePathAsync(id);
            var mimeType = GetMimeType(fileName);
            var bytes = await System.IO.File.ReadAllBytesAsync(filePath);
            return File(bytes, mimeType, fileName);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Doküman indirilirken hata oluştu: Id={Id}", id);
            return StatusCode(500, new { message = "Doküman indirilemedi." });
        }
    }

    private static string GetMimeType(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".pdf" => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }
}