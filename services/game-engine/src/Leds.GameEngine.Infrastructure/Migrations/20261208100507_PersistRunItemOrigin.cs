using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.GameEngine.Infrastructure.Migrations;

[DbContext(typeof(GameEngineDbContext))]
[Migration("20261208100507_PersistRunItemOrigin")]
public partial class PersistRunItemOrigin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "origin_kind", table: "run_items", type: "character varying(32)", maxLength: 32, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "origin_room_name", table: "run_items", type: "text", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "origin_actor_name", table: "run_items", type: "text", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "origin_actor_name", table: "run_items");
        migrationBuilder.DropColumn(name: "origin_room_name", table: "run_items");
        migrationBuilder.DropColumn(name: "origin_kind", table: "run_items");
    }
}
