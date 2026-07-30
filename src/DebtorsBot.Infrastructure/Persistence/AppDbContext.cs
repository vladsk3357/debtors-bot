using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DebtorsBot.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Debtor> Debtors => Set<Debtor>();
    public DbSet<Debt> Debts => Set<Debt>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<DebtInstallment> DebtInstallments => Set<DebtInstallment>();
    public DbSet<ReminderLog> ReminderLogs => Set<ReminderLog>();
    public DbSet<ConversationStateRecord> ConversationStates => Set<ConversationStateRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConversationStateRecord>(e =>
        {
            e.ToTable("conversation_states");
            e.HasKey(x => x.TelegramUserId);
            e.Property(x => x.TelegramUserId).ValueGeneratedNever();
            e.Property(x => x.Payload).HasColumnType("nvarchar(max)").IsRequired();
            e.HasIndex(x => x.ExpiresAt);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.TelegramUserId);
            e.Property(x => x.TelegramUserId).ValueGeneratedNever();
            e.Property(x => x.Language).HasMaxLength(8);
            e.Property(x => x.TimeZone).HasMaxLength(64).IsRequired();
            e.Property(x => x.ReminderHourLocal).HasDefaultValue(9);
            e.Property(x => x.RemindersMuted).HasDefaultValue(false);
            e.Property(x => x.DefaultCurrency).HasConversion<string>().HasMaxLength(8);
            e.Property(x => x.DefaultInterestType).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.DefaultInterestRate).HasPrecision(18, 4);
            e.Property(x => x.DefaultFeeAmount).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Debtor>(e =>
        {
            e.ToTable("debtors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
            e.Property(x => x.TelegramUsername).HasMaxLength(64);
            e.HasIndex(x => new { x.OwnerTelegramUserId, x.TelegramUsername });
            e.HasOne(x => x.Owner)
                .WithMany(x => x.Debtors)
                .HasForeignKey(x => x.OwnerTelegramUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Debt>(e =>
        {
            e.ToTable("debts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Principal).HasPrecision(18, 2);
            e.Property(x => x.InterestRate).HasPrecision(18, 4);
            e.Property(x => x.FeeAmount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasConversion<string>().HasMaxLength(8);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.InterestType).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => new { x.OwnerTelegramUserId, x.Status });
            e.HasIndex(x => x.DueOn);
            e.HasOne(x => x.Owner)
                .WithMany(x => x.Debts)
                .HasForeignKey(x => x.OwnerTelegramUserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Debtor)
                .WithMany(x => x.Debts)
                .HasForeignKey(x => x.DebtorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DebtInstallment>(e =>
        {
            e.ToTable("debt_installments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.DebtId, x.Sequence }).IsUnique();
            e.HasIndex(x => new { x.DebtId, x.DueOn });
            e.HasOne(x => x.Debt)
                .WithMany(x => x.Installments)
                .HasForeignKey(x => x.DebtId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.ToTable("payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne(x => x.Debt)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.DebtId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReminderLog>(e =>
        {
            e.ToTable("reminder_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => new { x.DebtId, x.Kind, x.ReminderDate }).IsUnique();
            e.HasOne(x => x.Debt)
                .WithMany(x => x.ReminderLogs)
                .HasForeignKey(x => x.DebtId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
