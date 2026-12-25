param(
    [string]$Godot = 'godot',
    [switch]$ExportWindows,
    [string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'release')
)
$ErrorActionPreference = 'Stop'
# Report native exit codes using the stage-specific diagnostics below.
$PSNativeCommandUseErrorActionPreference = $false
$project = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('iw-native-check-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $logDir | Out-Null
Push-Location $project
try {
    & $Godot --headless --editor --import --path $project
    if ($LASTEXITCODE -ne 0) { throw 'Godot import failed' }
    & dotnet build InfiniteWay.csproj '-m:1'
    if ($LASTEXITCODE -ne 0) { throw '.NET build failed' }

    function Assert-GameSmoke($Mode, $Expected, [string[]]$GameArgs = @()) {
        $log = Join-Path $logDir "$Mode.log"
        $commandArguments = @('--headless', '--path', $project, '--quit-after', '600', '--log-file', $log, '--', "--$Mode")
        if ($GameArgs.Count -gt 0) { $commandArguments = $commandArguments[0..7] + $GameArgs }
        & $Godot @commandArguments
        if ($LASTEXITCODE -ne 0) { throw "$Mode exit $LASTEXITCODE. See $log" }
        foreach ($marker in $Expected) {
            if (-not (Test-Path -LiteralPath $log) -or -not (Select-String -Quiet -LiteralPath $log -SimpleMatch $marker)) {
                throw "$Mode did not produce '$marker'. See $log"
            }
        }
    }
    Assert-GameSmoke 'title-smoke' @('TITLE_SMOKE_OK','EXPLORATION_SOUND_BANK_OK','EXPLORATION_SOUND_RUNTIME_OK','PROLOGUE_SAVE_OK','FERN_SAVE_COMPAT_OK','CORRIDOR_SAVE_OK','PROLOGUE_NO_VIDEO_ASSETS_OK','PROLOGUE_LIVE_OK title')
    Assert-GameSmoke 'camp-smoke' @('EXPLORATION_HUD_OK','EXPLORATION_CHARSETS_OK','CAMP_RESIDENT_CHARSETS_OK','CAMP_PICKUPS_OK','PROLOGUE_INVENTORY_UI_OK','CAMP_CONVERSATION_STAGE_OK hizumi','CAMP_CONVERSATION_STAGE_OK siblings','CAMP_PARTY_RECRUITED_OK','CAMP_BASILE_REPORT_OK','CAMP_SMOKE_OK','RUN_CHECKPOINT_OK')
    Assert-GameSmoke 'prologue-smoke' @('EXPLORATION_HUD_OK','EXPLORATION_CHARSETS_OK','CAMP_RESIDENT_CHARSETS_OK','CAMP_PICKUPS_OK','PROLOGUE_INVENTORY_UI_OK','CAMP_CONVERSATION_STAGE_OK hizumi','CAMP_CONVERSATION_STAGE_OK siblings','CAMP_PARTY_RECRUITED_OK','CAMP_BASILE_REPORT_OK','CAMP_SMOKE_OK','EXPLORATION_ARTS_CATEGORY_OK','TEMPLE_LAYERS_OK','NATIVE_DIALOGUE_LAYOUT_OK','PRIESTESS_EVENT_OK','DISCOVERIES_JOURNAL_OK','DISCOVERIES_TUTORIAL_OK','TEMPLE_CONTEXTUAL_PASSAGE_OK','TEMPLE_HEARTH_OK','COMPANION_NOTES_OK','TEMPLE_ARRIVAL_CAMERA_OK','TEMPLE_HIDDEN_FINDS_OK','TEMPLE_SMOKE_OK','TEMPLE_GALLERY_ARCH_OK','TEMPLE_GALLERY_ARCH_DEPTH_OK','TEMPLE_GALLERY_PAINTING_OK','TEMPLE_GALLERY_OK','TEMPLE_GALLERY_ENTRY_OK','PROLOGUE_LIVE_OK gallery')
    Assert-GameSmoke 'desktop-flow-smoke' @('EXPLORATION_HUD_OK','PROLOGUE_NO_VIDEO_ASSETS_OK','PROLOGUE_LIVE_OK title','PROLOGUE_LIVE_OK clearing','PROLOGUE_LIVE_OK duel','PROLOGUE_LIVE_OK return','PROLOGUE_LIVE_OK camp','CLEARING_MOVEMENT_LESSON_OK','CLEARING_FREE_RETURN_OK','CAMP_WEST_ARRIVAL_OK','CAMP_ARRIVAL_CAMERA_OK','CAMP_ARRIVAL_TUTORIAL_OK','CAMP_ALEX_PENCIL_OK','EXPLORATION_CHARSETS_OK','CAMP_RESIDENT_CHARSETS_OK','CAMP_PICKUPS_OK','PROLOGUE_INVENTORY_UI_OK','CAMP_CONVERSATION_STAGE_OK hizumi','CAMP_CONVERSATION_STAGE_OK siblings','CAMP_PARTY_RECRUITED_OK','CAMP_BASILE_REPORT_OK','CAMP_SMOKE_OK','EXPLORATION_ARTS_CATEGORY_OK','TEMPLE_LAYERS_OK','NATIVE_DIALOGUE_LAYOUT_OK','PRIESTESS_EVENT_OK','DISCOVERIES_JOURNAL_OK','DISCOVERIES_TUTORIAL_OK','TEMPLE_CONTEXTUAL_PASSAGE_OK','TEMPLE_HEARTH_OK','COMPANION_NOTES_OK','TEMPLE_ARRIVAL_CAMERA_OK','TEMPLE_HIDDEN_FINDS_OK','TEMPLE_SMOKE_OK','TEMPLE_GALLERY_ARCH_OK','TEMPLE_GALLERY_ARCH_DEPTH_OK','TEMPLE_GALLERY_PAINTING_OK','TEMPLE_GALLERY_OK','TEMPLE_GALLERY_ENTRY_OK','PROLOGUE_LIVE_OK gallery','PROLOGUE_INVENTORY_CARRY_OK','DESKTOP_FLOW_OK','TEMPLE_GALLERY_RESUME_OK','LENTILLES_BACKTRACK_OK','TEMPLE_GALLERY_RETURN_OK','CLEARING_RELAUNCH_OK','PROLOGUE_BACKTRACK_OK')
    Assert-GameSmoke 'palace-smoke' @('PALACE_GEOMETRY_OK')
    Assert-GameSmoke 'clearing-intro-smoke' @('EXPLORATION_HUD_OK','PROLOGUE_LIVE_OK clearing','PROLOGUE_LIVE_OK duel','PROLOGUE_LIVE_OK return','PROLOGUE_LIVE_OK camp','EXPLORATION_CHARSETS_OK','CLEARING_INTRO_SMOKE_OK','BATTLE_METER_ACCESS_OK player ready','BATTLE_METER_ACCESS_OK player verdict','BATTLE_DEPTH_CLEARING_OK','SIDE_BATTLE_REPLAY_OK','BATTLE_ART_SEAL_OK','SINGLE_BATTLE_SYSTEM_OK','SIDE_BATTLE_CHARSETS_OK','SIDE_BATTLE_TARGET_HALO_OK','CLEARING_TUTORIAL_OK','CLEARING_POINTER_TARGET_OK','SIDE_BATTLE_TARGET_LAYOUT_OK','CLEARING_GUARD_ITEM_INSPECTION_OK','NATIVE_DOSSIER_ATLAS_OK','CLEARING_DOSSIER_EXPLANATIONS_OK','PERCE_NUIT_DAMAGE_HEAL_OK','PERCE_NUIT_PAINT_OK','CLEARING_RANK_RANGE_VICTORY_OK','CLEARING_DUEL_OK scene=SideBattle','CLEARING_MOVEMENT_LESSON_OK','CLEARING_FREE_RETURN_OK','CAMP_WEST_ARRIVAL_OK','CAMP_ARRIVAL_CAMERA_OK','CAMP_ARRIVAL_TUTORIAL_OK','CLEARING_RETURN_OK')
    Assert-GameSmoke 'clearing-intro-smoke-developer' @('BATTLE_METER_ACCESS_OK developer ready','BATTLE_METER_ACCESS_OK developer verdict','CLEARING_RETURN_OK') @('--clearing-intro-smoke','--developer')
    Assert-GameSmoke 'training-smoke' @('SIDE_BATTLE_PROJECTION_OK','SIDE_BATTLE_UNDERGROUND_FLOOR_OK','SIDE_BATTLE_REPLAY_OK','SIDE_BATTLE_TIMING_OK','COMBAT_PRESENTATION_PACING_OK','SIDE_BATTLE_CAMERA_OK','BATTLE_DEPTH_PROTOTYPE_OK','BASIC_DEFENSE_CRITICAL_OK','HEAL_PERIODIC_CRITICAL_OK','BATTLE_ART_SEAL_OK','SINGLE_BATTLE_SYSTEM_OK','SIDE_BATTLE_CHARSETS_OK','SIDE_BATTLE_TARGET_HALO_OK','SIDE_BATTLE_ATLAS_OK','PERCE_NUIT_PAINT_OK','HIMLIT_SCRIPT_REPLAY_OK','HIMLIT_DIALOGUE_GATE_OK','SIDE_BATTLE_RETRY_OK','NATIVE_DOSSIER_BRANCH_ATLAS_OK','COMBAT_ARTS_CATEGORY_OK','COMBAT_ARTS_EFFECTS_OK','PROLOGUE_ENEMIES_OK','GIANT_SALAMANDER_OK','SALAMANDER_BREATH_PAINT_OK','FOLIE_BATTLE_TRANSACTION_OK','FOLIE_FINDS_COMBAT_OK','GROTTO_BATTLE_TRANSACTION_OK','PRIESTESS_BLESSING_COMBAT_OK','ENGRAVED_STONES_OK','GREEN_STONE_OK','INFINITE_WAY_TRAINING_SMOKE_OK')

    Assert-GameSmoke 'lentilles-smoke' @('PROLOGUE_LIVE_OK lentilles','TEMPLE_LENTILLES_OK','LENTILLES_DEPTH_LANTERN_OK','LENTILLES_ARRIVAL_SEALS_OK','EXPLORATION_ART_MANA_OK','LENTILLES_ARTS_LESSON_OK','LENTILLES_PUZZLE_OK','EXPLORATION_QUICK_ARTS_OK')
    Assert-GameSmoke 'folie-smoke' @('PROLOGUE_LIVE_OK folie','TEMPLE_FOLIE_OK','FOLIE_ENCOUNTER_METER_OK','FOLIE_ROOM_FINDS_OK','FOLIE_PASSAGE_MARKERS_OK')
    Assert-GameSmoke 'folie-flow-smoke' @('LENTILLES_STAIR_BOTTOM_OK','FOLIE_FIRST_ENTRY_OK','FOLIE_LENTILLES_RETURN_OK','TEMPLE_FOLIE_FLOW_OK')
    Assert-GameSmoke 'folie-encounter-flow-smoke' @('LENTILLES_STAIR_BOTTOM_OK','FOLIE_REAL_MOVEMENT_ENCOUNTER_OK','BATTLE_DEPTH_STAGE_OK : Folie C','FOLIE_BATTLE_FLOW_VICTORY_OK','TEMPLE_FOLIE_ENCOUNTER_FLOW_OK')
    Assert-GameSmoke 'grotte-smoke' @('GROTTO_SCENERY_OK','GROTTO_PREVIEW_OK','GROTTO_ANOMALY_VISUAL_OK')
    Assert-GameSmoke 'grotte-story-smoke' @('GROTTO_STORY_OK')
    Assert-GameSmoke 'grotte-aftermath-smoke' @('GROTTO_AFTERMATH_OK')
    Assert-GameSmoke 'grotte-flow-smoke' @('GROTTO_FOLIE_EXIT_OK','GROTTO_PLANT_FIRST_OK','BATTLE_DEPTH_STAGE_OK : Grotte C','GROTTO_BATTLE_FLOW_VICTORY_OK','GROTTO_AFTERMATH_OK','GROTTO_RUNES_AFTER_BATTLE_OK','GROTTO_AFTERMATH_REENTRY_OK','GROTTO_FLOW_OK')
    Assert-GameSmoke 'faille-smoke' @('FERN_WALK_OK')
    Assert-GameSmoke 'faille-story-smoke' @('FERN_STORY_OK')
    Assert-GameSmoke 'faille-flow-smoke' @('FERN_STORY_OK','FERN_OBSERVATIONS_OK','FERN_LOOT_OK','FERN_WALK_OK','CORRIDOR_WALK_OK','CORRIDOR_FLOW_OK','FERN_FLOW_OK')
    Assert-GameSmoke 'native-campaign-smoke' @('NATIVE_CAMPAIGN_SMOKE_OK','NATIVE_CAMPAIGN_UI_OK')

    if ($ExportWindows) {
        $build = $OutputDirectory
        New-Item -ItemType Directory -Path $build -Force | Out-Null
        $exe = Join-Path $build 'InfiniteWay.exe'
        & $Godot --headless --path $project --export-release 'Windows Desktop' $exe
        if ($LASTEXITCODE -ne 0) { throw 'Windows export failed' }
        foreach ($path in @($exe,(Join-Path $build 'InfiniteWay.pck'),(Join-Path $build 'data_InfiniteWay_windows_x86_64/InfiniteWay.dll'),(Join-Path $build 'data_InfiniteWay_windows_x86_64/coreclr.dll'))) {
            if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing $path" }
        }
    }
}
finally { Pop-Location }
