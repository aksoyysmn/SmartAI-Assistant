using RagBackend.DTOs;
using RagBackend.Services;
using Microsoft.AspNetCore.Mvc;

namespace RagBackend.Controllers;

[ApiController]
[Route("api/chat")]
public class ChatController : ControllerBase
{
    private readonly ChatService _chatService;
    private readonly ILogger<ChatController> _logger;

    public ChatController(ChatService chatService, ILogger<ChatController> logger)
    {
        _chatService = chatService;
        _logger = logger;
    }

    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] ChatRequestDto request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new { message = "Soru boş olamaz." });

        try
        {
            var response = await _chatService.AskAsync(request);
            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Yapılandırma hatası.");
            return StatusCode(503, new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Groq API isteği başarısız.");
            return StatusCode(502, new { message = "AI servisi şu an kullanılamıyor." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sohbet isteği işlenirken hata oluştu.");
            return StatusCode(500, new { message = "İstek işlenemedi." });
        }
    }
}