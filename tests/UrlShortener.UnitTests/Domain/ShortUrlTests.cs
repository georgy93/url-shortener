namespace UrlShortener.UnitTests.Domain;

public class ShortUrlTests
{
    private static readonly ShortCode Code = ShortCode.Create("aB3xY9z");
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("https://example.com/path?q=1#top", "https://example.com/path?q=1#top")]
    [InlineData("http://example.com", "http://example.com/")]
    [InlineData("https://example.com/a b?q=x y", "https://example.com/a%20b?q=x%20y")]
    [InlineData("https://bücher.de/straße?q=ä", "https://xn--bcher-kva.de/stra%C3%9Fe?q=%C3%A4")]
    [InlineData("https://[::1]:8443/path", "https://[::1]:8443/path")]
    public void The_Original_Url_Is_Kept_In_Its_Ascii_Form_So_It_Can_Be_A_Location_Header(string url, string expected)
    {
        var shortUrl = ShortUrl.Create(Code, new Uri(url), Now, expiresAt: null);

        Assert.Equal(expected, shortUrl.OriginalUrl);
        Assert.All(shortUrl.OriginalUrl, character => Assert.True(char.IsAscii(character)));
    }

    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://bank.example@evil.example/login")]
    [InlineData("https://user:password@example.com")]
    public void Only_Http_And_Https_Urls_Without_Credentials_Are_Supported(string url)
    {
        Assert.False(ShortUrl.IsSupported(new Uri(url)));
        Assert.Throws<ArgumentException>(() => ShortUrl.Create(Code, new Uri(url), Now, expiresAt: null));
    }

    [Fact]
    public void A_Relative_Url_Is_Not_Supported()
    {
        Assert.False(ShortUrl.IsSupported(new Uri("/path", UriKind.Relative)));
    }

    [Fact]
    public void Times_Are_Kept_In_Utc_To_The_Microsecond_As_Postgres_Stores_Them()
    {
        var noonInSofia = new DateTimeOffset(2026, 12, 15, 12, 30, 0, TimeSpan.FromHours(2));
        var createdAt = noonInSofia.AddTicks(1_234_567);
        var expiresAt = createdAt.AddDays(1);

        var shortUrl = ShortUrl.Create(Code, new Uri("https://example.com"), createdAt, expiresAt);

        var storedCreatedAt = shortUrl.CreatedAt;
        var expectedCreatedAt = noonInSofia.AddTicks(1_234_560);
        Assert.Equal(TimeSpan.Zero, storedCreatedAt.Offset);
        Assert.Equal(expectedCreatedAt.UtcDateTime, storedCreatedAt.UtcDateTime);
        Assert.Equal(storedCreatedAt.AddDays(1), shortUrl.ExpiresAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_Short_Url_Must_Expire_After_It_Is_Created(int minutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ShortUrl.Create(Code, new Uri("https://example.com"), Now, Now.AddMinutes(minutes)));
    }

    [Fact]
    public void A_Short_Url_Is_Expired_From_Its_Expiry_On()
    {
        var expiresAt = Now.AddHours(1);
        var justBefore = expiresAt.AddTicks(-10);

        var shortUrl = ShortUrl.Create(Code, new Uri("https://example.com"), Now, expiresAt);

        Assert.False(shortUrl.IsExpired(justBefore));
        Assert.True(shortUrl.IsExpired(expiresAt));
    }

    [Fact]
    public void A_Short_Url_Without_An_Expiry_Never_Expires()
    {
        var shortUrl = ShortUrl.Create(Code, new Uri("https://example.com"), Now, expiresAt: null);

        Assert.False(shortUrl.IsExpired(DateTimeOffset.MaxValue));
    }
}
