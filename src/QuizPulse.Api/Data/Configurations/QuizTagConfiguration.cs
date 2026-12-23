using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Data.Configurations;

public sealed class QuizTagConfiguration : IEntityTypeConfiguration<QuizTag>
{
    public void Configure(EntityTypeBuilder<QuizTag> builder)
    {
        builder.ToTable("quiz_tags");

        builder.HasKey(qt => new { qt.QuizId, qt.TagId });

        builder.HasOne(qt => qt.Quiz)
            .WithMany(q => q.QuizTags)
            .HasForeignKey(qt => qt.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(qt => qt.Tag)
            .WithMany(t => t.QuizTags)
            .HasForeignKey(qt => qt.TagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
