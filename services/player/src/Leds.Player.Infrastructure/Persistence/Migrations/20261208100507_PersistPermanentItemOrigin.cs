using Leds.Player.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.Player.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlayerDbContext))]
[Migration("20261208100507_PersistPermanentItemOrigin")]
public partial class PersistPermanentItemOrigin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "origin_kind", table: "player_permanent_items", type: "character varying(32)", maxLength: 32, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "origin_room_name", table: "player_permanent_items", type: "text", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "origin_actor_name", table: "player_permanent_items", type: "text", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "origin_actor_name", table: "player_permanent_items");
        migrationBuilder.DropColumn(name: "origin_room_name", table: "player_permanent_items");
        migrationBuilder.DropColumn(name: "origin_kind", table: "player_permanent_items");
    }
}
