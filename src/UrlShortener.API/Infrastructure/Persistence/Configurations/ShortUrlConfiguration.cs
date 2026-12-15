namespace UrlShortener.Infrastructure.Persistence.Configurations;

using Domain.ShortUrls;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

internal sealed class ShortUrlConfiguration : IEntityTypeConfiguration<ShortUrl>
{
    public void Configure(EntityTypeBuilder<ShortUrl> builder)
    {
        builder.ToTable("short_urls");

        // The database's default collation compares the key case-sensitively, as base62 needs.
        builder.HasKey(x => x.Code);

        builder.Property(x => x.Code)
            .HasColumnName("code")
            .HasMaxLength(ShortCode.MaxLength)
            .HasConversion(code => code.Value, value => ShortCode.Create(value))
            .ValueGeneratedNever();

        builder.Property(x => x.OriginalUrl)
            .HasColumnName("original_url")
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(x => x.ExpiresAt)
            .HasColumnName("expires_at");
    }
}
