# ValTrainer

[![CI](https://github.com/idoraz1/ValTrainer/actions/workflows/ci.yml/badge.svg)](https://github.com/idoraz1/ValTrainer/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/idoraz1/ValTrainer?label=download)](https://github.com/idoraz1/ValTrainer/releases/latest)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

**A free aim trainer for VALORANT players: aim, movement and utility training with your own settings.** ValTrainer imports your VALORANT sensitivity, crosshair
and keybinds, so every drill feels like the game. Bots and targets scale to your rank, and an aim coach tells you
what holds you back and how to fix it.

Windows 10/11 · free and open source · English, Français, Español, Português (Brasil), Deutsch · fan-made, not affiliated with Riot Games

**Website:** [valtrainer.dev](https://valtrainer.dev/): features, clips, download and FAQ. Also on [itch.io](https://idoraz1.itch.io/valtrainer).

**Discord:** [discord.gg/Y6UKUX89C8](https://discord.gg/Y6UKUX89C8): release news, bug reports, suggestions, help and voice chats by rank.

**Support:** ValTrainer is free, with no ads in the app and no account. If it helps your game, you can
[buy me a coffee](https://buymeacoffee.com/idoraz1) or support it on [Ko-fi](https://ko-fi.com/idoraz1).
Supporters get cosmetic extras (every skin and room theme at once); everything that affects training is free for
everyone, and every cosmetic can also be earned by playing.

| | |
|---|---|
| ![Main menu with difficulty tiers, drills and the imported VALORANT settings](docs/images/menu.png) | ![Vandal Spray drill with the spray chart](docs/images/drill-spray.png) |
| **Menu:** pick a tier and a drill. Your imported VALORANT settings and crosshair are on the right. | **Vandal Spray:** after every spray, a chart shows your bullets against the target and the raw pattern. |
| ![Aim coach with estimated rank, skill breakdown, problems and sensitivity advice](docs/images/coach.png) | ![Results screen with the coach's run review](docs/images/results-review.png) |
| **Aim coach:** estimated rank, 8 skills, what to fix first, and sensitivity advice. | **Results:** the coach reviews every run, with fixes and what went well. |

<sub>Screenshots use a sample VALORANT profile, simulated runs and the coach's sample data.</sub>

## Contents

- [Download and install](#download-and-install)
- [System requirements](#system-requirements)
- [What it copies from VALORANT](#what-it-copies-from-valorant)
- [Drills](#drills)
- [Difficulty tiers](#difficulty-tiers-calibrated-to-ranks)
- [Weapons](#weapons)
- [Graphics](#graphics)
- [Aim coach and Sens Finder](#aim-coach)
- [Privacy](#privacy)
- [Troubleshooting](#troubleshooting)
- [Building from source](#building-from-source)
- [Roadmap and feature requests](#roadmap-and-feature-requests)
- [License, credits and legal](#license-credits-and-legal)

## Download and install

Get the latest version from **[GitHub Releases](https://github.com/idoraz1/ValTrainer/releases/latest)**. There are two
downloads:

| File | For |
|---|---|
| `ValTrainer-x.y.z-Setup.exe` | **Recommended.** Installs for your Windows user (no admin rights needed) with Start menu shortcuts, including "ValTrainer (safe graphics)", an optional desktop icon and an uninstaller. |
| `ValTrainer-x.y.z-Portable.zip` | No installation: unzip anywhere and run `ValTrainer.exe`. On its first start it unpacks its .NET runtime to a folder in `%LOCALAPPDATA%`. |

Both use the same settings and stats in `%APPDATA%\ValTrainer`, so you can switch between them.

**Or install with winget** (Windows Package Manager, built into Windows 10 and 11):

```powershell
winget install Valtrainer.ValTrainer
```

It installs the same Setup.exe and checks its hash. Update with `winget upgrade Valtrainer.ValTrainer`, or let ValTrainer
update itself. New versions reach winget after Microsoft's review, usually a day or two after the release.

**"Windows protected your PC"?** ValTrainer isn't code-signed yet, so Windows SmartScreen warns about new downloads.
Click **More info → Run anyway**. To check that your download is the official one, compare its SHA-256 hash with
`SHA256SUMS.txt` from the same release:

```powershell
Get-FileHash .\ValTrainer-1.0.0-Setup.exe -Algorithm SHA256
```

**Updates:** ValTrainer updates itself, like Discord or Steam. At startup and every 6 hours it asks GitHub whether a
newer version is out. If there is one, it downloads it in the background (the menu shows "Downloading update 42%") and
checks it against the release's `SHA256SUMS.txt`. Then the menu says **"ValTrainer x.y.z is ready — RESTART TO UPDATE"**.
Click it, or just keep playing: the update installs the next time you start ValTrainer, before the menu, and the app
restarts by itself a few seconds later. Your settings and stats are kept.

- **Installer version:** the new `Setup.exe` runs silently and upgrades in place. If you installed for all users, Windows
  asks for permission when you click RESTART TO UPDATE (nothing installs on its own at launch).
- **Portable version:** the new `ValTrainer.exe` replaces the old one in its folder (the old one stays as
  `ValTrainer.exe.old` until the next start). In a read-only folder you get a download link instead.
- Settings → About has **Check for updates**, **Download updates automatically**, the update status and **Check now**.
  With either one off, or for a version you skipped, nothing is downloaded and the menu only links to the release page.
- If a download is damaged or an update doesn't install twice, ValTrainer deletes it and shows the release page
  instead. Your installed version keeps working either way.
- An update is a full download (about 130 MB); downloads resume after a restart or a dropped connection. Copies
  installed by a Setup older than the one that added automatic updates need one update by hand first.

## System requirements

- Windows 10 (1607+) or Windows 11, 64-bit. Nothing else to install (.NET is bundled).
- Any GPU with a Vulkan or Direct3D 12 driver gets full graphics. Older GPUs, virtual machines and remote desktop
  switch automatically to a simpler OpenGL/Direct3D 11 mode.
- About 450 MB of disk space.
- VALORANT is optional: without it, ValTrainer uses VALORANT's defaults and you set your sensitivity in Settings.

## What it copies from VALORANT

ValTrainer reads `%LOCALAPPDATA%\VALORANT\Saved\Config` every time it starts.

- **Aim:** sensitivity, plus the scoped and ADS multipliers. It uses the same math as VALORANT: 0.07° per count × sens,
  with a 103° horizontal FOV. The mouse is read as raw input, so your cm/360 is identical.
- **Look:** the crosshair profile, drawn pixel-for-pixel with movement and firing error, and the enemy highlight colour.
- **Controls:** all your keybinds (both slots; keys, mouse buttons and the scroll wheel): movement, walk, crouch, jump, fire, alt fire, reload, plant / defuse and abilities; hold or toggle scope. The weapon hand (right or left) is a ValTrainer setting, right by default.
- **Display:** resolution, display mode, monitor, VSync and FPS cap.

If several VALORANT accounts have played on the PC, you can pick one in Settings. You can override any of these
settings there too.

**How the import works:** ValTrainer only *reads* VALORANT's settings files, the same text files VALORANT saves your
settings in. It opens them read-only and never changes them. It never touches the game process, its memory or your
input, and it works the same whether VALORANT is running or not. The Sens Finder and the coach's sens advice never
change VALORANT either: you set the new sensitivity yourself in VALORANT's settings.

## Drills

| Category | Drills |
|---|---|
| Aim | Gridshot, Head Flicks, Spidershot, Strafe Tracking, Microshot (tiny corrections), Microshot Dense (two small heads close together), Target Switch (three strafing agents), Pop-up Reflex (heads that vanish in a split second) |
| VALORANT | Strafe Bots, Peek Practice, Operator, Sheriff One-Taps, Long-range Taps (30–50 m Vandal taps with a recoil-reset ring) |
| Recoil | **Vandal Spray / Phantom Spray**: spray a standing agent and keep it on the body. A spray chart after every spray shows your bullets against the target and the raw pattern, with coaching ("pull down more", "counter the drift right"). Distance and the required spray length scale with the tier. **Spray Transfer**: kill every agent in one continuous spray. |
| Movement | Counter-Strafe, Strafe Duels (a bot that strafes and stop-shoots like a player), Peek Duels (the bot shoots back), Mixed Peeks (hold an angle against baits and real peeks), Jump Peek (spot an Operator mid-jump, graded on every landing), Jiggle Peek (bait the Op, punish during his bolt), **Crouch Peek** (swing out, crouch under the headshot he has lined up, then stop and kill him), **Strafe Jump**: cross a gap a rifler is holding at full speed, graded on how long he saw you, the speed you kept and your landing |
| Map | Site Clear, Deathmatch, Post-Plant (hold while defenders retake and defuse), Retake (clear and defuse before the spike blows), Site Anchor (hold a site alone against an execute) on Abyss, Ascent, Bind, Breeze, Corrode, Haven, Icebox, Lotus, Split, Summit and Sunset |
| Utility | Flash Dodge (Phoenix, Breach, KAY/O, Skye, Yoru, Vyse, Gekko, using VALORANT's on-screen blind rule and per-agent timings and sounds), Sound Lock (pre-aim from footsteps) |
| Agents | The **Agents** screen covers all 30 agents (Hush included): signature drills with the agent's own abilities (Flash & Peek, Recon & Clear, Smoke Execute, Mobility Entry, Site Anchor setups, Chamber Guns), drills for their role, and an agent Lock-In |
| Coach | Sens Finder, Crosshair Finder (see below) |
| Other | Reaction Test, **Lock-In**: a short routine before ranked (about 12 min). A check-in (energy, confidence, one goal, one cue word), an easy start, aim drills that adapt to keep you near 80% hits, bots, a deathmatch with an easier last minute, an optional breathing guide and a hand-off card for VALORANT |

## Difficulty tiers (calibrated to ranks)

| Tier | Ranks | Bot reaction (average) | Fastest possible reaction | Bot's median time to kill you in the open |
|---|---|---|---|---|
| Rookie | Iron–Bronze | 480 ms | 250 ms | ≈4.4 s |
| Regular | Silver–Gold | 370 ms | 200 ms | ≈2.5 s |
| Veteran | Plat–Diamond | 290 ms | 170 ms | ≈1.4 s |
| Elite | Ascendant–Immortal | 225 ms | 155 ms | ≈0.91 s |
| Pro | Radiant | 180 ms | 150 ms | ≈0.57 s |

The low tiers were softened after playtesting: our bots have advantages no human has, such as perfect awareness and no
peeker's advantage for you. In Flash Dodge, Rookie and Regular attackers walk or jog in, swing later, don't pre-aim your
spot, and won't shoot while you're fully blind.

- **How bots fight:** they only start reacting once you could see some of them too, never through a corner you can't
  see past. They react with a human-like delay (never faster than the tier's floor above, re-peeks included), then move
  their crosshair onto you (Fitts' law). Their crosshair is always a little off, so even a pre-aimed bot needs a small
  correction. They fire with a per-shot hit chance against your 100 HP + 50 shield. They don't kill you instantly.
- **What you feel:** when you swing a Pro (Radiant) bot, its first shot comes about 210–310 ms after it appears on your
  screen, and never sooner than 150 ms.
- **Aim drills:** target sizes, speeds and time limits scale with the tier, using aim-benchmark data.
- **Results:** each result shows the rank tier you performed at. Personal bests are tracked per tier.

## Weapons

Every gun in VALORANT (20 of them, from the Classic to the Odin), each with its own model, sounds and scope or
aim-down-sights view. Pick one in a drill's preview (B). Fire rate, magazine, reload, damage by range and run speed are
VALORANT's numbers.

- **Recoil and spread come from the game files.** Every buyable gun's spray pattern, bullet spread, recovery, tap
  efficiency and movement error are read from VALORANT's game files, as published by [valorant.gs](https://valorant.gs)
  (thanks!). A few values the files don't show (such as the Shorty's recoil) are still our estimates. How we use the
  numbers, gun by gun: [`recoil-1.24.md`](ValTrainerGodot/docs/research/recoil-1.24.md).
- **Vandal:** full auto at 9.75 rounds/s, 25-round magazine.
  - It kicks up 7.6° by the 8th bullet, then bounces around 7.5–8.4°;
  - it drifts about 2° to one side and wobbles left and right (10% chance per bullet to switch sides);
  - spread grows from 0.25° to 1° by the 6th bullet;
  - aiming down sights cuts its recoil by 30%;
  - recovery takes about 0.375 s after one tap and about 1.9 s after a full spray, with the camera drifting back.
- **Phantom:** 11 rounds/s, 30-round magazine, damage falloff, climbs to about 6.5–7°.
- **Operator:** 2.5× scope with a second 5× zoom, bolt action.
- **Judge:** its kick was measured from VALORANT Range footage: about 2° per shot, settling before the next one.
- **Movement:** shooting while walking costs 3° as soon as you go over 27.5% of run speed, up to about 4.7° at walking
  speed with a rifle; running with a rifle costs 6°. Below 27.5% you are accurate, which is what makes counter-strafing work.
- **Stop timings:** letting go of the keys stops you like in VALORANT; tapping the opposite key (counter-strafing) stops
  you in about 0.10 s, measured from real VALORANT footage.

Chamber's guns aren't in the game-file data, so their recoil is our estimate.

## Graphics

Real-time Godot Forward+ rendering:

- PBR materials with a different look per map: Ascent stucco and terracotta, Bind clay and teal tile, Haven whitewash
  and red/gold, Split concrete and neon.
- HDRI skies, sun shadows, AgX tonemapping, ambient occlusion and glow.
- Animated enemy agents with VALORANT-style outlines and red fresnel; walls hide both.
- A first-person viewmodel for every gun (gloved hands, recoil, sway, reload, bolt cycle, inspect) that never clips into
  walls, with ValTrainer's own gun skins (cosmetic only).
- Room themes for the aim and movement rooms (Settings → Graphics → Room theme): DEFAULT, DARK and CLEAN (flat
  walls and sky, no lines or scenery) are free, six more unlock as you level up. The maps keep their own look.
- Muzzle flash, tracers, bullet-hole decals and per-agent flash effects.

| Preset | FPS on a Quadro P2000 / GTX 1050 at 1080p |
|---|---|
| Low (competitive) | ≈290–360 |
| Medium (default) | ≈130–165 |
| High | ≈75–90 |
| Ultra | ≈60 |

On the first start ValTrainer picks a preset for your PC (Low on integrated, virtual or software GPUs). Change it any
time in Settings.

## Aim coach

Every run records your mouse input, crosshair path, shots and events to `%APPDATA%\ValTrainer\telemetry` (the 80 most
recent runs are kept). The coach analyses them; the method is in
[`ValTrainerGodot/docs/coach_spec.md`](ValTrainerGodot/docs/coach_spec.md).

- **Coach screen** (COACH on the menu):
  - an estimated rank overall and for 8 skills (flicking, precision/micro-adjust, tracking, reaction, crosshair
    placement, spray, movement, utility), each with a confidence level;
  - problems sorted by importance, each with your numbers, why it happens, how to fix it and drills to practise.
    Examples: over-flicking, under-flicking with too many corrections, no micro-adjustment, clicking while still moving,
    slow tracking, jitter, crosshair too low, clumsy stops, late spray pull-down;
  - your strengths;
  - a recommended sensitivity, limited to ±18% per change and kept within 20–80 cm/360.
- **Run review:** the results screen adds a short review of that run: a summary, the top problems with fixes, and what
  went well.
- **Your sens history** (in the coach's Sensitivity panel): if you change your sensitivity between sessions, it shows which
  sens you actually score best with. Compare by sens, DPI, polling rate or the full setup. Each drill is only compared with
  your own runs of the same drill, difficulty and gun, and it names a winner only when the difference is too big to be luck.
- **Sens Finder:** a blind A/B test of about 16 minutes (a short test takes about half that). You alternate between two
  unlabelled sensitivities using flicks, micro-adjustments on tiny targets near your crosshair (the MICRO TEST card turns
  them off) and strafe tracking, and it narrows down (bisects) to the one you score best with. Tell it how you aim
  (wrist, hybrid or arm) and your mousepad size, and it only tries sensitivities that suit you. It ends with a recommended
  VALORANT sens, eDPI and cm/360, and a button to use it in ValTrainer.
- **Compare 2 sens:** can't decide between two sensitivities? Enter both and play 8 short blind rounds (about 5 minutes).
  It tells you which one you aimed better with and how sure that is, or that there was no clear difference.

VALORANT itself is never changed; set a new sens yourself in VALORANT's settings.

The ratings need data: play Head Flicks, Strafe Tracking, Peek Practice, Counter-Strafe and Vandal Spray a few times each.

## Privacy

- **Nothing is uploaded on its own.** No account, no analytics, no telemetry leaves your PC.
- Your settings, stats and run recordings stay in `%APPDATA%\ValTrainer` on your PC. Delete that folder to reset
  everything.
- Apart from bug reports you send yourself and **Get my code** (both below), the **only** network traffic is the optional update check to
  `api.github.com` (at startup and every 6 hours), which asks for the latest release of this project, and downloading
  that release's files from GitHub. Turn it off in Settings and ValTrainer never goes online. Downloaded updates wait
  in `%LOCALAPPDATA%\ValTrainer\updates` and are deleted after they're installed.
- **Bug reports** are sent only when you press **SEND** in **Report a bug** (menu, or Settings → About), and contain
  exactly what the form's "What gets sent" preview shows: your text, system info (version, Windows, CPU, RAM, GPU and
  driver, renderer, display), the settings that matter for bugs (sensitivity, FPS cap, graphics…) and the end of the
  current log. Your Windows user name, PC name and user folders are removed first. The report goes through a small
  relay ([`tools/bug-relay`](tools/bug-relay)) to the public **#bug-reports** forum on the ValTrainer Discord, where
  server members can see it. Nothing else is uploaded; COPY REPORT lets you post it yourself instead.
- The **Support ValTrainer** panel (Buy Me a Coffee / Ko-fi) makes no network requests: its buttons only open the page
  in your browser.
- **Supporter codes** are checked on your PC, offline. **Get my code** (Settings → About) is the only exception: when you
  press GET, ValTrainer sends the email you typed, once, to the supporter server
  ([`ValTrainerGodot/tools/supporter/server`](ValTrainerGodot/tools/supporter/server)), which answers with your code if
  that email made a donation. The server only knows the emails donors gave Ko-fi or Buy Me a Coffee; ValTrainer stores
  nothing but the code.

## Troubleshooting

- **The game won't start or the screen stays black:** use the Start menu shortcut **"ValTrainer (safe graphics)"**, or
  run `ValTrainer.exe --rendering-method gl_compatibility` or `ValTrainer.exe --rendering-driver d3d12`.
- In compatibility mode the **first start can freeze for up to about 30 s** while shaders compile; later starts are fast.
- **Where things are:** settings and stats are in `%APPDATA%\ValTrainer`; logs are in
  `%APPDATA%\Godot\app_userdata\ValTrainer\logs`. Settings → About has buttons to open both and to copy your system
  info for a bug report.
- A damaged settings or stats file is kept as `*.corrupt` and the app starts fresh.
- Numbers always use "." as the decimal point, regardless of Windows region settings.
- Still stuck? Press **REPORT A BUG** on the menu (it adds your system info and the end of the log for you), or
  [open a GitHub issue](https://github.com/idoraz1/ValTrainer/issues/new/choose) and attach `godot.log`.

## Building from source

ValTrainer is built with the [Godot Engine](https://godotengine.org) 4.7 (.NET / C#). You need Godot 4.7.2 .NET and the
.NET 8 SDK. [CONTRIBUTING.md](CONTRIBUTING.md) explains how to build, run, test and export it, the dev flags, the
project layout and the release process.

## Roadmap and feature requests

- Ideas and plans: [open feature requests](https://github.com/idoraz1/ValTrainer/issues?q=is%3Aissue+is%3Aopen+label%3Afeature).
  Give the ones you want a 👍.
- Suggest a drill or feature, or report a bug: [new issue](https://github.com/idoraz1/ValTrainer/issues/new/choose).
  Or post it in the [Discord](https://discord.gg/Y6UKUX89C8) (#bug-reports, #suggestions, #help).
- What changed in each version: [CHANGELOG.md](CHANGELOG.md).
- Support development: [Buy Me a Coffee](https://buymeacoffee.com/idoraz1) or [Ko-fi](https://ko-fi.com/idoraz1). In the app,
  the menu's SUPPORT VALTRAINER button opens the same links; its occasional reminder can be turned off in Settings → About.

## License, credits and legal

Copyright (C) 2026 ValTrainer contributors.

ValTrainer is free software: you can redistribute it and/or modify it under the terms of the
**GNU General Public License, version 3 or (at your option) any later version** (SPDX: `GPL-3.0-or-later`). See
[LICENSE](LICENSE). It is distributed in the hope that it will be useful, but without any warranty.

Weapon recoil and spread data: [valorant.gs](https://valorant.gs), read from VALORANT's game files and used with credit
under its terms.

All 3D models, textures, skies and recorded sounds are CC0 (public domain); see
[`ValTrainerGodot/CREDITS.md`](ValTrainerGodot/CREDITS.md). Synthesized sounds and procedural effects are original.
The Godot Engine and the bundled .NET runtime are MIT-licensed. CC0 and MIT are both compatible with the GPL; the
installer and the portable zip include their license notices in `THIRD-PARTY-NOTICES.txt`.

ValTrainer uses no Riot art, audio or models, because Riot's fan policy forbids its IP in games and apps. ValTrainer is
fan-made and is not endorsed by or affiliated with Riot Games. VALORANT and its agent and map names are trademarks of
Riot Games, Inc.
