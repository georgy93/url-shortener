namespace UrlShortener.UnitTests.Domain;

public class ShortCodeTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("aB3xY9z")]
    [InlineData("spring-sale_2026")]
    [InlineData("0123456789ABCDEFGHIJKLMNOPQRSTUV")] // 32 characters
    public void Letters_Digits_Dashes_And_Underscores_Make_A_Valid_Code(string value)
    {
        var code = ShortCode.Create(value);

        Assert.True(ShortCode.IsValid(value));
        Assert.Equal(value, code.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("0123456789ABCDEFGHIJKLMNOPQRSTUVW")] // 33 characters
    [InlineData("has space")]
    [InlineData("dot.ted")]
    [InlineData("sla/sh")]
    [InlineData("perc%20ent")]
    [InlineData("ünïcode")]
    public void Anything_Else_Is_Not_A_Valid_Code(string value)
    {
        Assert.False(ShortCode.IsValid(value));
        Assert.Throws<ArgumentException>(() => ShortCode.Create(value));
    }

    [Theory]
    [InlineData("api")]
    [InlineData("health")]
    [InlineData("swagger")]
    [InlineData("Swagger")]
    [InlineData("HEALTH")]
    public void The_Paths_The_Service_Answers_On_Are_Reserved_In_Any_Case(string value)
    {
        Assert.True(ShortCode.HasValidFormat(value));
        Assert.True(ShortCode.IsReserved(value));
        Assert.False(ShortCode.IsValid(value));
    }

    [Fact]
    public void Codes_Are_Case_Sensitive()
    {
        Assert.NotEqual(ShortCode.Create("aBc"), ShortCode.Create("AbC"));
    }

    [Fact]
    public void The_Base62_Alphabet_Has_62_Distinct_Characters()
    {
        Assert.Equal(62, ShortCode.Base62Alphabet.Distinct().Count());
    }
}
