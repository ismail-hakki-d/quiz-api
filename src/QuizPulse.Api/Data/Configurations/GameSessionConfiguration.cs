using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Data.Configurations;

public sealed class GameSessionConfiguration : IEntityTypeConfiguration<GameSession>
{
    public void Configure(EntityTypeBuilder<GameSession> builder)
    {
        builder.ToTable("game_sessions");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.JoinCode)
            .IsRequired()
            .HasMaxLength(12);

        builder.Property(s => s.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(s => s.CurrentQuestionIdx)
            .IsRequired()
            .HasDefaultValue(-1);

        builder.Property(s => s.CreatedAt)
            .IsRequired();

        builder.Property(s => s.RowVersion)
            .IsRowVersion();

        builder.HasOne(s => s.Quiz)
            .WithMany(q => q.GameSessions)
            .HasForeignKey(s => s.QuizId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Host)
            .WithMany(u => u.HostedSessions)
            .HasForeignKey(s => s.HostId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.JoinCode)
            .IsUnique();

        builder.HasIndex(s => s.Status);
    }
}
