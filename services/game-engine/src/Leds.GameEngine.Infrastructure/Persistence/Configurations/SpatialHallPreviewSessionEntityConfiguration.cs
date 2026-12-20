using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leds.GameEngine.Infrastructure.Persistence.Configurations;

public sealed class SpatialHallPreviewSessionEntityConfiguration
    : IEntityTypeConfiguration<SpatialHallPreviewSessionEntity>
{
    public void Configure(EntityTypeBuilder<SpatialHallPreviewSessionEntity> builder)
    {
        builder.ToTable("spatial_hall_preview_sessions", table =>
            table.HasCheckConstraint("ck_spatial_hall_preview_storage_revision", "storage_revision >= 0"));
        builder.HasKey(session => session.OwnerId);
        builder.Property(session => session.OwnerId).HasColumnName("owner_id").ValueGeneratedNever();
        builder.Property(session => session.RoomInstanceId).HasColumnName("room_instance_id");
        builder.Property(session => session.StorageRevision).HasColumnName("storage_revision").IsConcurrencyToken();
        builder.Property(session => session.SnapshotJson).HasColumnName("snapshot_json").HasColumnType("jsonb").IsRequired();
    }
}
