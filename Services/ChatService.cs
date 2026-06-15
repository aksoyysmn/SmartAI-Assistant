using RagBackend.Data;
using RagBackend.DTOs;
using RagBackend.Models;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace RagBackend.Services;

public class ChatService
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ChatService> _logger;

    private const int MaxChunksForContext = 8;
    private const int MaxContextLength = 16000;

    public ChatService(
        AppDbContext db,
        IHttpClientFactory httpClientFactory,
        IConfiguration config,
        ILogger<ChatService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    public async Task<ChatResponseDto> AskAsync(ChatRequestDto request)
    {
        var sw = Stopwatch.StartNew();

        var context = await BuildContextAsync(request.Question);
        var answer = await AskGroqAsync(request.Question, context);

        sw.Stop();

        var history = new ChatHistory
        {
            Question = request.Question,
            Answer = answer,
            CreatedAt = DateTime.UtcNow,
            ResponseTimeMs = sw.ElapsedMilliseconds
        };

        _db.ChatHistories.Add(history);
        await _db.SaveChangesAsync();

        return new ChatResponseDto { Answer = answer };
    }

    private async Task<string> BuildContextAsync(string question)
    {
        var chunks = await _db.DocumentChunks
            .Include(c => c.Document)
            .Where(c => c.Document.Status == DocumentStatus.Completed)
            .ToListAsync();

        if (!chunks.Any()) return string.Empty;

        // Türkçe stop words
        var stopWords = new HashSet<string>
        {
            "bir", "bu", "şu", "ve", "ile", "de", "da", "ki", "için",
            "olan", "gibi", "daha", "çok", "her", "ben", "sen", "biz",
            "siz", "onlar", "ama", "fakat", "ancak", "veya", "ya", "ne",
            "nasıl", "neden", "hangi", "kadar", "sonra", "önce", "var",
            "yok", "the", "and", "for", "are", "was", "is", "in", "of"
        };

        var questionWords = question.ToLower()
            .Split(new[] { ' ', ',', '.', '?', '!', ';', ':', '\n' },
                StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2 && !stopWords.Contains(w))
            .ToList();

        var scored = chunks.Select(c =>
        {
            var contentLower = c.Content.ToLower();
            var score = 0.0;

            foreach (var word in questionWords)
            {
                // Tam kelime eşleşmesi — daha yüksek puan
                var exactCount = CountOccurrences(contentLower, " " + word + " ");
                score += exactCount * 2.0;

                // Kısmi eşleşme
                var partialCount = CountOccurrences(contentLower, word);
                score += partialCount * 1.0;
            }

            // Chunk başlarına bonus — genelde başlık/özet içerir
            if (c.ChunkIndex == 0) score += 1.5;
            if (c.ChunkIndex == 1) score += 0.5;

            return new { Chunk = c, Score = score };
        })
        .Where(x => x.Score > 0)
        .OrderByDescending(x => x.Score)
        .Take(MaxChunksForContext)
        .ToList();

        // Hiç eşleşme yoksa ilk chunk'ları al
        if (!scored.Any())
        {
            scored = chunks
                .OrderBy(c => c.ChunkIndex)
                .Take(3)
                .Select(c => new { Chunk = c, Score = 0.0 })
                .ToList();
        }

        // Chunk'ları doküman adıyla birlikte birleştir
        var sb = new StringBuilder();
        foreach (var item in scored)
        {
            sb.AppendLine($"[Kaynak: {item.Chunk.Document.FileName}]");
            sb.AppendLine(item.Chunk.Content);
            sb.AppendLine("---");
            if (sb.Length >= MaxContextLength) break;
        }

        return sb.ToString()[..Math.Min(sb.Length, MaxContextLength)];
    }

    private static int CountOccurrences(string text, string pattern)
    {
        int count = 0, idx = 0;
        while ((idx = text.IndexOf(pattern, idx, StringComparison.Ordinal)) != -1)
        {
            count++;
            idx += pattern.Length;
        }
        return count;
    }

    private async Task<string> AskGroqAsync(string question, string? context)
    {
        var apiKey = _config["Groq:ApiKey"]
            ?? throw new InvalidOperationException("Groq API anahtarı yapılandırılmamış.");

        string systemPrompt;

        if (string.IsNullOrWhiteSpace(context))
        {
            systemPrompt = """
                Sen yardımcı bir asistansın. Kullanıcının sorularını Türkçe olarak yanıtla.
                Eğer bilmiyorsan açıkça söyle, uydurma.
                """;
        }
        else
        {
            systemPrompt = $"""
                Sen bir belge analiz asistanısın. Görevin yüklenen belgelerden gelen bilgilere dayanarak soruları yanıtlamak.

                KURALLAR:
                1. Yanıtlarını YALNIZCA aşağıdaki belge içeriğine dayandır.
                2. Belgelerde olmayan bilgileri ekleme veya uydurma.
                3. Eğer cevap belgelerde yoksa: "Bu bilgi yüklenen belgelerde yer almıyor." de.
                4. Türkçe yanıt ver, teknik terimler orijinal haliyle kalabilir.
                5. Yanıtı net, yapılandırılmış ve anlaşılır şekilde ver.
                6. Mümkünse hangi kaynaktan aldığını belirt.

                BELGE İÇERİĞİ:
                {context}
                """;
        }

        var requestBody = new
        {
            model = "llama-3.1-8b-instant",
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user",   content = question }
            },
            max_tokens = 2048,
            temperature = 0.3
        };

        var client = _httpClientFactory.CreateClient("Groq");
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await client.PostAsync(
            "https://api.groq.com/openai/v1/chat/completions", content);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            _logger.LogError("Groq API hatası: {Status} {Error}", response.StatusCode, error);
            throw new HttpRequestException($"Groq API hatası: {response.StatusCode}");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);

        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString()
            ?? "Cevap alınamadı.";
    }
}