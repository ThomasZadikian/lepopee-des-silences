using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.GameEngine.Infrastructure.Migrations;

[DbContext(typeof(GameEngineDbContext))]
[Migration("20261219180000_PersistSpatialHallPreviewSessions")]
public partial class PersistSpatialHallPreviewSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.CreateTable(
            name: "spatial_hall_preview_sessions",
            columns: table => new
            {
                owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                room_instance_id = table.Column<Guid>(type: "uuid", nullable: false),
                storage_revision = table.Column<long>(type: "bigint", nullable: false),
                snapshot_json = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_spatial_hall_preview_sessions", session => session.owner_id);
                table.CheckConstraint("ck_spatial_hall_preview_storage_revision", "storage_revision >= 0");
            });

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "spatial_hall_preview_sessions");
}
