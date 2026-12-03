using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrdersApi.Api.Data;

namespace OrdersApi.Api.Auth;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password);

public record LoginRequest([Required] string Email, [Required] string Password);

public record TokenResponse(string AccessToken, DateTime ExpiresAt);

public static class AuthRateLimit
{
    public const string Policy = "auth";
}

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth").RequireRateLimiting(AuthRateLimit.Policy);

        group.MapPost("/register", async (RegisterRequest req, OrdersDbContext db, IPasswordHasher<User> hasher) =>
        {
            var user = new User(req.Email);
            if (await db.Users.AnyAsync(u => u.Email == user.Email))
                return Results.Problem("Email already registered.", statusCode: StatusCodes.Status409Conflict);

            user.PasswordHash = hasher.HashPassword(user, req.Password);
            db.Users.Add(user);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Two concurrent registrations with the same email: the unique index wins.
                return Results.Problem("Email already registered.", statusCode: StatusCodes.Status409Conflict);
            }
            return Results.Created();
        })
          .WithSummary("Create an account")
          .Produces(StatusCodes.Status201Created)
          .ProducesValidationProblem()
          .ProducesProblem(StatusCodes.Status409Conflict)
          .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/login", async (LoginRequest req, OrdersDbContext db, IPasswordHasher<User> hasher, TokenService tokens) =>
        {
            var email = User.NormalizeEmail(req.Email);
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
                return Results.Unauthorized();

            var (token, expiresAt) = tokens.Create(user);
            return Results.Ok(new TokenResponse(token, expiresAt));
        })
          .WithSummary("Log in and get a JWT access token")
          .Produces<TokenResponse>()
          .Produces(StatusCodes.Status401Unauthorized)
          .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
