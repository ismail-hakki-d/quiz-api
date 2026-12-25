using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Data.Configurations;

public sealed class PlayerAnswerConfiguration : IEntityTypeConfiguration<PlayerAnswer>
{
    public void Configure(EntityTypeBuilder<PlayerAnswer> builder)
    {
        builder.ToTable("player_answers", table =>
        {
            table.HasCheckConstraint("CK_player_answers_response_time_non_negative", "\"ResponseTimeMs\" >= 0");
            table.HasCheckConstraint("CK_player_answers_points_non_negative", "\"Points\" >= 0");
        });

        builder.HasKey(a => a.Id);

        builder.Property(a => a.SelectedOptionIndex)
            .IsRequired();

        builder.Property(a => a.IsCorrect)
            .IsRequired();

        builder.Property(a => a.ResponseTimeMs)
            .IsRequired();

        builder.Property(a => a.Points)
            .IsRequired();

        builder.Property(a => a.AnsweredAt)
            .IsRequired();

        builder.HasOne(a => a.Participant)
            .WithMany(p => p.Answers)
            .HasForeignKey(a => a.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Question)
            .WithMany(q => q.PlayerAnswers)
            .HasForeignKey(a => a.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.ParticipantId, a.QuestionId })
            .IsUnique();
    }
}
