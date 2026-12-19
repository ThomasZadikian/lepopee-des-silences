using Leds.Player.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leds.Player.Infrastructure.Persistence.Configurations;

public sealed class PalaceShardDebitEntityConfiguration : IEntityTypeConfiguration<PalaceShardDebitEntity>
{
    public void Configure(EntityTypeBuilder<PalaceShardDebitEntity> builder)
    {
        builder.ToTable("player_palace_shard_debits");
        builder.HasKey(receipt => receipt.PurchaseId);
        builder.Property(receipt => receipt.PurchaseId).HasColumnName("purchase_id").ValueGeneratedNever();
        builder.Property(receipt => receipt.PlayerId).HasColumnName("player_id");
        builder.Property(receipt => receipt.Amount).HasColumnName("amount");
        builder.Property(receipt => receipt.Succeeded).HasColumnName("succeeded");
        builder.Property(receipt => receipt.RemainingBalance).HasColumnName("remaining_balance");
        builder.Property(receipt => receipt.DecidedAtUtc).HasColumnName("decided_at_utc");

        builder.HasIndex(receipt => receipt.PlayerId);
        builder.HasOne<PlayerProfileEntity>()
            .WithMany()
            .HasForeignKey(receipt => receipt.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
