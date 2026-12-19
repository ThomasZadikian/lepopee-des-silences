using Leds.Player.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.Player.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlayerDbContext))]
[Migration("20261219215000_AddPalaceShardPurchaseDebits")]
public sealed class AddPalaceShardPurchaseDebits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "player_palace_shard_debits",
            columns: table => new
            {
                purchase_id = table.Column<Guid>(type: "uuid", nullable: false),
                player_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<int>(type: "integer", nullable: false),
                succeeded = table.Column<bool>(type: "boolean", nullable: false),
                remaining_balance = table.Column<int>(type: "integer", nullable: false),
                decided_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_player_palace_shard_debits", row => row.purchase_id);
                table.ForeignKey("FK_player_palace_shard_debits_player_profiles_player_id",
                    row => row.player_id, "player_profiles", "id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_player_palace_shard_debits_player_id", "player_palace_shard_debits", "player_id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "player_palace_shard_debits");
    }
}
