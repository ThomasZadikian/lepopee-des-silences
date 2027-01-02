Describe 'Native launcher and verification scripts' {
    BeforeAll {
        $repository = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
        $project = Join-Path $repository 'apps/game-desktop'
        $runGodot = Join-Path $repository 'scripts/dev/run-godot.ps1'
        $startGame = Join-Path $repository 'scripts/dev/start-game.ps1'
        $verifyNative = Join-Path $project 'scripts/verify-native.ps1'
        $godotFixture = Join-Path $TestDrive 'godot-fixture.ps1'

        # Capture command boundaries and write actual smoke log/export files without
        # launching Godot. The Windows build job separately runs the real engine.
        @'
    $command = @($args)
    $state = $global:IwNativeLauncherTest
    $state.Commands.Add($command)
    $global:LASTEXITCODE = 0
    if ($command -contains '--version') {
        $state.Version
        return
    }
    if ($command -contains '--import') {
        $global:LASTEXITCODE = $state.ImportExit
        return
    }
    if ($command -contains '--export-release') {
        if ($state.ExportExit) {
            $global:LASTEXITCODE = $state.ExportExit
            return
        }
        $target = $command[-1]
        $directory = Split-Path -Parent $target
        [IO.File]::WriteAllText($target, 'exe fixture')
        [IO.File]::WriteAllText((Join-Path $directory 'InfiniteWay.pck'), 'pck fixture')
        $runtime = Join-Path $directory 'data_InfiniteWay_windows_x86_64'
        [void][IO.Directory]::CreateDirectory($runtime)
        [IO.File]::WriteAllText((Join-Path $runtime 'InfiniteWay.dll'), 'assembly fixture')
        if ($state.CompleteExport) {
            [IO.File]::WriteAllText((Join-Path $runtime 'coreclr.dll'), 'runtime fixture')
        }
        return
    }
    if ($command -contains '--log-file') {
        $log = $command[[array]::IndexOf($command, '--log-file') + 1]
        [void]$state.LogDirectories.Add((Split-Path -Parent $log))
        $mode = $command[-1]
        if ($mode -eq $state.FailedMode) {
            $global:LASTEXITCODE = 7
            return
        }
        $markers = @{
            '--experience-smoke' = @('PROLOGUE_STARTER_GEAR_OK','CAMPAIGN_CONTENT_CATALOG_OK','CAMPAIGN_REWARD_CONTRACT_OK','CAMPAIGN_ENCOUNTER_POPULATION_OK','CAMPAIGN_QUEST_DEFINITIONS_OK','CAMPAIGN_INTERACTION_FLOW_OK','CAMPAIGN_LOOKUP_ALLOCATIONS_OK','CAMPAIGN_MAP_CONTRACT_OK','JOURNEY_XP_OK','CONTRIBUTION_XP_OK','HIZUMI_GODS_LOCK_NATIVE_OK','NOTEBOOK_XP_OK','NOTEBOOK_ACTIONS_OK','EQUIPMENT_COMPATIBILITY_UI_OK','TEMPLE_EXPLORATION_QUEST_OK','TEMPLE_LIBRARY_QUEST_OK','CAMP_TEMPLE_QUEST_REWARDS_OK','SILENT_PRAYER_RULES_OK','TEMPLE_ARTS_QUEST_RULES_OK','TEMPLE_SUPPLY_CHESTS_RULES_OK','FERN_MUSHROOM_PICKUP_RULES_OK','TEMPLE_MAIN_CHAPTERS_RULES_OK')
            '--library-quest-smoke' = @('TEMPLE_LIBRARY_NATIVE_OK')
            '--ghost-quest-smoke' = @('RELIC_DISTANT_MARKER_OK','RELIC_AMBUSH_OK','ANNEX_GROUND_PROPS_OK','GHOST_VISIBLE_DIALOGUE_INPUT_OK','BATTLE_RETURN_POSITION_OK','EMPEROR_GHOST_RULES_OK','JOURNEY_WIN temple.emperor-ghost','EMPEROR_GHOST_QUEST_OK')
            '--title-smoke' = @('EXPLORATION_INTERACTION_RADIUS_OK','AUDIO_CHANNELS_OK','PREFERENCES_OK','TITLE_SMOKE_OK','NOOOLUTH_SAVE_OK','AMBIENT_FAUNA_PREWARM_OK','NATIVE_SAVE_ARCHIVE_OK','NATIVE_MANUAL_SAVE_UI_OK','TITLE_SAVE_ARCHIVE_UI_OK','EXPLORATION_SOUND_BANK_OK','EXPLORATION_SOUND_RUNTIME_OK','NATIVE_PICKUP_SOUND_OK','BATTLE_DEFEAT_MUSIC_OK','SALAMANDER_MUSIC_OK','CAMPAIGN_MUSIC_OK','PROLOGUE_SAVE_OK','FERN_SAVE_COMPAT_OK','CORRIDOR_SAVE_OK','PROLOGUE_NO_VIDEO_ASSETS_OK','PROLOGUE_LIVE_OK title')
            '--camp-smoke' = @('CAMP_PASSAGE_MARKERS_TOUCH_OK','CAMP_RESIDENT_DIALOGUE_OK : iria','CAMP_RESIDENT_DIALOGUE_OK : silas','CAMP_RESIDENT_DIALOGUE_OK : nora','EXPLORATION_HUD_OK','EXPLORATION_CHARSETS_OK','EXPLORATION_GAIT_OK','CAMP_RESIDENT_CHARSETS_OK','CAMP_PICKUPS_OK','PROLOGUE_INVENTORY_UI_OK','CAMP_CONVERSATION_STAGE_OK hizumi','CAMP_CONVERSATION_STAGE_OK siblings','CAMP_PARTY_RECRUITED_OK','CAMP_BASILE_REPORT_OK','CAMP_PROP_GEOMETRY_OK','CAMP_SMOKE_OK','CAMP_SHARED_MARKERS_OK','CAMP_SHARED_NOTICES_OK','CAMP_NPC_PROXIMITY_OK','RUN_CHECKPOINT_OK','CAMP_PERSON_SEPARATION_OK')
            '--prologue-smoke' = @('CAMP_PASSAGE_MARKERS_TOUCH_OK','HEARTH_OBSERVATION_OK','GALLERY_MASONRY_CONTACT_OK','EXPLORATION_HUD_OK','EXPLORATION_CHARSETS_OK','EXPLORATION_GAIT_OK','CAMP_RESIDENT_CHARSETS_OK','CAMP_PICKUPS_OK','PROLOGUE_INVENTORY_UI_OK','CAMP_CONVERSATION_STAGE_OK hizumi','CAMP_CONVERSATION_STAGE_OK siblings','CAMP_PARTY_RECRUITED_OK','CAMP_BASILE_REPORT_OK','CAMP_PROP_GEOMETRY_OK','CAMP_SMOKE_OK','CAMP_SHARED_MARKERS_OK','CAMP_SHARED_NOTICES_OK','CAMP_AUTOMATIC_PASSAGE_OK','CAMP_NPC_PROXIMITY_OK','EXPLORATION_ARTS_CATEGORY_OK','TEMPLE_LAYERS_OK','NATIVE_DIALOGUE_LAYOUT_OK','PRIESTESS_EVENT_OK','DISCOVERIES_JOURNAL_OK','DISCOVERIES_TUTORIAL_OK','TEMPLE_CONTEXTUAL_PASSAGE_OK','TEMPLE_HEARTH_OK','COMPANION_NOTES_OK','TEMPLE_ARRIVAL_CAMERA_OK','TEMPLE_HIDDEN_FINDS_OK','TEMPLE_SMOKE_OK','TEMPLE_GALLERY_ARCH_OK','TEMPLE_GALLERY_ARCH_DEPTH_OK','TEMPLE_GALLERY_PAINTING_OK','TEMPLE_GALLERY_OK','TEMPLE_GALLERY_ENTRY_OK','PROLOGUE_LIVE_OK gallery')
            '--desktop-flow-smoke' = @('PROLOGUE_STARTER_GEAR_UI_OK','CAMP_PASSAGE_MARKERS_TOUCH_OK','HEARTH_OBSERVATION_OK','GALLERY_MASONRY_CONTACT_OK','JOURNEY_WIN clearing.wolf','AMBIENT_FAUNA_OK Camp','AMBIENT_FOLIAGE_OK Camp','AMBIENT_FAUNA_OK Clearing','AMBIENT_FOLIAGE_OK Clearing','TITLE_MANUAL_LOAD_FLOW_OK','EXPLORATION_HUD_OK','PROLOGUE_NO_VIDEO_ASSETS_OK','PROLOGUE_LIVE_OK title','PROLOGUE_LIVE_OK clearing','PROLOGUE_LIVE_OK duel','PROLOGUE_LIVE_OK return','PROLOGUE_LIVE_OK camp','CLEARING_MOVEMENT_LESSON_OK','CLEARING_FREE_RETURN_OK','CAMP_WEST_ARRIVAL_OK','CAMP_ARRIVAL_CAMERA_OK','CAMP_ARRIVAL_TUTORIAL_OK','CAMP_ALEX_PENCIL_OK','EXPLORATION_CHARSETS_OK','EXPLORATION_GAIT_OK','CAMP_RESIDENT_CHARSETS_OK','CAMP_PICKUPS_OK','PROLOGUE_INVENTORY_UI_OK','CAMP_CONVERSATION_STAGE_OK hizumi','CAMP_CONVERSATION_STAGE_OK siblings','CAMP_PARTY_RECRUITED_OK','CAMP_BASILE_REPORT_OK','CAMP_PROP_GEOMETRY_OK','CAMP_SMOKE_OK','CAMP_SHARED_MARKERS_OK','CAMP_SHARED_NOTICES_OK','CAMP_AUTOMATIC_PASSAGE_OK','CAMP_NPC_PROXIMITY_OK','EXPLORATION_ARTS_CATEGORY_OK','TEMPLE_LAYERS_OK','NATIVE_DIALOGUE_LAYOUT_OK','PRIESTESS_EVENT_OK','DISCOVERIES_JOURNAL_OK','DISCOVERIES_TUTORIAL_OK','TEMPLE_CONTEXTUAL_PASSAGE_OK','TEMPLE_HEARTH_OK','COMPANION_NOTES_OK','TEMPLE_ARRIVAL_CAMERA_OK','TEMPLE_HIDDEN_FINDS_OK','TEMPLE_SMOKE_OK','TEMPLE_GALLERY_ARCH_OK','TEMPLE_GALLERY_ARCH_DEPTH_OK','TEMPLE_GALLERY_PAINTING_OK','TEMPLE_GALLERY_OK','TEMPLE_GALLERY_ENTRY_OK','PROLOGUE_LIVE_OK gallery','PROLOGUE_INVENTORY_CARRY_OK','DESKTOP_FLOW_OK','TEMPLE_GALLERY_RESUME_OK','LENTILLES_BACKTRACK_OK','TEMPLE_GALLERY_RETURN_OK','CLEARING_RELAUNCH_OK','PROLOGUE_BACKTRACK_OK')
            '--world-clock-smoke' = @('WORLD_CLOCK_CORE_OK','WORLD_CLOCK_SAVE_OK','WORLD_CLOCK_MAP_OK : camp','WORLD_CLOCK_MENU_PAUSE_OK : camp','WORLD_CLOCK_MENU_PAUSE_OK : annexe-bibliotheque','WORLD_CLOCK_MAP_OK : annexe-chambre-cachee','WORLD_CLOCK_PRESENTATION_OK')
            '--annex-flow-smoke' = @('TEMPLE_CHEST_INTERACTION_LOCK_OK','WORKSHOP_RUBBLE_SEAL_OK','TEMPLE_ANNEX_ROUTES_OK','SILENT_PRAYER_NATIVE_OK','TEMPLE_SUPPLY_CHEST_ANNEX_OK : atelier','TEMPLE_SUPPLY_CHEST_ANNEX_OK : reserves','TEMPLE_ANNEX_ROUNDTRIP_OK : bibliotheque','TEMPLE_ANNEX_ROUNDTRIP_OK : quartiers','TEMPLE_ANNEX_ROUNDTRIP_OK : culte','TEMPLE_ANNEX_ROUNDTRIP_OK : atelier','TEMPLE_ANNEX_ROUNDTRIP_OK : reserves','TEMPLE_ANNEX_ROUNDTRIP_OK : chambre-cachee','TEMPLE_ANNEX_RELOAD_OK : chambre-cachee','TEMPLE_ANNEX_ROUNDTRIP_OK : faille-nord','FERN_MUSHROOMS_NATIVE_OK','FERN_NORTH_COMPAT_OK')
            '--annex-bestiary-smoke' = @('TEMPLE_EFFECT_REPLAY_OK AnnexEncounter','ANNEX_BESTIARY_RULES_OK','ANNEX_TUNNEL_REPLAY_OK','ANNEX_BESTIARY_DEFEAT_OK','ANNEX_BESTIARY_REAL_WALK_OK : annexe-bibliotheque','ANNEX_BESTIARY_REAL_WALK_OK : annexe-quartiers','ANNEX_BESTIARY_REAL_WALK_OK : annexe-culte','ANNEX_BESTIARY_REAL_WALK_OK : annexe-faille-nord','FERN_MUSHROOM_BATTLE_OK','ANNEX_BESTIARY_FLOW_OK')
            '--passage-visual-smoke' = @('PROLOGUE_PASSAGE_CACHE_OK','PROLOGUE_PASSAGE_LOAD_OK','PROLOGUE_PASSAGE_VISUAL_OK')
            '--decommission-palais-smoke' = @('PALACE_DECOMMISSION_NATIVE_OK')
            '--clearing-intro-smoke' = @('BATTLE_FEEDBACK_DELAYED_DEATH_OK','RESIDENT_ATTENTION_OK','CLEARING_DUEL_CONTACT_OK action.basic.attack','CLEARING_DUEL_CONTACT_OK skill.wolf.bite','AMBIENT_FAUNA_OK Clearing','AMBIENT_FOLIAGE_OK Clearing','CLEARING_PACED_ACTION_OK','EXPLORATION_HUD_OK','PROLOGUE_LIVE_OK clearing','PROLOGUE_LIVE_OK duel','PROLOGUE_LIVE_OK return','PROLOGUE_LIVE_OK camp','EXPLORATION_CHARSETS_OK','EXPLORATION_GAIT_OK','CLEARING_INTRO_SMOKE_OK','CINEMATIC_NO_NOTICES_OK','WOLF_EXPRESSIVE_INTRO_OK','SIDE_BATTLE_PIXEL_EXPRESSIF_OK','WOLF_PIXEL_EXPRESSIF_LIVE_OK','BATTLE_METER_ACCESS_OK player ready','BATTLE_METER_ACCESS_OK player verdict','BATTLE_DEPTH_CLEARING_OK','SIDE_BATTLE_REPLAY_OK','BATTLE_ART_SEAL_OK','SINGLE_BATTLE_SYSTEM_OK','SIDE_BATTLE_CHARSETS_OK','SIDE_BATTLE_MONSTERS_PIXEL_EXPRESSIF_OK','SIDE_BATTLE_TARGET_HALO_OK','CLEARING_TUTORIAL_OK','CLEARING_POINTER_TARGET_OK','SIDE_BATTLE_TARGET_LAYOUT_OK','CLEARING_GUARD_ITEM_INSPECTION_OK','NATIVE_DOSSIER_ATLAS_OK','CLEARING_DOSSIER_EXPLANATIONS_OK','PERCE_NUIT_DAMAGE_HEAL_OK','PERCE_NUIT_PAINT_OK','CLEARING_RANK_RANGE_VICTORY_OK','CLEARING_DUEL_OK scene=SideBattle','CLEARING_MOVEMENT_LESSON_OK','CLEARING_FREE_RETURN_OK','CAMP_WEST_ARRIVAL_OK','CAMP_ARRIVAL_CAMERA_OK','CAMP_ARRIVAL_TUTORIAL_OK','CLEARING_RETURN_OK')
            '--developer' = @('BATTLE_METER_ACCESS_OK developer ready','BATTLE_METER_ACCESS_OK developer verdict','CLEARING_RETURN_OK','WOLF_EXPRESSIVE_INTRO_OK','SIDE_BATTLE_PIXEL_EXPRESSIF_OK','WOLF_PIXEL_EXPRESSIF_LIVE_OK')
            '--training-smoke' = @('ANALYSE_ALL_LIVING_PERMANENT_OK','HEALTH_GAUGE_PALETTE_OK','HEALTH_GUARD_OVERLAY_OK','VICTORY_RECOVERY_OK','HIZUMI_WATER_NATIVE_ACTION_OK','HIZUMI_LIGHT_NATIVE_ACTION_OK','RESOURCE_RESTORATION_STARS_OK','MINA_DARK_NATIVE_ACTION_OK','MINA_WIND_NATIVE_ACTION_OK','MINA_EARTH_NATIVE_ACTION_OK','PORTEUR_WIND_PAINT_OK','PORTEUR_WIND_NATIVE_ACTION_OK','PORTEUR_EARTH_PAINT_OK','BATTLE_PERIODIC_STACK_BADGES_OK','PORTEUR_EARTH_NATIVE_ACTION_OK','PORTEUR_FIRE_PAINT_OK','SATYR_ICE_PAINT_OK','SATYR_LIGHTNING_PAINT_OK','SATYR_STATE_ROTATION_OK','BATTLE_STATUS_CATALOG_ROTATION_OK','BATTLE_STATUS_BURNING_PAINT_OK','SATYR_FLAME_PAINT_OK','BATTLE_FEEDBACK_NORMALIZED_OK','BATTLE_STATUS_DETAIL_OK','TEMPLE_EFFECT_SCALE_OK','BATTLE_STATUS_VISUALS_OK','BATTLE_ITEM_FLIGHT_OK','BATTLE_GHOST_PAINT_OK','COMBAT_MANA_NATIVE_OK','DISAPPEAR_ONE_HIT_OK','SPELL_MAGNITUDE_CARD_OK','BATTLE_ITEM_STACK_PANEL_OK','BATTLE_EFFECT_READABILITY_OK','BATTLE_EFFECT_PIGMENT_OK','BATTLE_EFFECT_DRAW_OK','ENEMY_GAUGES_OK','SIDE_BATTLE_TEAM_MOTION_OK','BATTLE_NOCTURNE_OK','RANK_SELECTOR_OK','SIDE_BATTLE_PROJECTION_OK','SIDE_BATTLE_UNDERGROUND_FLOOR_OK','SIDE_BATTLE_REPLAY_OK','SIDE_BATTLE_TIMING_OK','COMBAT_PRESENTATION_PACING_OK','SIDE_BATTLE_CAMERA_OK','BATTLE_DEPTH_PROTOTYPE_OK','BASIC_DEFENSE_CRITICAL_OK','HEAL_PERIODIC_CRITICAL_OK','PERIODIC_STACKING_NATIVE_OK','BATTLE_ART_SEAL_OK','SINGLE_BATTLE_SYSTEM_OK','SIDE_BATTLE_CHARSETS_OK','SIDE_BATTLE_MONSTERS_PIXEL_EXPRESSIF_OK','SIDE_BATTLE_PIXEL_EXPRESSIF_OK','SIDE_BATTLE_TARGET_HALO_OK','SIDE_BATTLE_ATLAS_OK','MINA_BEAR_PAINT_OK','PERCE_NUIT_PAINT_OK','SCRIPTED_VERDICT_OK','CAMPAIGN_PORTRAIT_CONTRACT_OK','COMBAT_DIALOGUE_GATE_OK','NATIVE_DOSSIER_BRANCH_ATLAS_OK','COMBAT_ARTS_CATEGORY_OK','COMBAT_ARTS_EFFECTS_OK','PROLOGUE_ENEMIES_OK','GIANT_SALAMANDER_OK','SALAMANDER_BREATH_PAINT_OK','CAMPAIGN_BATTLE_TRANSACTION_OK','FOLIE_BATTLE_TRANSACTION_OK','FOLIE_FINDS_COMBAT_OK','GROTTO_BATTLE_TRANSACTION_OK','PRIESTESS_BLESSING_COMBAT_OK','ENGRAVED_STONES_OK','GREEN_STONE_OK','INFINITE_WAY_TRAINING_SMOKE_OK')
            '--lentilles-smoke' = @('LENTILLES_STAIR_MASONRY_OK','ART_INTERACTION_MARKERS_OK','PROLOGUE_LIVE_OK lentilles','TEMPLE_LENTILLES_OK','LENTILLES_NOTE_DIALOGUE_PAGES_OK','LENTILLES_DEPTH_LANTERN_OK','LENTILLES_ARRIVAL_SEALS_OK','EXPLORATION_ART_MANA_OK','LENTILLES_ARTS_LESSON_OK','LENTILLES_PUZZLE_OK','EXPLORATION_QUICK_ARTS_OK','TEMPLE_ARTS_QUEST_NATIVE_OK','TEMPLE_SUPPLY_CHEST_LENTILLES_OK')
            '--folie-smoke' = @('PROLOGUE_LIVE_OK folie','TEMPLE_FOLIE_OK','FOLIE_ENCOUNTER_METER_OK','FOLIE_ROOM_FINDS_OK','FOLIE_PASSAGE_MARKERS_OK')
            '--folie-flow-smoke' = @('LENTILLES_STAIR_BOTTOM_OK','FOLIE_FIRST_ENTRY_OK','FOLIE_ARRIVAL_DIALOGUE_OK','FOLIE_LENTILLES_RETURN_OK','TEMPLE_FOLIE_FLOW_OK')
            '--folie-encounter-flow-smoke' = @('TEMPLE_EFFECT_REPLAY_OK PrologueEncounter','JOURNEY_WIN folie.1','LENTILLES_STAIR_BOTTOM_OK','FOLIE_REAL_MOVEMENT_ENCOUNTER_OK','BATTLE_DEPTH_STAGE_OK : Folie C','FOLIE_BATTLE_FLOW_VICTORY_OK','MONSTER_PIXEL_EXPRESSIF_LIVE_OK PrologueEncounter','VICTORY_THREAD_OK','TEMPLE_FOLIE_ENCOUNTER_FLOW_OK')
            '--grotte-smoke' = @('GROTTO_SCENERY_OK','GROTTO_PREVIEW_OK','GROTTO_ANOMALY_VISUAL_OK')
            '--grotte-story-smoke' = @('GROTTO_STORY_OK','GROTTO_RUNES_DIALOGUE_PAGES_OK','GROTTO_RUNE_REREAD_OK','GROTTO_SALAMANDER_CHARGE_OK')
            '--grotte-aftermath-smoke' = @('GROTTO_AFTERMATH_OK','GROTTO_AFTERMATH_DIALOGUE_PAGES_OK')
            '--grotte-flow-smoke' = @('GROTTO_BATTLE_MUSIC_ROUTE_OK','TEMPLE_EFFECT_REPLAY_OK GrottoEncounter','JOURNEY_WIN grotto.salamander','GROTTO_FOLIE_EXIT_OK','GROTTO_PLANT_FIRST_OK','GROTTO_SALAMANDER_CHARGE_OK','GROTTO_ARRIVAL_DIALOGUE_OK','TEMPLE_EXPEDITION_MAIN_NATIVE_OK','BATTLE_DEPTH_STAGE_OK : Grotte C','GROTTO_BATTLE_FLOW_VICTORY_OK','MONSTER_PIXEL_EXPRESSIF_LIVE_OK GrottoEncounter','VICTORY_THREAD_OK','GROTTO_AFTERMATH_OK','GROTTO_RUNES_AFTER_BATTLE_OK','GROTTO_AFTERMATH_REENTRY_OK','GROTTO_FLOW_OK','GROTTO_RUNES_DIALOGUE_PAGES_OK','GROTTO_AFTERMATH_DIALOGUE_PAGES_OK')
            '--faille-smoke' = @('FERN_WALK_OK')
            '--faille-story-smoke' = @('FERN_STORY_OK','FERN_STORY_DIALOGUE_PAGES_OK')
            '--faille-flow-smoke' = @('FERN_STORY_OK','FERN_STORY_DIALOGUE_PAGES_OK','FERN_OBSERVATIONS_OK','FERN_LOOT_OK','FERN_WALK_OK','CORRIDOR_WALK_OK','CORRIDOR_FLOW_OK','FERN_FLOW_OK','PROLOGUE_END_LIVE_OK','PROLOGUE_END_CONTINUATION_OK','NOOOLUTH_CANONICAL_CAMPAIGN_OK','NOOOLUTH_HORIZON_OK','NOOOLUTH_OPENING_OK','TEMPLE_DEPTHS_MAIN_NATIVE_OK','NOOOLUTH_OPENING_RELOAD_OK','NOOOLUTH_LEGACY_DEEP_RESUME_OK')
            '--noooluth-smoke' = @('NOOOLUTH_HEIGHT_OK','NOOOLUTH_REGION_LOOKUP_OK','NOOOLUTH_WEATHER_VISUAL_OK','NOOOLUTH_INPUT_OK','NOOOLUTH_ROOT_HEIGHT_OK','NOOOLUTH_BELVEDERE_OK crags-2','NOOOLUTH_BELVEDERE_OK city','NOOOLUTH_CONTINUOUS_WORLD_OK : 33 lieux / 34 plaques jouables, 38 raccords')
            '--noooluth-regional-smoke' = @('NOOOLUTH_DEPTH_OK parallax=True','NOOOLUTH_REGIONAL_CLIMATE_OK six états','NOOOLUTH_REGIONAL_STATE_PROOF_OK frost','NOOOLUTH_REGIONAL_STATE_PROOF_OK dry','NOOOLUTH_FALLEN_TRUNK_OK','NOOOLUTH_VISUAL_WATER_OK','NOOOLUTH_MIXED_NIGHT_GLAZE_OK','NOOOLUTH_AUTHORED_OCCLUSION_OK')
            '--noooluth-basin-smoke' = @('BASIN_XP_RESUME_OK','NOOOLUTH_BASIN_FOUR_NIGHT_MASKS_OK','NOOOLUTH_BASIN_SIX_STATES_OK','NOOOLUTH_BASIN_EVACUATION_RELOAD_OK','NOOOLUTH_BASIN_NIGHT_RELOAD_OK','NOOOLUTH_LOCAL_CLIMATE_HOLD_OK')
            '--noooluth-ecology-smoke' = @('NOOOLUTH_ECOLOGY_OK','NOOOLUTH_ECOLOGY_SCENE_OK','NOOOLUTH_SPECIES_HABITATS_OK','NOOOLUTH_HERDS_OK','NOOOLUTH_MOTION_OK','NOOOLUTH_PASSAGE_OK')
            '--noooluth-traversals-smoke' = @('NOOOLUTH_TWELVE_TRAVERSALS_OK','NOOOLUTH_THREE_SUNS_OK','NOOOLUTH_OVERLAY_PRIORITY_OK frost','NOOOLUTH_OVERLAY_PRIORITY_OK transition')
            '--noooluth-rest-smoke' = @('NOOOLUTH_SHELTERS_OK','NOOOLUTH_REST_UI_OK')
            '--noooluth-story-gates-smoke' = @('NOOOLUTH_STORY_BARRIERS_OK','NOOOLUTH_STORY_BARRIERS_SCENE_OK')
            '--noooluth-hotel-smoke' = @('NOOOLUTH_HOTEL_LAYOUT_OK','NOOOLUTH_HOTEL_DIALOGUES_OK','NOOOLUTH_HOTEL_DIALOGUE_REPLAY_OK','NOOOLUTH_HOTEL_APPLE_OK','NOOOLUTH_HOTEL_LOOT_OK','NOOOLUTH_HOTEL_LOOT_MENU_OK','NOOOLUTH_HOTEL_SLEEP_OK','NOOOLUTH_HOTEL_OK')
            '--noooluth-city-arrival-smoke' = @('NOOOLUTH_HOTEL_REPEAT_REST_OK','NOOOLUTH_CITY_ARRIVAL_OK','NOOOLUTH_CITY_DREAM_CONTINUOUS_OK')
            '--noooluth-town-smoke' = @('NOOOLUTH_CITY_GATES_OK','NOOOLUTH_TOWN_LIFE_OK','NOOOLUTH_EQUIPMENT_OK','NOOOLUTH_EQUIPMENT_UI_OK','NOOOLUTH_COMMERCE_OK','NOOOLUTH_TOWN_SHOPS_UI_OK','NOOOLUTH_MARKET_RING_OK','NOOOLUTH_UNKNOWN_TRAVELLER_OK','NOOOLUTH_TOWN_OK')
            '--noooluth-market-archive-smoke' = @('NOOOLUTH_MARKET_ARCHIVE_OK counter-after-wake','NOOOLUTH_MARKET_ARCHIVE_OK upper-landing','NOOOLUTH_MARKET_ARCHIVE_OK counter-before-wake')
            '--noooluth-lab-smoke' = @('FIELD_ART_MARKERS_OK','LAB_EXIT_OK','PREFERENCES_FOREST_OK','NOOOLUTH_LAB_LAYOUT_OK','NOOOLUTH_RESIDENT_CHARSETS_OK','NOOOLUTH_TRAILS_OK','NOOOLUTH_SHORE_OK','NOOOLUTH_HUNTER_OK','NOOOLUTH_CALF_OK','NOOOLUTH_SURVEY_OK','NOOOLUTH_GROVE_OK','NOOOLUTH_BELL_OK','NOOOLUTH_STATION_OK','NOOOLUTH_SEA_OK','NOOOLUTH_GALLERIES_OK','NOOOLUTH_CONVOY_OK','NOOOLUTH_FIELD_ART_OK','NOOOLUTH_WAYSIDES_OK','MARSH_BATTLE_FLOW_VICTORY_OK','MONSTER_PIXEL_EXPRESSIF_LIVE_OK Marsh','NOOOLUTH_TRAIL_ARCHIVE_OK','NOOOLUTH_LAB_ARCHIVE_OK','NOOOLUTH_LAB_OK')
            '--mina-dream-smoke' = @('MINA_DREAM_COMBAT_OK','MONSTER_PIXEL_EXPRESSIF_LIVE_OK MinaDream','MINA_DREAM_FLOW_OK')
            '--noooluth-resume-smoke' = @('NOOOLUTH_LEGACY_ARCHIVE_OK','NOOOLUTH_TITLE_RESUME_OK','NOOOLUTH_CANONICAL_CAMPAIGN_OK','NOOOLUTH_HORIZON_OK','NOOOLUTH_OPENING_OK','TEMPLE_DEPTHS_MAIN_NATIVE_OK','NOOOLUTH_OPENING_RELOAD_OK','NOOOLUTH_LEGACY_DEEP_RESUME_OK')
            '--noooluth-cartography-smoke' = @('QUEST_AUTO_FOLLOW_OK','NOOOLUTH_CARTOGRAPHY_OK','QUEST_REGISTER_CARTOGRAPHY_OK','NOOOLUTH_ATLAS_NAMES_OK')
            '--noooluth-quest-smoke' = @('HORIZON_DOCK_AVOIDANCE_INPUT_OK','QUEST_NOTICE_QUEUE_OK','QUEST_SCROLL_ALL_OK','QUEST_MARKER_PROJECTION_OK','NOOOLUTH_REGION_LOOKUP_OK','QUEST_REGISTER_NATIVE_UI_OK')
            '--native-campaign-smoke' = @('ELEMENTAL_SAVE_MIGRATION_OK','NATIVE_CAMPAIGN_SMOKE_OK','NATIVE_CAMPAIGN_UI_OK','SIDE_BATTLE_RETRY_OK')
        }
        if (-not $markers.ContainsKey($mode)) {
            throw "Unknown Godot smoke fixture mode: $mode"
        }
        $markers[$mode] | Where-Object { $_ -ne $state.MissingMarker } | Set-Content -LiteralPath $log
        return
    }
    $global:LASTEXITCODE = $state.LaunchExit
'@ | Set-Content -LiteralPath $godotFixture

        # Function scoped to this test file so even machines with the SDK installed
        # cannot accidentally compile while exercising error conditions.
        function dotnet {
            $global:IwNativeLauncherTest.Commands.Add(@('dotnet') + $args)
            $global:LASTEXITCODE = $global:IwNativeLauncherTest.BuildExit
        }
    }

    BeforeEach {
        $previousLocation = (Get-Location).Path
        $previousExitCode = $global:LASTEXITCODE
        $global:IwNativeLauncherTest = @{
            Commands = [System.Collections.Generic.List[object]]::new()
            LogDirectories = [System.Collections.Generic.HashSet[string]]::new()
            Version = '4.8.stable.mono.official.fixture'
            ImportExit = 0
            BuildExit = 0
            LaunchExit = 0
            ExportExit = 0
            CompleteExport = $true
            MissingMarker = ''
            FailedMode = ''
        }
    }

    AfterEach {
        foreach ($directory in $global:IwNativeLauncherTest.LogDirectories) {
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
        Remove-Variable -Name IwNativeLauncherTest -Scope Global
        $global:LASTEXITCODE = $previousExitCode
        Set-Location -LiteralPath $previousLocation
    }

    Describe 'run-godot.ps1' {
        BeforeEach {
            Mock Get-Command { [pscustomobject]@{ Name = 'dotnet' } } -ParameterFilter { $Name -eq 'dotnet' }
            Mock Get-Command { [pscustomobject]@{ Source = $godotFixture } } -ParameterFilter { $Name -contains 'godot-mono' }
        }

        It 'detects Godot and imports and builds before launching the graphical project' {
            & $runGodot -Godot ''
            $commands = $global:IwNativeLauncherTest.Commands
            $commands.Count | Should -Be 4
            ($commands[0] -join '|') | Should -Be '--version'
            ($commands[1] -join '|') | Should -Be "--headless|--editor|--import|--path|$project"
            ($commands[2] -join '|') | Should -Be "dotnet|build|$(Join-Path $project 'InfiniteWay.csproj')|--nologo|-m:1|-nr:false|--disable-build-servers"
            ($commands[3] -join '|') | Should -Be "--path|$project"
            (Get-Location).Path | Should -Be $previousLocation
        }

        It 'uses the native desktop smoke scene for -Verify instead of a graphical launch' {
            & $runGodot -Godot $godotFixture -Verify
            ($global:IwNativeLauncherTest.Commands[-1] -join '|') | Should -Be "--headless|--path|$project|--quit-after|600|--|--desktop-flow-smoke"
        }

        It 'stops early when Godot cannot be found' {
            Mock Get-Command {} -ParameterFilter { $Name -contains 'godot-mono' }
            { & $runGodot -Godot '' } | Should -Throw '*Godot .NET introuvable*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 0
        }

        It 'stops early when the .NET SDK cannot be found' {
            Mock Get-Command {} -ParameterFilter { $Name -eq 'dotnet' }
            { & $runGodot -Godot $godotFixture } | Should -Throw '*SDK .NET introuvable*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 0
        }

        It 'refuses a Godot build without Mono' {
            $global:IwNativeLauncherTest.Version = '4.8.stable.official.fixture'
            { & $runGodot -Godot $godotFixture } | Should -Throw '*pas la version standard*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 1
        }

        It 'does not try to build after an import failure' {
            $global:IwNativeLauncherTest.ImportExit = 5
            { & $runGodot -Godot $godotFixture } | Should -Throw '*import des ressources*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 2
            (Get-Location).Path | Should -Be $previousLocation
        }

        It 'does not launch after a C# build failure' {
            $global:IwNativeLauncherTest.BuildExit = 6
            { & $runGodot -Godot $godotFixture } | Should -Throw '*compilation C#*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 3
            (Get-Location).Path | Should -Be $previousLocation
        }

        It 'reports the exit code of a failed graphical launch' {
            $global:IwNativeLauncherTest.LaunchExit = 8
            { & $runGodot -Godot $godotFixture } | Should -Throw '*code 8*'
            (Get-Location).Path | Should -Be $previousLocation
        }
    }

    Describe 'start-game.ps1' {
        It 'rejects non-Windows systems without attempting a fallback' -Skip:$IsWindows {
            { & $startGame -GameDirectory $TestDrive } | Should -Throw '*uniquement le jeu Windows x64*'
        }

        Context 'on Windows' -Skip:(-not $IsWindows) {
            BeforeEach {
                $bundle = Join-Path $TestDrive 'Windows bundle with spaces'
                $runtime = Join-Path $bundle 'data_InfiniteWay_windows_x86_64'
                [void][IO.Directory]::CreateDirectory($runtime)
                foreach ($path in @('InfiniteWay.exe', 'InfiniteWay.pck', 'data_InfiniteWay_windows_x86_64/InfiniteWay.dll', 'data_InfiniteWay_windows_x86_64/coreclr.dll')) {
                    [IO.File]::WriteAllText((Join-Path $bundle $path), 'Windows bundle fixture')
                }
                Mock Start-Process {}
            }

            It 'launches the extracted executable with its bundle directory as working directory' {
                & $startGame -GameDirectory $bundle
                Should -Invoke Start-Process -Exactly -Times 1 -ParameterFilter {
                    $FilePath -eq (Join-Path $bundle 'InfiniteWay.exe') -and $WorkingDirectory -eq $bundle
                }
            }

            It 'does not launch when the extraction directory is absent' {
                { & $startGame -GameDirectory (Join-Path $TestDrive 'not extracted') } | Should -Throw '*doit etre extrait*'
                Should -Invoke Start-Process -Exactly -Times 0
            }

            It 'does not launch when <file> is absent' -ForEach @(
                @{ file = 'InfiniteWay.exe' }
                @{ file = 'InfiniteWay.pck' }
                @{ file = 'data_InfiniteWay_windows_x86_64/InfiniteWay.dll' }
                @{ file = 'data_InfiniteWay_windows_x86_64/coreclr.dll' }
            ) {
                Remove-Item -LiteralPath (Join-Path $bundle $file)
                $name = [IO.Path]::GetFileName($file)
                { & $startGame -GameDirectory $bundle } | Should -Throw "*$name manque*"
                Should -Invoke Start-Process -Exactly -Times 0
            }
        }
    }

    Describe 'verify-native.ps1' {
        It 'runs all native smoke scenarios, in order, and does not export by default' {
            & $verifyNative -Godot $godotFixture
            $commands = $global:IwNativeLauncherTest.Commands
            $commands.Count | Should -Be 45
            ($commands[0] -join '|') | Should -Be "--headless|--editor|--import|--path|$project"
            ($commands[1] -join '|') | Should -Be 'dotnet|build|InfiniteWay.csproj|-m:1'
            ($commands[2..44].ForEach({ $_[-1] }) -join '|') | Should -Be '--experience-smoke|--library-quest-smoke|--ghost-quest-smoke|--title-smoke|--camp-smoke|--prologue-smoke|--desktop-flow-smoke|--world-clock-smoke|--annex-flow-smoke|--annex-bestiary-smoke|--passage-visual-smoke|--decommission-palais-smoke|--clearing-intro-smoke|--developer|--training-smoke|--lentilles-smoke|--folie-smoke|--folie-flow-smoke|--folie-encounter-flow-smoke|--grotte-smoke|--grotte-story-smoke|--grotte-aftermath-smoke|--grotte-flow-smoke|--faille-smoke|--faille-story-smoke|--faille-flow-smoke|--noooluth-smoke|--noooluth-regional-smoke|--noooluth-basin-smoke|--noooluth-ecology-smoke|--noooluth-traversals-smoke|--noooluth-rest-smoke|--noooluth-story-gates-smoke|--noooluth-hotel-smoke|--noooluth-city-arrival-smoke|--noooluth-town-smoke|--noooluth-market-archive-smoke|--noooluth-lab-smoke|--mina-dream-smoke|--noooluth-resume-smoke|--noooluth-cartography-smoke|--noooluth-quest-smoke|--native-campaign-smoke'
            (Get-Location).Path | Should -Be $previousLocation
        }

        It 'passes special smoke arguments and the market archive scene at the correct command boundary' {
            & $verifyNative -Godot $godotFixture
            $commands = $global:IwNativeLauncherTest.Commands
            foreach ($mode in @('--noooluth-city-arrival-smoke','--noooluth-town-smoke','--mina-dream-smoke')) {
                $command = $commands | Where-Object { $_[-1] -eq $mode } | ForEach-Object { ,$_ }
                $separator = [array]::IndexOf($command, '--')
                ($command[($separator + 1)..($command.Count - 1)] -join '|') | Should -Be "--noooluth-preview|$mode"
            }
            $command = $commands | Where-Object { $_[-1] -eq '--developer' } | ForEach-Object { ,$_ }
            $separator = [array]::IndexOf($command, '--')
            ($command[($separator + 1)..($command.Count - 1)] -join '|') | Should -Be '--clearing-intro-smoke|--developer'
            $command = $commands | Where-Object { $_[-1] -eq '--noooluth-market-archive-smoke' } | ForEach-Object { ,$_ }
            $separator = [array]::IndexOf($command, '--')
            $command[$separator - 1] | Should -Be 'res://NoOoluthMarketArchiveRegression.tscn'
            ($command[($separator + 1)..($command.Count - 1)] -join '|') | Should -Be '--noooluth-market-archive-smoke'
        }

        It 'requires <marker> in the corresponding <mode> smoke log' -ForEach @(
            @{ marker = 'JOURNEY_XP_OK'; mode = 'experience-smoke' }
            @{ marker = 'PROLOGUE_STARTER_GEAR_OK'; mode = 'experience-smoke' }
            @{ marker = 'PALACE_DECOMMISSION_NATIVE_OK'; mode = 'decommission-palais-smoke' }
            @{ marker = 'CAMPAIGN_PORTRAIT_CONTRACT_OK'; mode = 'training-smoke' }
            @{ marker = 'QUEST_REGISTER_NATIVE_UI_OK'; mode = 'noooluth-quest-smoke' }
            @{ marker = 'TEMPLE_EXPLORATION_QUEST_OK'; mode = 'experience-smoke' }
            @{ marker = 'TEMPLE_LIBRARY_QUEST_OK'; mode = 'experience-smoke' }
            @{ marker = 'CAMP_TEMPLE_QUEST_REWARDS_OK'; mode = 'experience-smoke' }
            @{ marker = 'TEMPLE_LIBRARY_NATIVE_OK'; mode = 'library-quest-smoke' }
            @{ marker = 'EMPEROR_GHOST_QUEST_OK'; mode = 'ghost-quest-smoke' }
            @{ marker = 'MINA_BEAR_PAINT_OK'; mode = 'training-smoke' }
            @{ marker = 'NOOOLUTH_HORIZON_OK'; mode = 'faille-flow-smoke' }
            @{ marker = 'NOOOLUTH_BELVEDERE_OK crags-2'; mode = 'noooluth-smoke' }
            @{ marker = 'NOOOLUTH_BASIN_SIX_STATES_OK'; mode = 'noooluth-basin-smoke' }
            @{ marker = 'NOOOLUTH_ECOLOGY_SCENE_OK'; mode = 'noooluth-ecology-smoke' }
            @{ marker = 'NOOOLUTH_TWELVE_TRAVERSALS_OK'; mode = 'noooluth-traversals-smoke' }
            @{ marker = 'NOOOLUTH_REST_UI_OK'; mode = 'noooluth-rest-smoke' }
            @{ marker = 'NOOOLUTH_STORY_BARRIERS_SCENE_OK'; mode = 'noooluth-story-gates-smoke' }
            @{ marker = 'NOOOLUTH_HOTEL_SLEEP_OK'; mode = 'noooluth-hotel-smoke' }
            @{ marker = 'NOOOLUTH_CITY_DREAM_CONTINUOUS_OK'; mode = 'noooluth-city-arrival-smoke' }
            @{ marker = 'NOOOLUTH_EQUIPMENT_UI_OK'; mode = 'noooluth-town-smoke' }
            @{ marker = 'NOOOLUTH_MARKET_ARCHIVE_OK upper-landing'; mode = 'noooluth-market-archive-smoke' }
            @{ marker = 'NOOOLUTH_LAB_ARCHIVE_OK'; mode = 'noooluth-lab-smoke' }
            @{ marker = 'MINA_DREAM_COMBAT_OK'; mode = 'mina-dream-smoke' }
        ) {
            $global:IwNativeLauncherTest.MissingMarker = $marker
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*$mode did not produce '$marker'*"
        }

        It 'does not compile after import fails' {
            $global:IwNativeLauncherTest.ImportExit = 5
            { & $verifyNative -Godot $godotFixture } | Should -Throw '*Godot import failed*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 1
        }

        It 'does not run any smoke scenario after compilation fails' {
            $global:IwNativeLauncherTest.BuildExit = 6
            { & $verifyNative -Godot $godotFixture } | Should -Throw '*.NET build failed*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 2
        }

        It 'reports a failed smoke process before checking markers' {
            $global:IwNativeLauncherTest.FailedMode = '--camp-smoke'
            { & $verifyNative -Godot $godotFixture } | Should -Throw '*camp-smoke exit 7*'
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 7
        }

        It 'rejects logs missing a required marker even when the process succeeds' {
            $global:IwNativeLauncherTest.MissingMarker = 'PROLOGUE_SAVE_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*title-smoke did not produce 'PROLOGUE_SAVE_OK'*"
            $global:IwNativeLauncherTest.Commands.Count | Should -Be 6
        }

        It 'rejects a build without the unique-combat confirmation' {
            $global:IwNativeLauncherTest.MissingMarker = 'SINGLE_BATTLE_SYSTEM_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*clearing-intro-smoke did not produce 'SINGLE_BATTLE_SYSTEM_OK'*"
        }

        It 'rejects a forest build without a complete continuous traversal' {
            $global:IwNativeLauncherTest.MissingMarker = 'NOOOLUTH_CONTINUOUS_WORLD_OK : 33 lieux / 34 plaques jouables, 38 raccords'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*noooluth-smoke did not produce 'NOOOLUTH_CONTINUOUS_WORLD_OK : 33 lieux / 34 plaques jouables, 38 raccords'*"
        }

        It 'rejects a prologue build without continuity into Act II' {
            $global:IwNativeLauncherTest.MissingMarker = 'PROLOGUE_END_CONTINUATION_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*faille-flow-smoke did not produce 'PROLOGUE_END_CONTINUATION_OK'*"
        }

        It 'ships exactly one SideBattle scene and no redundant clearing combat scene' {
            $scenes = Get-ChildItem -LiteralPath $project -Filter '*.tscn' -File | Where-Object {
                Select-String -LiteralPath $_.FullName -Pattern 'res://(SideBattle\.cs|SideBattle\.tscn)' -Quiet
            }
            @($scenes).Count | Should -Be 1
            $scenes.Name | Should -Be 'SideBattle.tscn'
            (Join-Path $project 'ClearingEncounter.tscn') | Should -Not -Exist
        }

        It 'requires the clearing encounter to finish after the cinematic signal' {
            $global:IwNativeLauncherTest.MissingMarker = 'CLEARING_DUEL_OK scene=SideBattle'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*clearing-intro-smoke did not produce 'CLEARING_DUEL_OK scene=SideBattle'*"
        }

        It 'requires the actual western camp arrival in the default story route' {
            $global:IwNativeLauncherTest.MissingMarker = 'CAMP_WEST_ARRIVAL_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*desktop-flow-smoke did not produce 'CAMP_WEST_ARRIVAL_OK'*"
        }

        It 'requires the newcomer to finish the objectives and notifications tutorial' {
            $global:IwNativeLauncherTest.MissingMarker = 'CAMP_ARRIVAL_TUTORIAL_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*desktop-flow-smoke did not produce 'CAMP_ARRIVAL_TUTORIAL_OK'*"
        }

        It 'requires pickups to be unique and usable through the native inventory' {
            $global:IwNativeLauncherTest.MissingMarker = 'CAMP_PICKUPS_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*camp-smoke did not produce 'CAMP_PICKUPS_OK'*"
        }

        It 'requires the campaign reward to be selected through the native interface' {
            $global:IwNativeLauncherTest.MissingMarker = 'NATIVE_CAMPAIGN_UI_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*native-campaign-smoke did not produce 'NATIVE_CAMPAIGN_UI_OK'*"
        }

        It 'requires the native campaign retry and idempotent rewards proof' {
            $global:IwNativeLauncherTest.MissingMarker = 'SIDE_BATTLE_RETRY_OK'
            { & $verifyNative -Godot $godotFixture } | Should -Throw "*native-campaign-smoke did not produce 'SIDE_BATTLE_RETRY_OK'*"
        }

        It 'accepts a complete Windows export using the Windows Desktop preset' {
            $export = Join-Path $TestDrive 'complete export'
            & $verifyNative -Godot $godotFixture -ExportWindows -OutputDirectory $export
            $exe = Join-Path $export 'InfiniteWay.exe'
            ($global:IwNativeLauncherTest.Commands[-1] -join '|') | Should -Be "--headless|--path|$project|--export-release|Windows Desktop|$exe"
            (Join-Path $export 'InfiniteWay.pck') | Should -Exist
            (Join-Path $export 'data_InfiniteWay_windows_x86_64/coreclr.dll') | Should -Exist
        }

        It 'fails when the exporter exits unsuccessfully' {
            $global:IwNativeLauncherTest.ExportExit = 9
            $export = Join-Path $TestDrive 'failed export'
            { & $verifyNative -Godot $godotFixture -ExportWindows -OutputDirectory $export } | Should -Throw '*Windows export failed*'
            (Join-Path $export 'InfiniteWay.exe') | Should -Not -Exist
        }

        It 'fails when the exporter claims success but omits the .NET runtime' {
            $global:IwNativeLauncherTest.CompleteExport = $false
            $export = Join-Path $TestDrive 'incomplete export'
            { & $verifyNative -Godot $godotFixture -ExportWindows -OutputDirectory $export } | Should -Throw '*Missing *coreclr.dll*'
            (Join-Path $export 'InfiniteWay.exe') | Should -Exist
        }

    }
}
