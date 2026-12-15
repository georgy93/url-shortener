namespace UrlShortener.Domain.ShortUrls;

using System.Buffers;
using System.Collections.Frozen;

/// <summary>A generated base62 code or a custom alias. Case-sensitive: "abc" and "ABC" are different codes.</summary>
public readonly record struct ShortCode
{
    public const string Base62Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    public const int MinLength = 3;
    public const int MaxLength = 32;

    private static readonly SearchValues<char> AllowedCharacters = SearchValues.Create(Base62Alphabet + "-_");

    // Paths the service answers on itself, so a code with one of these names could never be reached.
    // Case-insensitive because ASP.NET Core matches paths case-insensitively.
    private static readonly FrozenSet<string> ReservedWords = FrozenSet.Create(StringComparer.OrdinalIgnoreCase, ["api", "health", "swagger"]);

    private ShortCode(string value) => Value = value;

    public string Value { get; }

    public static ShortCode Create(string value) => IsValid(value)
        ? new ShortCode(value)
        : throw new ArgumentException($"'{value}' is not a valid short code.", nameof(value));

    public static bool IsValid(string value) => HasValidFormat(value) && !IsReserved(value);

    public static bool HasValidFormat(string value)
    {
        if (value is not { Length: >= MinLength and <= MaxLength })
            return false;

        var characters = value.AsSpan();

        return !characters.ContainsAnyExcept(AllowedCharacters);
    }

    public static bool IsReserved(string value) => value is not null && ReservedWords.Contains(value);

    public override string ToString() => Value;
}