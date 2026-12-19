using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.GameEngine.Infrastructure.Migrations;

[DbContext(typeof(GameEngineDbContext))]
[Migration("20261219184200_PersistSpatialRunHallSessions")]
public partial class PersistSpatialRunHallSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.CreateTable(
            name: "spatial_run_hall_sessions",
            columns: table => new
            {
                run_id = table.Column<Guid>(type: "uuid", nullable: false),
                room_instance_id = table.Column<Guid>(type: "uuid", nullable: false),
                storage_revision = table.Column<long>(type: "bigint", nullable: false),
                snapshot_json = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_spatial_run_hall_sessions", session => new { session.run_id, session.room_instance_id });
                table.CheckConstraint("ck_spatial_run_hall_storage_revision", "storage_revision >= 0");
            });

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "spatial_run_hall_sessions");
}
