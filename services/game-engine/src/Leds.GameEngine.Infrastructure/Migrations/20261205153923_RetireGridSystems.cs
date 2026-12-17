using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leds.GameEngine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RetireGridSystems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Free the one-open-run slot without purging history or publishing progression events.
            // A graph run with an old grid encounter cannot resume that encounter either.
            migrationBuilder.Sql("""
                UPDATE runs AS r
                SET status = 'Resolved', outcome = 'Abandon',
                    ended_at_utc = CURRENT_TIMESTAMP, updated_at_utc = CURRENT_TIMESTAMP,
                    active_combat_id = NULL, pending_reward_offer_id = NULL,
                    revision = revision + 1
                WHERE r.status IN ('Active', 'Suspended')
                  AND (r.generator_version <> 'infinite-way-v1'
                       OR r.mode = 'DeveloperMapPlaytest'
                       OR EXISTS (
                           SELECT 1 FROM run_active_combats AS c
                           WHERE c.id = r.active_combat_id
                             AND (c.tactical_origin_x <> -1 OR c.tactical_origin_y <> -1)
                       ));
                """);

            migrationBuilder.DropTable(
                name: "run_room_npcs");

            migrationBuilder.DropIndex(
                name: "IX_run_items_ground_room_id_ground_x_ground_y",
                table: "run_items");

            migrationBuilder.DropColumn(
                name: "grid_decor_placements_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_door_cells_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_elevation_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_floor_cells_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_height",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_movement_budget",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_movement_budget_remaining",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_obstacle_cells_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_party_x",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_party_y",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_revealed_cells_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_revealed_node_ids_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_start_x",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_start_y",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_surface_overrides_csv",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "grid_width",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "layout_template_key",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "layout_template_version",
                table: "run_rooms");

            migrationBuilder.DropColumn(
                name: "contact_behavior",
                table: "run_nodes");

            migrationBuilder.DropColumn(
                name: "danger_tell",
                table: "run_nodes");

            migrationBuilder.DropColumn(
                name: "hidden_state",
                table: "run_nodes");

            migrationBuilder.DropColumn(
                name: "ground_x",
                table: "run_items");

            migrationBuilder.DropColumn(
                name: "ground_y",
                table: "run_items");

            migrationBuilder.DropColumn(
                name: "tactical_elevation_csv",
                table: "run_active_combats");

            migrationBuilder.DropColumn(
                name: "tactical_floor_csv",
                table: "run_active_combats");

            migrationBuilder.DropColumn(
                name: "tactical_height",
                table: "run_active_combats");

            migrationBuilder.DropColumn(
                name: "tactical_walkable_csv",
                table: "run_active_combats");

            migrationBuilder.DropColumn(
                name: "tactical_width",
                table: "run_active_combats");

            migrationBuilder.RenameColumn(
                name: "current_grid_node_id",
                table: "run_rooms",
                newName: "current_node_id");

            migrationBuilder.CreateIndex(
                name: "IX_run_items_ground_room_id",
                table: "run_items",
                column: "ground_room_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restores schema only; retired data and sessions require a pre-upgrade backup.
            migrationBuilder.DropIndex(
                name: "IX_run_items_ground_room_id",
                table: "run_items");

            migrationBuilder.RenameColumn(
                name: "current_node_id",
                table: "run_rooms",
                newName: "current_grid_node_id");

            migrationBuilder.AddColumn<string>(
                name: "grid_decor_placements_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "grid_door_cells_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "grid_elevation_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "grid_floor_cells_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "grid_height",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "grid_movement_budget",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "grid_movement_budget_remaining",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "grid_obstacle_cells_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "grid_party_x",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "grid_party_y",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "grid_revealed_cells_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "grid_revealed_node_ids_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "grid_start_x",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "grid_start_y",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "grid_surface_overrides_csv",
                table: "run_rooms",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "grid_width",
                table: "run_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "layout_template_key",
                table: "run_rooms",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "layout_template_version",
                table: "run_rooms",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_behavior",
                table: "run_nodes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "danger_tell",
                table: "run_nodes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "hidden_state",
                table: "run_nodes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ground_x",
                table: "run_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ground_y",
                table: "run_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tactical_elevation_csv",
                table: "run_active_combats",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tactical_floor_csv",
                table: "run_active_combats",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tactical_height",
                table: "run_active_combats",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tactical_walkable_csv",
                table: "run_active_combats",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tactical_width",
                table: "run_active_combats",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "run_room_npcs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    awareness = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    awareness_radius = table.Column<int>(type: "integer", nullable: false),
                    behavior = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    catalog_npc_key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    origin_x = table.Column<int>(type: "integer", nullable: false),
                    origin_y = table.Column<int>(type: "integer", nullable: false),
                    step_count = table.Column<int>(type: "integer", nullable: false),
                    waypoint_index = table.Column<int>(type: "integer", nullable: false),
                    waypoints_csv = table.Column<string>(type: "text", nullable: false),
                    x = table.Column<int>(type: "integer", nullable: false),
                    y = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_run_room_npcs", x => x.id);
                    table.ForeignKey(
                        name: "FK_run_room_npcs_run_rooms_room_id",
                        column: x => x.room_id,
                        principalTable: "run_rooms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_run_items_ground_room_id_ground_x_ground_y",
                table: "run_items",
                columns: new[] { "ground_room_id", "ground_x", "ground_y" });

            migrationBuilder.CreateIndex(
                name: "IX_run_room_npcs_room_id",
                table: "run_room_npcs",
                column: "room_id");
        }
    }
}
