using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Data.Configurations;

public sealed class SessionParticipantConfiguration : IEntityTypeConfiguration<SessionParticipant>
{
    public void Configure(EntityTypeBuilder<SessionParticipant> builder)
    {
        builder.ToTable("session_participants");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.TotalScore)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(p => p.CorrectCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(p => p.JoinedAt)
            .IsRequired();

        builder.HasOne(p => p.Session)
            .WithMany(s => s.Participants)
            .HasForeignKey(p => p.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.User)
            .WithMany(u => u.SessionParticipations)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.SessionId, p.UserId })
            .IsUnique();

        builder.HasIndex(p => p.TotalScore);
    }
}
