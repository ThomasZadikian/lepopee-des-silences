using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.GameEngine.Infrastructure.Migrations;

[DbContext(typeof(GameEngineDbContext))]
[Migration("20261219183500_PersistRunExplorationMode")]
public partial class PersistRunExplorationMode : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "exploration_mode", table: "runs", type: "integer", nullable: false, defaultValue: 0);
        migrationBuilder.AddCheckConstraint(
            name: "ck_runs_exploration_mode", table: "runs", sql: "exploration_mode IN (0, 1)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "ck_runs_exploration_mode", table: "runs");
        migrationBuilder.DropColumn(name: "exploration_mode", table: "runs");
    }
}
