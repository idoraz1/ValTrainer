<#
.SYNOPSIS
  Headless self-tests for ValTrainer: the coach self-test (with the .vtr replay round trip), the locale (culture) tests, the bug report
  checks, a short smoke test of the drills with the simulated player (also with picked guns, --gun), the 3D Rewind sidecar check of those runs and the Rewind insights
  check (flawed simulated players must show their own problem moments).
.DESCRIPTION
  Runs the same checks as CI (.github/workflows/ci.yml). Every run uses --dev with a throw-away --data-dir and an empty
  --valorant-dir, so your real settings, stats, telemetry and VALORANT config are never read or written; the script
  also fails if anything was written to the throw-away data folder.
  Build the C# assembly first:  dotnet build ValTrainerGodot\ValTrainer.csproj
  Exit code: the number of failed checks (0 = all passed).
.EXAMPLE
  tools\selftest.ps1
.EXAMPLE
  tools\selftest.ps1 -Godot D:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe -Modes flick,tracking
#>
param(
  # Godot .NET console executable. Default: $env:GODOT, else the editor unpacked under tools\godot\.
  [string]$Godot = $env:GODOT,
  [string]$Project = (Join-Path $PSScriptRoot "..\ValTrainerGodot"),
  # Drills for the smoke test (keys from src\Modes). Reaction Test and Sens Finder need real input and are left out.
  [string[]]$Modes = @("peek_mix", "flick", "gridshot", "spider", "tracking", "strafebots", "peek", "operator", "spray_vandal",
                       "spray_phantom", "spray_transfer", "counterstrafe", "peekduel", "siteclear", "flashmap", "deathmatch",
                       "microshot", "microshot_dense", "switch", "popup", "clutch1v3", "longtaps", "sheriff", "strafeduel", "jumppeek", "jigglepeek", "crouchpeek", "strafejump", "postplant", "retake",
                       "anchor", "sound", "flashpeek:phoenix", "recon:sova", "smokeexec:omen", "mobility:jett", "chamber:headhunter", "postplant:viper",
                       "flashpeek:hush", "mobility:hush"),
  # Smoke runs with a picked gun ("mode@Gun", dev --gun): each class of gun (shotgun, sidearm, sniper, SMG, machine gun)
  # in a drill that offers it. The run must play that gun, finish, and its telemetry and 3D Rewind header must name it.
  [string[]]$GunRuns = @("peek@Judge", "gridshot@Ghost", "operator@Outlaw", "spray_transfer@Spectre", "strafebots@Odin",
                         "flick@Classic"),
  # Extra cultures for the locale test (the invariant culture always runs).
  [string[]]$Cultures = @("de-DE", "tr-TR"),
  [switch]$SkipSmoke,
  [int]$TimeoutSec = 300,
  # Where to keep the logs. Default: a temp folder that is deleted when every check passes.
  [string]$LogDir = ""
)
$ErrorActionPreference = "Stop"

if (-not $Godot) {
  $Godot = Get-ChildItem (Join-Path $PSScriptRoot "godot") -Recurse -Filter "Godot_v*_mono_win64_console.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Godot -or -not (Test-Path $Godot)) {
  Write-Error "Godot not found. Set `$env:GODOT to Godot_v4.x-stable_mono_win64_console.exe or unpack it under tools\godot\."
}
$Project = [System.IO.Path]::GetFullPath($Project)
if (-not (Test-Path (Join-Path $Project "project.godot"))) { Write-Error "No project.godot in $Project" }

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("vt-selftest-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
$data = Join-Path $work "data"        # --data-dir: must stay empty (dev runs never write data)
$noVal = Join-Path $work "valorant"   # --valorant-dir: empty, i.e. "VALORANT not installed"
$empty = Join-Path $work "empty"      # nothing to analyse
$tel = Join-Path $work "telemetry"    # --telemetry-out of the smoke runs
$keepLogs = $LogDir -ne ""
if (-not $keepLogs) { $LogDir = Join-Path $work "logs" }
foreach ($d in @($data, $noVal, $empty, $tel, $LogDir)) { New-Item -ItemType Directory -Force $d | Out-Null }
$LogDir = (Resolve-Path $LogDir).Path

$failures = New-Object System.Collections.Generic.List[string]
$sandbox = @("--dev", "--data-dir", $data, "--valorant-dir", $noVal)

function Format-Arg([string]$a) {
  if ($a -eq "") { return '""' }
  if ($a -notmatch '[\s"]') { return $a }
  return '"' + (($a -replace '(\\*)"', '$1$1\"') -replace '(\\+)$', '$1$1') + '"'
}

# Runs Godot, waits (killing only its own process tree on timeout) and returns the exit code and combined output.
function Invoke-Godot([string]$Label, [string[]]$GodotArgs) {
  # One Godot at a time on this PC (shared with gshot.ps1 / godot-run.ps1: several Godot instances at once froze the PC).
  $slot = New-Object System.Threading.Mutex($false, "Global\ValTrainerGodotSlot")
  try { [void]$slot.WaitOne() } catch [System.Threading.AbandonedMutexException] { }
  try { return Invoke-GodotUnlocked $Label $GodotArgs }
  finally { try { $slot.ReleaseMutex() } catch { }; $slot.Dispose() }
}

function Invoke-GodotUnlocked([string]$Label, [string[]]$GodotArgs) {
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = $Godot
  $psi.Arguments = ($GodotArgs | ForEach-Object { Format-Arg $_ }) -join " "
  $psi.UseShellExecute = $false
  $psi.CreateNoWindow = $true
  $psi.RedirectStandardOutput = $true
  $psi.RedirectStandardError = $true
  $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
  $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
  $p = [System.Diagnostics.Process]::Start($psi)
  $out = $p.StandardOutput.ReadToEndAsync()
  $err = $p.StandardError.ReadToEndAsync()
  $timedOut = -not $p.WaitForExit($TimeoutSec * 1000)
  if ($timedOut) { & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null; $p.WaitForExit() }
  $p.WaitForExit()
  $text = $out.Result + $err.Result
  $log = Join-Path $LogDir (($Label -replace '[:\/*?"<>|]', '-') + ".log")   # agent drill keys contain ':'
  [System.IO.File]::WriteAllText($log, "> $($psi.FileName) $($psi.Arguments)`r`n`r`n$text", (New-Object System.Text.UTF8Encoding $false))
  return [pscustomobject]@{ Code = $(if ($timedOut) { -1 } else { $p.ExitCode }); Text = $text; Log = $log; TimedOut = $timedOut }
}

function Report([string]$Name, [bool]$Ok, [string]$Why, $Run) {
  if ($Ok) { Write-Host "[PASS] $Name"; return }
  Write-Host "[FAIL] $Name - $Why"
  if ($Run) {
    Write-Host "       log: $($Run.Log)"
    ($Run.Text -split "`r?`n" | Select-Object -Last 30) | ForEach-Object { Write-Host "       | $_" }
  }
  $script:failures.Add($Name)
}

function Get-Exceptions([string]$Text) {
  return @($Text -split "`r?`n" | Where-Object { $_ -match 'Exception|Unhandled|SCRIPT ERROR' })
}

Write-Host "Godot:   $Godot"
Write-Host "Project: $Project"
Write-Host "Work:    $work"
Write-Host ""

# ---- 1. Coach self-test: synthetic cases for the coach's rules and the sens advice guardrails ----
$r = Invoke-Godot "coach-selftest" (@("--headless", "--path", $Project, "--") + $sandbox + @("--coach-analyze", $empty, "--coach-selftest"))
$lines = $r.Text -split "`r?`n"
$pass = @($lines | Where-Object { $_ -match '^\s+PASS ' }).Count
$fail = @($lines | Where-Object { $_ -match '^\s+FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($r.Text -notmatch '##### SELF-TEST') { "no SELF-TEST output" } `
       elseif ($fail.Count -gt 0) { "$($fail.Count) case(s) failed: " + ($fail -join "; ").Trim() } elseif ($pass -lt 1) { "no PASS lines" } else { "" }
Report "coach self-test ($pass cases)" ($why -eq "") $why $r

# ---- 2. Locale tests: parsers and number formatting in the invariant culture and comma-decimal cultures ----
foreach ($c in @("") + $Cultures) {
  $cArgs = if ($c) { @("--culture", $c) } else { @() }
  $name = if ($c) { $c } else { "invariant" }
  $r = Invoke-Godot "culture-$name" (@("--headless", "--path", $Project, "--") + $sandbox + $cArgs + @("--culture-test"))
  $res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[culture-test\] RESULT:' } | Select-Object -Last 1)
  $why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res)" } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
  Report "culture test: $name" ($why -eq "") $why $r
}

# ---- 2b. Playlist share codes: round trips, damaged and newer codes, typos, code length ----
$r = Invoke-Godot "playlist-test" (@("--headless", "--path", $Project, "--") + $sandbox + @("--playlist-test"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[playlist-test\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[playlist-test\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
Report "playlist code test" ($why -eq "") $why $r

# ---- 3. Bug report: redaction, JSON shape and size limits; then a dry run from the panel (dev runs never send) ----
$r = Invoke-Godot "bugreport-test" (@("--headless", "--path", $Project, "--") + $sandbox + @("--bugreport-test"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[bugreport-test\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[bugreport-test\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
Report "bug report test" ($why -eq "") $why $r
$r = Invoke-Godot "bugreport-dryrun" (@("--headless", "--fixed-fps", "120", "--quit-after", "600", "--path", $Project, "--") + $sandbox +
                                      @("--screen", "bugreport", "--bugreport-demo", "--bugreport-answer", "send"))
$lines = $r.Text -split "`r?`n"
$at = [array]::FindIndex($lines, [Predicate[string]]{ param($l) $l -match '\[bug-report\] dev dry run, not sent' })
$body = if ($at -ge 0 -and $at + 1 -lt $lines.Count) { try { $lines[$at + 1] | ConvertFrom-Json } catch { $null } } else { $null }
$ex = Get-Exceptions $r.Text
$why = if ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif ($at -lt 0) { "no dry-run output" } `
       elseif ($null -eq $body -or $body.schema -ne 1 -or -not $body.report.title -or $null -eq $body.app.ram_gb) { "the printed JSON doesn't match the contract" } else { "" }
Report "bug report dry run (nothing sent)" ($why -eq "") $why $r

# ---- 3a. Guns: every gun's fire rate, spin-up, bursts, pellets, alt fire, reloads and scope rules vs its WeaponDef ----
$r = Invoke-Godot "weapon-check" (@("--headless", "--fixed-fps", "60", "--path", $Project, "--") + $sandbox + @("--weapon-check"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[weapon-check\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[weapon-check\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
$detail = if ($res -match '\((.+)\)') { " ($($Matches[1]))" } else { "" }
Report "weapon check$detail" ($why -eq "") $why $r

# ---- 3a2. Shooting through walls: the material, thickness and damage rules, and thousands of shots on every map ----
$r = Invoke-Godot "wallbang-check" (@("--headless", "--path", $Project, "--") + $sandbox + @("--wallbang-check"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[wallbang-check\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[wallbang-check\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
$detail = if ($res -match '\((.+)\)') { " ($($Matches[1]))" } else { "" }
Report "wallbang check$detail" ($why -eq "") $why $r

# ---- 3b. Drill previews: every drill's live demo (menu + agent drills) plays a few seconds, nothing is saved ----
$r = Invoke-Godot "preview-check" (@("--headless", "--fixed-fps", "60", "--path", $Project, "--") + $sandbox + @("--preview-check", "--preview-check-secs", "6"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[preview-check\] RESULT:' } | Select-Object -Last 1)
$ex = Get-Exceptions $r.Text
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
$detail = if ($res -match '\((.+)\)') { " ($($Matches[1]))" } else { "" }
Report "drill previews$detail" ($why -eq "") $why $r

# ---- 3c. Deathmatch spawns: the spawn picker on every map's real geometry against the acceptance targets ----
$r = Invoke-Godot "dm-spawncheck" (@("--headless", "--path", $Project, "--") + $sandbox + @("--dm-spawncheck"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[dm-spawncheck\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[dm-spawncheck\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
Report "deathmatch spawn check" ($why -eq "") $why $r

# ---- 3c0. 1v3 Clutch on a map: on every map, whole rounds work from each position it may pick (the strafer in front, the next
#           man 60-120 degrees to the side, the last one behind, all in sight); then its preview plays on a map ----
$r = Invoke-Godot "clutch-sites" (@("--headless", "--path", $Project, "--") + $sandbox + @("--clutch-sites"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[clutch-sites\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[clutch-sites\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
Report "1v3 Clutch positions on every map" ($why -eq "") $why $r
$r = Invoke-Godot "preview-check-map" (@("--headless", "--fixed-fps", "60", "--path", $Project, "--") + $sandbox + @("--preview-check", "--preview-check-secs", "8", "--preview-check-only", "clutch1v3", "--map", "random"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[preview-check\] RESULT:' } | Select-Object -Last 1)
$ex = Get-Exceptions $r.Text
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } `
       elseif ($r.Text -notmatch '\[preview-check\] ok\s+clutch1v3.* kills, on \w+') { "the demo wasn't on a map" } else { "" }
Report "1v3 Clutch preview on a map" ($why -eq "") $why $r

# ---- 3c1. Bot reactions: per tier, swings against a real BotBrain in a test world; the time from the bot first on your screen
#           to its first shot. No shot before the bot is visible; Pro median of first sightings >= 170 ms and never under
#           140 ms; Rookie's time-to-kill well over twice Pro's. ----
$r = Invoke-Godot "botreact-check" (@("--headless", "--path", $Project, "--") + $sandbox + @("--botreact-check"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[botreact\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[botreact\] FAIL ' })
$pro = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[botreact\] PASS Pro first-sight median' } | ForEach-Object { if ($_ -match 'median (\d+) ms') { $Matches[1] } })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
$detail = if ($pro.Count -gt 0) { " (Pro median $($pro[0]) ms)" } else { "" }
Report "bot reaction check$detail" ($why -eq "") $why $r

# ---- 3c2. Movement: the physics battery, then bodies driven around every map (random keys, jumps, frame spikes, ability
#            impulses) must never end a frame inside a wall or under the floor ----
$r = Invoke-Godot "movecheck" (@("--headless", "--path", $Project, "--") + $sandbox + @("--mode", "counterstrafe", "--movecheck", "--escapecheck", "all"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[movecheck\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[movecheck\] FAIL ' })
$why = if ($res -notmatch 'RESULT: PASS') { "no PASS result ($res) " + ($fail -join "; ") } else { "" }
$detail = if ($res -match '\((.+)\)') { " ($($Matches[1]))" } else { "" }
Report "movement + map escape check$detail" ($why -eq "") $why $r

# ---- 3d. Progression: XP curve, run XP, stars, coach confirmation, requirements, persistence, challenges, streak, retro ----
$r = Invoke-Godot "progress-test" (@("--headless", "--path", $Project, "--") + $sandbox + @("--progress-test"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[progress-test\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[progress-test\] FAIL' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
Report "progress test" ($why -eq "") $why $r

# ---- 3e. Skin audio: every line's sound set plays through the skin pool; gating, bus volume and ducking ----
$r = Invoke-Godot "skinaudio-test" (@("--headless", "--path", $Project, "--") + $sandbox + @("--skinaudio-test"))
$res = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[skinaudio-test\] RESULT:' } | Select-Object -Last 1)
$fail = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[skinaudio-test\] FAIL ' })
$why = if ($r.Code -ne 0) { "exit code $($r.Code) ($res) " + ($fail -join "; ") } elseif ($res -notmatch 'RESULT: PASS') { "no PASS result" } else { "" }
$detail = if ($res -match '\((.+)\)') { " ($($Matches[1]))" } else { "" }
Report "skin audio test$detail" ($why -eq "") $why $r

# ---- 3f. Sens Finder "Compare 2 sens": the blind comparison played by the simulated player (--sfquick, fixed seeds). A sim
#          used to 54 cm/360 must pick 0.300 (54.4 cm) over 0.550 (29.7 cm) clearly, whichever order they're entered in;
#          a sim that is at home at any sens must not get a clear winner. ----
$cmpRuns = @(
  @{ Name = "sim prefers sens 1"; Pair = "0.30,0.55"; Sim = "good:pref=54"; Seed = "1"; Want = "clear"; Winner = "0.300" },
  @{ Name = "sim prefers sens 2"; Pair = "0.55,0.30"; Sim = "good:pref=54"; Seed = "2"; Want = "clear"; Winner = "0.300" },
  @{ Name = "no preference"; Pair = "0.30,0.36"; Sim = "good"; Seed = "1"; Want = "notclear" },
  @{ Name = "no preference, seed 3"; Pair = "0.30,0.36"; Sim = "good"; Seed = "3"; Want = "notclear" }
)
foreach ($x in $cmpRuns) {
  $r = Invoke-Godot ("sfcompare-" + ($x.Name -replace '[ ,]', '-')) (@("--headless", "--fixed-fps", "120", "--path", $Project, "--") + $sandbox +
                     @("--mode", "sensfinder", "--sfquick", "--sfcompare", $x.Pair, "--simaim", $x.Sim, "--sfseed", $x.Seed, "--sfexit"))
  $line = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[sf\] COMPARE RESULT' } | Select-Object -Last 1)
  $ex = Get-Exceptions $r.Text
  $verdict = if ($line -match 'verdict=(\w+)') { $Matches[1] } else { "" }
  $winner = if ($line -match 'winner=(\S+)') { $Matches[1] } else { "" }
  $t = if ($line -match ' t=([+-][\d.]+)') { $Matches[1] } else { "?" }
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif (-not $line) { "no COMPARE RESULT line" } `
         elseif ($x.Want -eq "clear" -and ($verdict -ne "clear" -or $winner -ne $x.Winner)) { "expected a clear win for $($x.Winner), got verdict=$verdict winner=$winner t=$t" } `
         elseif ($x.Want -eq "notclear" -and $verdict -eq "clear") { "expected no clear winner, got $winner t=$t" } else { "" }
  Report "sens finder compare: $($x.Name) ($($x.Pair): $verdict $winner, t=$t)" ($why -eq "") $why $r
}

# ---- 3g. Strafe Jump: the drill's autopilot crosses the gap against a seeded defender. Full-speed crossings must survive a
#          Rookie (Iron-Bronze) defender; walking across must mostly die to a Pro (Radiant); letting go of the key in the air
#          must be graded as braked on landing, never clean. The walking run plays 120 s (~35 crossings): a walker dies to a
#          Pro about 80% of the time, and 11 crossings missed the 60% bound by chance 3-11% of runs (frame timing makes runs
#          of the same seed differ); with 35 it's under 2%. ----
$sjRuns = @(
  @{ Name = "fast at Rookie survives"; Tier = "0"; Style = "fast"; Seed = "1"; Want = "survive"; Secs = 40 },
  @{ Name = "walking at Pro dies"; Tier = "4"; Style = "slow"; Seed = "1"; Want = "die"; Secs = 120 },
  @{ Name = "key released in the air at Veteran"; Tier = "2"; Style = "release"; Seed = "1"; Want = "landbrake"; Secs = 40 }
)
foreach ($x in $sjRuns) {
  $r = Invoke-Godot ("strafejump-" + $x.Style + "-" + $x.Tier) (@("--headless", "--fixed-fps", "120", "--quit-after", [string](120 * ($x.Secs + 7)), "--path", $Project, "--") + $sandbox +
                     @("--mode", "strafejump", "--tier", $x.Tier, "--movescript", "auto", "--sjstyle", $x.Style, "--sjseed", $x.Seed, "--duration", [string]$x.Secs))
  $line = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[strafejump\] RESULT' } | Select-Object -Last 1)
  $ex = Get-Exceptions $r.Text
  $n = if ($line -match 'crossings=(\d+)') { [int]$Matches[1] } else { 0 }
  $clean = if ($line -match 'clean=(\d+)') { [int]$Matches[1] } else { 0 }
  $surv = if ($line -match 'survived=(\d+)') { [int]$Matches[1] } else { 0 }
  $died = if ($line -match 'died=(\d+)') { [int]$Matches[1] } else { 0 }
  $brakes = if ($line -match 'landBrakes=(\d+)') { [int]$Matches[1] } else { 0 }
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif (-not $line) { "no RESULT line" } elseif ($n -lt 6) { "only $n crossings" } `
         elseif ($x.Want -eq "survive" -and ($surv -lt 0.85 * $n -or $clean -lt 0.8 * $n)) { "expected >= 85% survived and >= 80% clean, got $surv / $clean of $n" } `
         elseif ($x.Want -eq "die" -and $died -lt 0.6 * $n) { "expected >= 60% deaths, got $died of $n" } `
         elseif ($x.Want -eq "landbrake" -and ($clean -gt 0 -or $brakes -lt 1)) { "expected braked landings and no clean crossing, got $brakes braked, $clean clean of $n" } else { "" }
  Report "strafe jump: $($x.Name) ($n crossings: $surv survived, $died died, $clean clean, $brakes braked)" ($why -eq "") $why $r
}

# ---- 3h. Crouch Peek: the autopilot swings out on the rifler holding head height. Crouching as it shows must win far more
#          peeks than standing (at Veteran), standing must never count as clean, and walking out crouched must be graded
#          too early. The simulated aim is set to fit the tier. Usual gap: 25-40 points; with ~25 peeks a run
#          it swings by about 12, so the bound is 5. ----
$cpAim = "good:rt=0.20,confirm=0.045,mtb=0.036"
$cp = @{}
foreach ($style in @("good", "stand", "early")) {
  $r = Invoke-Godot "crouchpeek-$style" (@("--headless", "--fixed-fps", "120", "--quit-after", "10400", "--path", $Project, "--") + $sandbox +
                     @("--mode", "crouchpeek", "--tier", "2", "--movescript", "auto", "--cpstyle", $style, "--cpseed", "1", "--simaim", $cpAim, "--duration", "80"))
  $line = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[crouchpeek\] RESULT' } | Select-Object -Last 1)
  $ex = Get-Exceptions $r.Text
  $v = @{}; foreach ($m in [regex]::Matches("$line", '(\w+)=(-?\d+)')) { $v[$m.Groups[1].Value] = [int]$m.Groups[2].Value }
  $cp[$style] = if ($v["peeks"]) { $v["kills"] / $v["peeks"] } else { 0 }
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif (-not $line) { "no RESULT line" } elseif ($v["peeks"] -lt 8) { "only $($v["peeks"]) peeks" } `
         elseif ($style -eq "good" -and ($v["stood"] + $v["late"] + $v["early"] -gt 0.2 * $v["peeks"] -or $v["ducked"] -lt 3)) { "crouches in time graded as faults, or fewer than 3 headshots ducked" } `
         elseif ($style -eq "stand" -and ($v["clean"] -gt 0 -or $v["stood"] -ne $v["peeks"])) { "standing peeks must all be graded as stood" } `
         elseif ($style -eq "stand" -and $cp["good"] -lt $cp["stand"] + 0.05) { "crouching won $([int](100 * $cp["good"]))% of peeks, standing $([int](100 * $cp["stand"]))%: expected at least 5 points more" } `
         elseif ($style -eq "early" -and ($v["clean"] -gt 0 -or $v["early"] -lt 0.8 * $v["peeks"])) { "creeping out crouched must be graded too early" } else { "" }
  Report "crouch peek: $style ($($v["peeks"]) peeks: $($v["kills"]) kills, $($v["clean"]) clean, $($v["ducked"]) ducked, faults $($v["stood"])/$($v["late"])/$($v["early"]))" ($why -eq "") $why $r
}

# ---- 3i. No enemy may appear while you reload (suggested on Discord). The Sheriff's 6 rounds force several reloads. ----
foreach ($m in @("peek", "longtaps", "counterstrafe")) {
  $extra = if ($m -eq "counterstrafe") { @("--movescript", "right:0-1.2,left:1.2-2.4,loop=2.4") } else { @() }
  $r = Invoke-Godot "reload-$m" (@("--headless", "--fixed-fps", "120", "--quit-after", "6200", "--path", $Project, "--") + $sandbox +
                     @("--mode", $m, "--gun", "Sheriff", "--simaim", "good", "--duration", "45", "--reload-check") + $extra)
  $line = ($r.Text -split "`r?`n" | Where-Object { $_ -match '\[reload-check\]' } | Select-Object -Last 1)
  $n = if ("$line" -match '(\d+) enemies, (\d+) reloads, (\d+) spawned') { @([int]$Matches[1], [int]$Matches[2], [int]$Matches[3]) } else { @(0, 0, -1) }
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($n[2] -lt 0) { "no result line" } `
         elseif ($n[1] -lt 1) { "the simulated player never reloaded: proves nothing" } elseif ($n[2] -gt 0) { "$($n[2]) enemies appeared during a reload" } else { "" }
  Report "no enemies while reloading: $m ($($n[0]) enemies, $($n[1]) reloads)" ($why -eq "") $why $r
}

# ---- 4. Smoke test: each drill runs 5 s with the simulated player, then its telemetry must load in the coach ----
if (-not $SkipSmoke) {
  foreach ($m in $Modes) {
    # Agent drills also cast their abilities (dev auto-input: --autoability for Mobility Entry, --autothrow for Flash & Peek
    # and Recon), so the smoke run exercises the kit and not just the gun.
    $auto = if ($m -like "mobility:*") { @("--autoability") } elseif ($m -like "flashpeek:*" -or $m -like "recon:*") { @("--autothrow") } else { @() }
    # 3 s countdown + 5 s run = 8 s = 960 fixed frames; quit after 1500 frames (12.5 s of game time).
    $r = Invoke-Godot "smoke-$m" (@("--headless", "--fixed-fps", "120", "--quit-after", "1500", "--path", $Project, "--") + $sandbox +
                                  @("--mode", $m, "--simaim", "good", "--duration", "5", "--telemetry-out", $tel) + $auto)
    $safe = $m -replace '[:\/*?"<>|]', '-'   # telemetry file names replace ':' (agent drills) with '-'
    $vtt = @(Get-ChildItem $tel -Filter "*_$safe.vtt" -ErrorAction SilentlyContinue)
    $ex = Get-Exceptions $r.Text
    $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($r.Code -ne 0) { "exit code $($r.Code)" } `
           elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif ($vtt.Count -eq 0) { "no telemetry written (the run didn't finish)" } else { "" }
    Report "smoke: $m" ($why -eq "") $why $r
  }
  $r = Invoke-Godot "coach-analyze-smoke" (@("--headless", "--path", $Project, "--") + $sandbox + @("--coach-analyze", $tel, "--brief", "--insights"))
  $analysed = @($r.Text -split "`r?`n" | Where-Object { $_ -match '^=== .*\.vtt\s+mode=' }).Count
  $files = @(Get-ChildItem $tel -Filter "*.vtt").Count
  $ex = Get-Exceptions $r.Text
  $why = if ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($r.Text -match 'unreadable') { "a telemetry file was unreadable" } `
         elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif ($analysed -ne $files) { "analysed $analysed of $files runs" } else { "" }
  Report "coach analysis of $files smoke runs" ($why -eq "") $why $r

  # 3D Rewind sidecars (.vtr) of the smoke runs: present for every 3D drill, 60 Hz player track, one PlayerShot per shot,
  # BotDie >= kills, monotonic time, < 0.5 MB per 120 s.
  $r = Invoke-Godot "replay-check-smoke" (@("--headless", "--path", $Project, "--") + $sandbox + @("--coach-analyze", $tel, "--brief", "--replay-check"))
  $rl = @($r.Text -split "`r?`n" | Where-Object { $_ -match '^\s+replay-check: (PASS|FAIL|SKIP)' })
  $rf = @($rl | Where-Object { $_ -match 'replay-check: FAIL' })
  $vtr = @(Get-ChildItem $tel -Filter "*.vtr").Count
  $ex = Get-Exceptions $r.Text
  $why = if ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif ($rl.Count -ne $files) { "checked $($rl.Count) of $files runs" } elseif ($rf.Count -gt 0) { "$($rf.Count) run(s) failed: " + ($rf -join "; ").Trim() } else { "" }
  Report "3D Rewind sidecars of $files smoke runs ($vtr .vtr)" ($why -eq "") $why $r

  # ---- 4a0. A drill the player moved to a map (1v3 Clutch, --map): finishes, and its run and 3D Rewind belong to that map ----
  $telMap = Join-Path $work "telemetry-map"
  New-Item -ItemType Directory -Force $telMap | Out-Null
  $r = Invoke-Godot "smoke-map-clutch1v3" (@("--headless", "--fixed-fps", "120", "--quit-after", "3000", "--path", $Project, "--") + $sandbox +
                                           @("--mode", "clutch1v3", "--map", "haven", "--simaim", "good", "--duration", "15", "--telemetry-out", $telMap))
  $r2 = Invoke-Godot "replay-check-map" (@("--headless", "--path", $Project, "--") + $sandbox + @("--coach-analyze", $telMap, "--brief", "--replay-check", "--replay-dump"))
  $ex = @(Get-Exceptions $r.Text) + @(Get-Exceptions $r2.Text)
  $kills = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[clutch1v3\] .* hit:' }).Count
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif ($r.Text -notmatch '\[clutch1v3\] haven: standing at') { "it wasn't on Haven" } elseif ($kills -lt 3) { "only $kills flicks hit in 15 s" } `
         elseif ($r2.Text -notmatch 'header: map=haven ') { "the run isn't saved with its map" } elseif ($r2.Text -notmatch 'replay-check: PASS') { "3D Rewind check didn't pass" } else { "" }
  Report "smoke: clutch1v3 on Haven ($kills flicks hit)" ($why -eq "") $why $r

  # ---- 4a1. Bind: the only way from Hookah to the site is the jump out of the window. Attackers take it and plant, and
  #           Sound Lock has corners to come from (bots only walk everywhere else) ----
  $r = Invoke-Godot "smoke-map-anchor-bind" (@("--headless", "--fixed-fps", "120", "--quit-after", "6000", "--path", $Project, "--") + $sandbox +
                                             @("--mode", "anchor", "--map", "bind", "--peace", "--duration", "40", "--tier", "2"))
  $jumps = @($r.Text -split "`r?`n" | Where-Object { $_ -match '\[anchor\] .* landed at ' }).Count
  $ex = Get-Exceptions $r.Text
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif ($jumps -lt 2) { "$jumps attackers jumped out of the window" } elseif ($r.Text -notmatch 'SPIKE PLANTED') { "nobody planted" } else { "" }
  Report "smoke: anchor on Bind ($jumps jumps out of the window)" ($why -eq "") $why $r
  $r = Invoke-Godot "smoke-map-sound-bind" (@("--headless", "--fixed-fps", "120", "--quit-after", "1500", "--path", $Project, "--") + $sandbox +
                                            @("--mode", "sound", "--map", "bind", "--simaim", "good", "--duration", "6"))
  $ex = Get-Exceptions $r.Text
  $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
         elseif ($r.Text -notmatch '\[sound\].* map bind .*: [1-9] entrances') { "no corner for an enemy to come from" } else { "" }
  Report "smoke: sound on Bind" ($why -eq "") $why $r

  # ---- 4a. Picked guns: the same smoke run with --gun; the session must equip it, and the telemetry / Rewind header must
  #          name it (their own folder, so a plain run of the same drill can't stand in for it) ----
  $telGun = Join-Path $work "telemetry-gun"
  New-Item -ItemType Directory -Force $telGun | Out-Null
  $gunOf = @{}
  foreach ($gr in $GunRuns) {
    $m, $gun = $gr -split '@', 2
    $gunOf[$m] = $gun
    $r = Invoke-Godot "smoke-gun-$m-$gun" (@("--headless", "--fixed-fps", "120", "--quit-after", "1500", "--path", $Project, "--") + $sandbox +
                                           @("--mode", $m, "--gun", $gun, "--simaim", "good", "--duration", "5", "--telemetry-out", $telGun))
    $safe = $m -replace '[:\/*?"<>|]', '-'
    $vtt = @(Get-ChildItem $telGun -Filter "*_$safe.vtt" -ErrorAction SilentlyContinue)
    $ex = Get-Exceptions $r.Text
    $active = $r.Text -match ("\[gun\] " + [regex]::Escape($m) + ": " + [regex]::Escape($gun) + " active")
    $why = if ($r.TimedOut) { "timed out after $TimeoutSec s" } elseif ($r.Code -ne 0) { "exit code $($r.Code)" } `
           elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif (-not $active) { "the session didn't equip the $gun" } `
           elseif ($vtt.Count -eq 0) { "no telemetry written (the run didn't finish)" } else { "" }
    Report "smoke: $m with the $gun" ($why -eq "") $why $r
  }
  $r = Invoke-Godot "replay-check-gun" (@("--headless", "--path", $Project, "--") + $sandbox + @("--coach-analyze", $telGun, "--brief", "--replay-check"))
  $bad = New-Object System.Collections.Generic.List[string]
  $cur = $null; $checked = 0
  foreach ($l in ($r.Text -split "`r?`n")) {
    if ($l -match '^=== .*\.vtt\s+mode=(\S+)') { $cur = $Matches[1]; continue }
    if ($l -match '^\s+replay-check: (PASS|FAIL|SKIP)(.*)$' -and $cur) {
      $checked++
      $want = $gunOf[$cur]
      if ($Matches[1] -eq 'FAIL') { $bad.Add("$cur$($Matches[2])") }
      elseif ($Matches[1] -eq 'PASS' -and $want -and $Matches[2] -notmatch ("gun " + [regex]::Escape($want) + ",")) { $bad.Add("$cur Rewind header isn't the $want") }
      $cur = $null
    }
  }
  $gunFiles = @(Get-ChildItem $telGun -Filter "*.vtt").Count
  $ex = Get-Exceptions $r.Text
  $why = if ($r.Code -ne 0) { "exit code $($r.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } elseif ($r.Text -match 'unreadable') { "a telemetry file was unreadable" } `
         elseif ($checked -ne $gunFiles) { "checked $checked of $gunFiles runs" } elseif ($bad.Count -gt 0) { ($bad -join "; ").Trim() } else { "" }
  Report "coach + 3D Rewind of $gunFiles picked-gun runs (header names the gun)" ($why -eq "") $why $r
}

# ---- 4b. Rewind insights: each flawed simulated player must produce many moments of its own problem, the good one few ----
if (-not $SkipSmoke) {
  $insRuns = @(
    @{ Mode = "flick"; Sim = "good" }, @{ Mode = "flick"; Sim = "overshoot"; Code = "OVERFLICK" }, @{ Mode = "flick"; Sim = "premature"; Code = "PREMATURE" },
    @{ Mode = "flick"; Sim = "hesitate"; Code = "HESITATE" }, @{ Mode = "peek"; Sim = "good" }, @{ Mode = "peek"; Sim = "lowxhair"; Code = "XHAIR_LOW" }
  )
  $counts = @{}
  foreach ($x in $insRuns) {
    $key = "$($x.Mode)-$($x.Sim)"
    $dir = Join-Path $work "insights\$key"
    New-Item -ItemType Directory -Force $dir | Out-Null
    # 3 s countdown + 60 s run = 7560 fixed frames (about 5 s of real time); quit after 8000. A 16 s run was too short: Peek
    # Practice sometimes had only 2 enemies in it, and the check needs at least 3.
    $r = Invoke-Godot "insights-run-$key" (@("--headless", "--fixed-fps", "120", "--quit-after", "8000", "--path", $Project, "--") + $sandbox +
                                           @("--mode", $x.Mode, "--simaim", $x.Sim, "--duration", "60", "--telemetry-out", $dir))
    $a = Invoke-Godot "insights-analyze-$key" (@("--headless", "--path", $Project, "--") + $sandbox + @("--coach-analyze", $dir, "--brief", "--insights"))
    $c = @{}
    $line = ($a.Text -split "`r?`n" | Where-Object { $_ -match '^\s+moment-counts:' } | Select-Object -First 1)
    if ($line) { foreach ($m in [regex]::Matches($line, '([A-Z_]+)=(\d+)')) { $c[$m.Groups[1].Value] = [int]$m.Groups[2].Value } }
    $trials = if ($a.Text -match 'insights \(\d+ ms\): trials=(\d+)') { [int]$Matches[1] } else { 0 }
    $c["_trials"] = [math]::Max(1, $trials)
    $counts[$key] = $c
    $ttk = ($a.Text -split "`r?`n" | Where-Object { $_ -match '^\s+ttk: n=(\d+).* sum=([\d.]+) total=([\d.]+)' } | Select-Object -First 1)
    $ex = Get-Exceptions ($r.Text + $a.Text)
    $why = if ($r.Code -ne 0 -or $a.Code -ne 0) { "exit code $($r.Code)/$($a.Code)" } elseif ($ex.Count -gt 0) { "exception: $($ex[0].Trim())" } `
           elseif (-not $line) { "no insights output" } else { "" }
    if ($why -eq "" -and $x.Mode -eq "flick") {
      # The time-to-hit split: every engagement's timestamps in order (appear ≤ onset ≤ flick end ≤ on target ≤ hit), and
      # the sum of the part medians near the median total (medians of a mixed sample needn't add up exactly: ±40%).
      if ($ttk -match 'ttk: n=(\d+).* sum=([\d.]+) total=([\d.]+) trials=(\d+) unordered=(\d+)') {
        $sum = [double]$Matches[2]; $tot = [double]$Matches[3]
        if ([int]$Matches[1] -lt 5) { $why = "too few hits for the ttk split: $($ttk.Trim())" }
        elseif ([int]$Matches[5] -gt 0) { $why = "ttk split out of order in $($Matches[5]) engagements: $($ttk.Trim())" }
        elseif ([math]::Abs($sum - $tot) -gt 0.4 * $tot) { $why = "ttk split far from the total: $($ttk.Trim())" }
      } else { $why = "no ttk breakdown" }
    }
    if ($why -eq "" -and $x.Code) {
      # Per engagement: the flaw shows in at least 40% of them, and at most half as often for the good player.
      $g = $counts["$($x.Mode)-good"]
      $n = [int]$c[$x.Code]; $good = [int]$g[$x.Code]
      $rate = $n / $c["_trials"]; $goodRate = $good / $g["_trials"]
      if ($n -lt 3 -or $rate -lt 0.4 -or $goodRate -gt 0.5 * $rate) { $why = "$($x.Code): $n moments in $($c["_trials"]) engagements vs $good in $($g["_trials"]) for the good player" }
    }
    $detail = if ($x.Code) { " ($($x.Code)=$([int]$c[$x.Code]), good=$([int]$counts["$($x.Mode)-good"][$x.Code]))" } else { "" }
    Report "insights: $key$detail" ($why -eq "") $why $a
  }
}

# ---- 5. Dev runs must never write user data ----
$written = @(Get-ChildItem $data -Recurse -File -ErrorAction SilentlyContinue)
Report "dev runs wrote no data" ($written.Count -eq 0) ("wrote: " + (($written | ForEach-Object { $_.FullName.Substring($data.Length) }) -join ", ")) $null

Write-Host ""
if ($failures.Count -eq 0) {
  Write-Host "All checks passed."
  if ($keepLogs) { Write-Host "Logs: $LogDir" }
  Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
} else {
  Write-Host "$($failures.Count) check(s) failed: $($failures -join ', ')"
  Write-Host "Logs: $LogDir"
}
exit $failures.Count
