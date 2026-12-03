namespace OrdersApi.Api.Auth;

public class User
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Email { get; private set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private User() { } // EF

    public User(string email) => Email = NormalizeEmail(email);

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
