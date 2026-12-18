# Windows version of Tools/import_audio.sh.
# Copy audio downloaded from maou.audio / soundeffect-lab.info into the game's (git-ignored)
# audio folder, renaming each file to the name the game expects.
#
# Usage (PowerShell):  powershell -ExecutionPolicy Bypass -File Tools\import_audio.ps1 [download folder]
# Default download folder: %USERPROFILE%\Downloads

param([string]$Src = (Join-Path $env:USERPROFILE 'Downloads'))

$Dst = Join-Path (Split-Path $PSScriptRoot -Parent) 'Assets\ThirdParty\Resources\Audio'
New-Item -ItemType Directory -Force -Path $Dst | Out-Null

# game name = original file name on the site
$Map = [ordered]@{
    'bgm_menu.ogg'          = 'maou_loop_bgm_acoustic50.ogg'
    'bgm_game.ogg'          = 'maou_loop_bgm_8bit29.ogg'
    'bgm_hurry.ogg'         = 'maou_loop_bgm_fantasy15.ogg'
    'sfx_pickup.mp3'        = 'washing-machine-laundry-takeout1.mp3'
    'sfx_putdown.mp3'       = 'washing-machine-laundry-put1.mp3'
    'sfx_machine_start.mp3' = 'washing-machine-switch1.mp3'
    'sfx_machine_done.mp3'  = 'washing-machine-operation-completed1.mp3'
    'sfx_scrub.mp3'         = 'bath-wash1.mp3'
    'sfx_iron.mp3'          = 'train-steam1.mp3'
    'sfx_stain.mp3'         = 'sprinkle-water1.mp3'
    'sfx_fold.mp3'          = 'laundry-spread1.mp3'
    'sfx_order.mp3'         = 'doorchime1.mp3'
    'sfx_deliver.mp3'       = 'clearing1.mp3'
    'sfx_ruined.mp3'        = 'incorrect1.mp3'
    'sfx_kid.mp3'           = 'thief-boy-guard1.mp3'
    'sfx_kit.mp3'           = 'item-get1.mp3'
    'sfx_upgrade.mp3'       = 'levelup1.mp3'
    'sfx_click.mp3'         = 'decision31.mp3'
    'sfx_timeup.mp3'        = 'gong-played2.mp3'
}

$found = 0; $missing = 0
foreach ($name in $Map.Keys) {
    $orig = $Map[$name]
    $from = Join-Path $Src $orig
    if (Test-Path -LiteralPath $from) {
        Copy-Item -LiteralPath $from -Destination (Join-Path $Dst $name) -Force
        Write-Host ("OK       {0}  <-  {1}" -f $name, $orig); $found++
    } else {
        Write-Host ("MISSING  {0}  (download {1})" -f $name, $orig); $missing++
    }
}
Write-Host "Copied $found file(s), $missing missing. Folder: $Dst"
