
const string password = "Elcholo2026";

string hash = BCrypt.Net.BCrypt.HashPassword(password);
bool valid = BCrypt.Net.BCrypt.Verify(password, hash);

Console.WriteLine($"Verification: {valid}");
Console.WriteLine($"HASH={hash}");
