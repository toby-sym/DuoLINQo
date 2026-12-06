using DuoLINQo.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DuoLINQo.Api.Data;

public sealed class AppUser : Microsoft.AspNetCore.Identity.IdentityUser { }

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    public DbSet<PracticeSession> PracticeSessions => Set<PracticeSession>();
    public DbSet<SessionQuestion> SessionQuestions => Set<SessionQuestion>();
    public DbSet<PracticeAttempt> PracticeAttempts => Set<PracticeAttempt>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<PracticeSession>(entity =>
        {
            entity.HasKey(session => session.Id);
            entity.Property(session => session.UserId).IsRequired();
            entity.Property(session => session.BankVersion).HasMaxLength(32).IsRequired();
            entity.Property(session => session.Difficulty).HasMaxLength(16).IsRequired();
            entity.Property(session => session.TopicIdsJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(session => new { session.UserId, session.CompletedAt, session.StartedAt });
            entity.HasIndex(session => session.UserId)
                .IsUnique()
                .HasFilter("\"CompletedAt\" IS NULL")
                .HasDatabaseName("IX_PracticeSessions_UserId_Active");
            entity.HasOne<AppUser>().WithMany().HasForeignKey(session => session.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(session => session.Questions).WithOne(question => question.Session)
                .HasForeignKey(question => question.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SessionQuestion>(entity =>
        {
            entity.HasKey(question => question.Id);
            entity.Property(question => question.QuestionId).HasMaxLength(160).IsRequired();
            entity.Property(question => question.QuestionSnapshotJson).HasColumnType("jsonb");
            entity.Property(question => question.CodeDraft).HasMaxLength(20000);
            entity.HasIndex(question => new { question.SessionId, question.Position });
            entity.HasIndex(question => new { question.SessionId, question.QuestionId });
        });

        builder.Entity<PracticeAttempt>(entity =>
        {
            entity.HasKey(attempt => attempt.Id);
            entity.Property(attempt => attempt.QuestionId).HasMaxLength(160).IsRequired();
            entity.Property(attempt => attempt.QuestionSnapshotJson).HasColumnType("jsonb");
            entity.Property(attempt => attempt.Outcome).HasMaxLength(32).IsRequired();
            entity.Property(attempt => attempt.Submission).HasMaxLength(20000);
            entity.HasIndex(attempt => new { attempt.UserId, attempt.CreatedAt });
            entity.HasIndex(attempt => new { attempt.SessionId, attempt.QuestionId })
                .IsUnique()
                .HasDatabaseName("IX_PracticeAttempts_SessionId_QuestionId");
            entity.HasIndex(attempt => new { attempt.UserId, attempt.QuestionId, attempt.Outcome });
            entity.HasOne(attempt => attempt.Session).WithMany(session => session.Attempts)
                .HasForeignKey(attempt => attempt.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(attempt => attempt.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
