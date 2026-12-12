using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<CorporateRequest> CorporateRequests => Set<CorporateRequest>();
    public DbSet<RequestStatusHistory> RequestStatusHistory => Set<RequestStatusHistory>();
    public DbSet<SeatHold> SeatHolds => Set<SeatHold>();
    public DbSet<TicketStatusHistory> TicketStatusHistory => Set<TicketStatusHistory>();
    public DbSet<EmailOutboxMessage> EmailOutbox => Set<EmailOutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<User>().Property(u => u.PasswordResetTokenHash).HasMaxLength(64);
        modelBuilder.Entity<Movie>().Property(m => m.PublicationStatus).HasMaxLength(16).HasDefaultValue("Published");

        modelBuilder.Entity<Ticket>()
            .HasIndex(t => new { t.SessionId, t.SeatNumber })
            .IsUnique()
            .HasFilter("[Status] <> 2");

        modelBuilder.Entity<Session>()
            .Property(s => s.Price)
            .HasPrecision(10, 2);

        modelBuilder.Entity<CorporateRequest>()
            .ToTable(t => t.HasCheckConstraint("CK_CR_EquipmentKitNumber", "[EquipmentKitNumber] IS NULL OR [EquipmentKitNumber] BETWEEN 1 AND 3"));
        modelBuilder.Entity<CorporateRequest>().Property(r => r.StatusTokenHash).HasMaxLength(64);

        modelBuilder.Entity<SeatHold>()
            .HasIndex(h => new { h.SessionId, h.SeatNumber }).IsUnique();
        modelBuilder.Entity<SeatHold>().HasIndex(h => h.ExpiresAt);
        modelBuilder.Entity<SeatHold>().Property(h => h.SeatNumber).HasMaxLength(16);
        modelBuilder.Entity<SeatHold>().Property(h => h.HoldToken).HasMaxLength(36);
        modelBuilder.Entity<SeatHold>()
            .HasOne(h => h.Session).WithMany().HasForeignKey(h => h.SessionId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TicketStatusHistory>()
            .HasOne(h => h.Ticket).WithMany().HasForeignKey(h => h.TicketId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TicketStatusHistory>().Property(h => h.Reason).HasMaxLength(500);

        modelBuilder.Entity<EmailOutboxMessage>().Property(m => m.Recipient).HasMaxLength(254);
        modelBuilder.Entity<EmailOutboxMessage>().Property(m => m.Subject).HasMaxLength(300);
        modelBuilder.Entity<EmailOutboxMessage>().Property(m => m.Status).HasMaxLength(16);
        modelBuilder.Entity<EmailOutboxMessage>().Property(m => m.LastError).HasMaxLength(2000);
        modelBuilder.Entity<EmailOutboxMessage>().HasIndex(m => new { m.Status, m.NextAttemptAt });

    }
}
