using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leds.GameEngine.Infrastructure.Persistence.Configurations;

public sealed class SpatialRunHallSessionEntityConfiguration
    : IEntityTypeConfiguration<SpatialRunHallSessionEntity>
{
    public void Configure(EntityTypeBuilder<SpatialRunHallSessionEntity> builder)
    {
        builder.ToTable("spatial_run_hall_sessions", table =>
            table.HasCheckConstraint("ck_spatial_run_hall_storage_revision", "storage_revision >= 0"));
        builder.HasKey(session => new { session.RunId, session.RoomInstanceId });
        // No FK to runs or run_rooms: their current repository replaces rows even when their
        // IDs remain identical. Every data access checks the real records instead.
        builder.Property(session => session.RunId).HasColumnName("run_id").ValueGeneratedNever();
        builder.Property(session => session.RoomInstanceId).HasColumnName("room_instance_id").ValueGeneratedNever();
        builder.Property(session => session.StorageRevision).HasColumnName("storage_revision").IsConcurrencyToken();
        builder.Property(session => session.SnapshotJson).HasColumnName("snapshot_json").HasColumnType("jsonb").IsRequired();
    }
}
