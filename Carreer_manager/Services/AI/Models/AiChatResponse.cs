namespace Carreer_manager.Services.AI.Models;

public sealed record AiChatResponse(
    string Content,
    AiModelInfo Model,
    string? RequestId);
