using LinkedInUtils.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkedInUtils.Core.Configurations;

internal class CommentGenerationConfiguration : IEntityTypeConfiguration<CommentGeneration>
{
    public void Configure(EntityTypeBuilder<CommentGeneration> builder)
    {
        builder.ToTable("CommentGeneration");

        builder.Property(c => c.Model)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(c => c.Tone)
            .HasMaxLength(100);

        builder.Property(c => c.Text)
            .IsRequired()
            .HasColumnType("text");

        builder.Property(c => c.Observations)
            .HasColumnType("text");

        builder.Property(c => c.Comment)
            .HasColumnType("text");

        builder.Property(c => c.Cost)
            .HasPrecision(18, 8);

        builder.Property(c => c.ErrorMessage)
            .HasMaxLength(1000);

        builder.HasIndex(c => c.CreatedAt);
    }
}
