namespace Carreer_manager.Services.AI.Models;

public sealed record AiChatMessage
{
    public AiChatMessage(AiMessageRole role, string content)
    {
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));

        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        Role = role;
        Content = content;
    }

    public AiMessageRole Role { get; }

    public string Content { get; }
}
