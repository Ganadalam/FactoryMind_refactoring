namespace FactoryMind.Models;

public sealed class User
{
    public string Id       { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = ""; // Plaintext for simplicity in this demo
    public string Role     { get; set; } = ""; // "Admin" or "User"
}
