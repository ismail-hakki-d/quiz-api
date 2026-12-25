using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Data.Configurations;

public sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.ToTable("quizzes");

        builder.HasKey(q => q.Id);

        builder.Property(q => q.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(q => q.Description)
            .HasMaxLength(2000);

        builder.Property(q => q.Difficulty)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(q => q.IsPublished)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(q => q.CreatedAt)
            .IsRequired();

        builder.HasOne(q => q.Creator)
            .WithMany(u => u.CreatedQuizzes)
            .HasForeignKey(q => q.CreatorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(q => q.CreatorId);
        builder.HasIndex(q => new { q.IsPublished, q.Difficulty });
    }
}
