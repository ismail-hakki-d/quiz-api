using System.Security.Cryptography;

namespace QuizPulse.Api.Services.Sessions;

/// <summary>
/// Generates unambiguous, cryptographically random room join codes.
/// </summary>
public sealed class JoinCodeGenerator : IJoinCodeGenerator
{
    public const int DefaultLength = 6;
    public const int MaxLength = 12;

    // Excludes visually confusing characters (0, O, 1, I, L).
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public string Generate(int length = DefaultLength)
    {
        if (length is < DefaultLength or > MaxLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                length,
                $"Join code length must be between {DefaultLength} and {MaxLength} characters.");
        }

        return string.Create(length, Alphabet, static (span, chars) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
            }
        });
    }
}
