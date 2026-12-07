namespace Carreer_manager.Services.AI.Models;

public sealed record AiChatRequest
{
    public AiChatRequest(IEnumerable<AiChatMessage> messages, int? maxTokens = null)
    {
        ArgumentNullException.ThrowIfNull(messages);

        AiChatMessage[] materialized = messages.ToArray();
        if (materialized.Length == 0)
            throw new ArgumentException("Une conversation doit contenir au moins un message.", nameof(messages));
        if (materialized.Any(static message => message is null))
            throw new ArgumentException("La conversation contient un message nul.", nameof(messages));
        if (maxTokens is <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxTokens));

        Messages = Array.AsReadOnly(materialized);
        MaxTokens = maxTokens;
    }

    public IReadOnlyList<AiChatMessage> Messages { get; }

    public int? MaxTokens { get; }
}
