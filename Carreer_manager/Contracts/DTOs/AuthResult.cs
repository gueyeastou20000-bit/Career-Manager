namespace Carreer_manager.Contracts.DTOs;

public sealed record AuthResult(
    bool Success,
    string? ErrorCode,
    string? Message,
    UserDto? User,
    SessionDto? Session = null)
{
    public static AuthResult Ok(UserDto user, SessionDto? session = null) => new(true, null, null, user, session);
    public static AuthResult Fail(string code, string msg) => new(false, code, msg, null, null);
}
