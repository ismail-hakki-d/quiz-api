using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Data.Configurations;

public sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("questions", table =>
        {
            table.HasCheckConstraint("CK_questions_time_limit_positive", "\"TimeLimitSeconds\" > 0");
            table.HasCheckConstraint("CK_questions_base_points_positive", "\"BasePoints\" > 0");
            table.HasCheckConstraint("CK_questions_correct_option_non_negative", "\"CorrectOptionIndex\" >= 0");
        });

        builder.HasKey(q => q.Id);

        builder.Property(q => q.Text)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(q => q.OptionsJson)
            .IsRequired()
            .HasColumnType("jsonb");

        builder.Property(q => q.CorrectOptionIndex)
            .IsRequired();

        builder.Property(q => q.TimeLimitSeconds)
            .IsRequired();

        builder.Property(q => q.BasePoints)
            .IsRequired();

        builder.Property(q => q.OrderIndex)
            .IsRequired();

        builder.HasOne(q => q.Quiz)
            .WithMany(quiz => quiz.Questions)
            .HasForeignKey(q => q.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => new { q.QuizId, q.OrderIndex });
    }
}
