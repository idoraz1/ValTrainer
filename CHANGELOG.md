# Changelog

All notable changes to ValTrainer are listed here, newest first.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and ValTrainer uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). CONTRIBUTING.md explains what counts as a major, minor
or patch change. Add every change under **Unreleased**; `tools\version.ps1` turns that section into the next version.

## [Unreleased]

### Added
- Shooting through walls on the maps. Wooden crates let every gun through, thin stone walls stop pistols like the Classic, and metal containers only give way to the strongest guns (Sheriff, Guardian, Operator, Ares, Odin). Thick walls and floors stop everything. An enemy behind a wall takes less damage, and less the thicker the wall is. A bullet hole without sparks means your shot went through. How thick a wall may be and how much damage is lost are our own estimates, because Riot doesn't publish them. The training rooms haven't changed.
- Ropes you can climb, first on Icebox in front of Top Site. Walk into the rope or touch it in the air to take hold, climb with forward and back, jump to let go, and keep moving toward the ledge at the top to step off. Climbing is as fast as running with an Operator and can be heard unless you hold walk. Every gun has its own accuracy on a rope, like in VALORANT.

### Changed
- The maps have a warmer look: dark corners are easier to read, and sunlit walls are a little warmer against cooler shade. It costs no measurable FPS.
- Ascent A Site is rebuilt as a real little town: houses, balconies, crates, plants and warm light instead of plain boxes. Every Ascent drill plays on it. Runs you recorded on the old Ascent can't be replayed in Rewind any more; your scores stay.
- Bind's Hookah and B Site are rebuilt the same way: a desert market town with carved doors, tiles and domes. The window works like in VALORANT: jump onto the sill, drop onto the site, and climb back in over the box under it. Old Bind recordings can't be replayed in Rewind any more; your scores stay.
- Haven's C Long and C Site are rebuilt too: a stone monastery under snowy mountains, with the Lobby and its gate, Cubby, Plat, Logs, C Link, the Garage and C Window. From the Garage you climb the boxes and go through C Window with normal jumps, and Plat takes two. Old Haven recordings can't be replayed in Rewind any more; your scores stay.
- Icebox's B Main and B Site are rebuilt as well: a snowy harbour in a fjord, with Green, Yellow, Top Site and its bridge, Hall, Kitchen, Snowman, Orange and the Hut. Old Icebox recordings can't be replayed in Rewind any more; your scores stay.
- Anchor on Bind: the attackers jump out of the Hookah window onto the site and plant there, with the same jump you have. Sound Lock on Bind has them come from Hookah, Hall, Elbow and Garden, and you hear them land.
- Deathmatch on Bind is now played on the site, Hall, Elbow, Garden and B Long instead of only Hookah and B Short, so it is more than twice as big, with 4 bots instead of 2.
- You jump higher: 1.12 m instead of 0.90 m, so the 1 m steps and boxes on the maps take one normal jump. A jump still lasts 0.71 s, as in VALORANT. Riot does not publish the height, so this one is an estimate.

### Fixed
- Low graphics: guns are no longer almost black in the shade. They catch the light of the sky, close to how they look on High, and it costs no measurable FPS.
- Low and Medium graphics: sunlit floors no longer show thin dotted stripes.
- Screen sharing (reported on Discord): Settings → Display mode now says what to do when your stream freezes or lags: use Windowed Fullscreen. 4:3 stretched works there too.

## [1.29.0] - 2026-12-26

### Added
- Crouch Peek, a new movement drill (suggested on Discord): an enemy holds the corner at your head height. Swing out and crouch the moment you show, so his shot goes over you, then stop and kill him before he aims down. Every peek tells you if you crouched in time, too late, too early or not at all, how fast you got the kill, and how many headshots you ducked (shots that would have hit you standing). From Rookie to Pro he shoots sooner and brings his aim down faster.
- A Clean room theme (suggested on Discord), free from the start: flat walls, floor and sky with no lines, logos or scenery, so only the targets stand out. Settings → Graphics → Room theme.
- Longer drills (suggested on Discord): the drill length in the pause menu now also goes to 1.5×, 2× and 3×. Long runs are practice, so they are not saved to your bests.
- More mouse DPI values in Settings (suggested on Discord): the arrows now go up to 8000, and you can type any value you use.
- Type your own mouse polling rate, in the pause menu and in Settings: click the value, type the Hz (for example 500 or 8k) and press Enter. The arrows still step through the common rates.
- 1v3 Clutch on a map: choose the training room, any of the 11 maps or a random one in the drill's preview (Where, or P). On a map you hold a post-plant next to the spike, and many enemies step out from a corner, a box or a doorway. Same three parts, same difficulty levels.
- Change the room theme from a drill's preview (T): the live preview shows it right away.

### Changed
- Drill previews open at once: what the first one needs is loaded during the loading screen now, so starting the app takes a little longer (most of all the first start after an update) and the first preview shows about four times sooner.
- Reloading is safe now (suggested on Discord): in Strafe Bots, Peek Practice, Operator, Long-Range Taps, Sheriff One-Taps and Counter-Strafe, the next enemy waits until you have finished your reload.
- The "How did your first match after Lock-In go?" card also appears on the Lock-In end screen when you come back from your match, and it stays until you answer or skip it.
- Long tips during a drill now fit on the screen: the headline on top, what to do under it, and more time to read them.
- Clearer supporter wording in Settings → About and the Support panel: a supporter code unlocks cosmetics only (every skin and room theme, new ones too). Nothing changes in what it unlocks: every drill, difficulty and coach feature has always been free for everyone, and every cosmetic can still be earned by playing.

## [1.28.0] - 2026-12-18

### Added
- Playlists: build your own drill routines (2 to 15 drills in any order, from every category including the agent drills, with a length for deathmatch) on the new PLAYLISTS tab next to LOCK-IN, play them back to back with the same drill cards and results as a Lock-In, and share them with a short code that starts with VT- (paste a friend's code to add it; nothing starts until you press PLAY). Two example playlists are included.
- Pick your resolution in Settings → Display (suggested on Discord): keep VALORANT's, or choose one of the common resolutions your monitor supports, including 4:3 and 16:10 ones like 1280×960, 1440×1080 and 1680×1050. In fullscreen, a resolution smaller than your monitor is stretched to fill the screen like VALORANT's stretched res, or shown with black bars when Letterbox is on (a new setting next to it, also VALORANT's by default). Your crosshair, HUD and sensitivity work the same at every resolution. A 4:3 or other resolution set in VALORANT is now used in fullscreen too.
- 1v3 Clutch, a new aim drill (suggested on Discord): each round you track an enemy who strafes left and right in front of you (hold Mouse 1 on him), then flick to one who pops up 60–120° to your side and a last one 150–180° behind you, and tap them. It plays in a walled site room with the spike planted at your feet. Every flick is graded as a snap (a fast turn that covers most of the distance, then a small correction), a glide (a slow, steady turn you steer all the way in) or an overflick, right under your crosshair as it happens, so you can feel the difference between tracking and flicking. The results show your time on target, your wide and 180 flicks (hits and time to kill) and how many snaps, glides and overflicks you made, and the coach flags gliding when it keeps happening.

### Fixed
- Sens Finder: the small red heads of the micro-adjustment test sometimes appeared on the floor or under it (reported on Discord), so you couldn't see or hit them. They were allowed a little too far below the crosshair for their distance. Every head now appears fully above the floor, standing or crouched.

## [1.27.0] - 2026-12-06

### Added
- Ceramic, a new free Core skin: glossy white ceramic with red enamel lines on a graphite frame. On the Vandal and Phantom it's a full 3D model of its own; on every other gun it's a white-and-graphite finish with a red seam.

## [1.26.0] - 2026-12-06

### Added
- Drill length in the pause menu (suggested on Discord): play timed drills at full length, 1/2, 1/3 or 1/4. Short runs still get a score and the coach review, but they're practice: they don't count for your personal bests or stats, because a 15-second score can't be compared with a full minute. Warm-up routines keep their own lengths.

### Changed
- The coach no longer marks you down for not counter-strafing (suggested on Discord). In VALORANT, letting go of the keys stops you almost as fast, so the movement grade now looks at what matters: whether you stop before you shoot, and how long your stops take. The Counter-Strafe drill now just asks you to stop, either way, before you shoot.

### Fixed
- The Operator and Marshal sometimes didn't fire (reported on Discord): right-clicking while the bolt was still cycling brought the scope back up, so the gun looked ready but the click did nothing. The scope now comes up when the gun can fire again.

## [1.25.2] - 2026-12-03

### Added
- A loading screen when ValTrainer starts, with a progress bar and a percentage, instead of an empty blue window for a moment while it loads your settings, your VALORANT import and the menu.

### Changed
- The website moved to [valtrainer.dev](https://valtrainer.dev/); the app's links point there now (the old address still redirects).

## [1.25.1] - 2026-12-02

### Changed
- Fairer spray control grades in the coach (suggested on Discord). We checked the game's recoil data: the upward climb is fixed and big (the Vandal climbs 7.6° by its 8th bullet, while its random spread is only 1°), so pulling down is a real skill and stays in the coach. The sideways drift picks its side at random, though, and every bullet also lands somewhere random in the gun's spread, which nobody can control. So the coach now:
  - takes the gun's own random spread out of the sideways score, so it only counts drift you could have countered (before, even a perfect hand scored 0.3° sideways and could never reach Radiant);
  - weighs the pull-down more (how high or low your spray lands and how early you start pulling) and the sideways drift less;
  - grades bullets 4–10 instead of 4–15, the length people actually spray in VALORANT.

  Spray grades move up a little for most players; late pull-downs still grade low.

## [1.25.0] - 2026-11-30

### Added
- Viper's Pit, a new Viper drill (suggested on Discord): hold the spike inside Viper's ultimate while defenders retake. A huge toxic cloud covers the site, and everyone in it sees only about 8 m, so they can't see you from outside and every fight is close and sudden: wait in the gas and let them walk into your crosshair. Defenders in the cloud lose health over time (down to 100). One more defender pushes than in Post-Plant. Stay out of the cloud for 8 s and it collapses. It plays like Post-Plant on the real map sites, and the results add your kills inside the Pit, the rounds you kept it up and your average kill distance. Find it on Viper's page in Agents (her X ability). The cloud's size, how far you see in it and the toxin are our own approximations, not measured from the game.

## [1.24.0] - 2026-11-27

### Changed
- Counter-strafing now stops you as fast as in VALORANT (suggested on Discord): tapping the opposite key stops you in about 0.10 s instead of 0.15 s, so you can shoot accurately about 25 ms sooner after a counter-strafe. Measured from real VALORANT footage; just letting go of the keys and getting up to speed were already a match and didn't change. Bots strafe by the same rules. The coach's stop-time targets moved down to match.
- Recoil and spread now use the real per-gun curves (suggested on Discord). Every gun's spray pattern, bullet spread, recovery and tap efficiency now come from VALORANT's game files, as published by [valorant.gs](https://valorant.gs), instead of our estimates. The biggest change: sprays climb much harder and sooner. The Vandal now kicks up 7.6° by its 8th bullet and then bounces around 8°, drifting 2° to the side and wobbling left and right (before: 4.5°, reached later). The Phantom climbs to about 6.5–7°, the Spectre to 5.4°, and the Odin and Ares keep climbing over the whole magazine. Pistols and the Sheriff kick less but have no sideways recoil, and their spread grows faster when you spam (Sheriff: 0.25° → 1.1° → 2.75°). Aiming down sights now also cuts the Vandal, Phantom, Warden and Odin recoil by 30%, with the game's aimed spread. Shooting while walking is less accurate, like in VALORANT: 3° as soon as you leave the accurate speed, up to almost 5° at walking speed with a rifle. Running and crouching multipliers and jump inaccuracy follow the files too (Phantom and Bulldog 13° in the air). How we read the numbers and every gun's before and after are in docs/research/recoil-1.24.md. Chamber's guns aren't in the data and are unchanged. The Judge's kick was measured from real Range footage instead: each shot kicks about 2° and settles before the next, with no climb and no sideways drift, like in VALORANT.

### Fixed
- Bots could shoot you the moment you swung, before you could see them. A bot standing back from a corner could see your shoulder while none of it was on your screen yet, and it started reacting right then, so by the time it appeared it had already reacted. Bots now only start reacting once you could see some of them too, in every drill with bots. Bots also no longer snap straight onto your head when they pre-aim your spot or you re-peek them: their crosshair is always a little off, so they need a small adjustment like a human, and no bot reacts faster than a human can (150 ms at Pro, more at the lower difficulties; a re-peek used to get as fast as 70 ms). Against a Pro (Radiant) bot, the time from it appearing on your screen to its first shot now always takes more than 150 ms and usually 210 to 310 ms (it could be as little as 20 to 70 ms before). Bots that already see you standing in the open kill you as fast as before (reported on Discord).

## [1.23.0] - 2026-11-24

### Added
- Mouse DPI and polling rate in the ESC menu, and setups in your sens history. The ESC menu now has your mouse DPI (type it or use the arrows) next to the sensitivity, plus your polling rate (125 to 8000 Hz, or not set), so you can change them mid-training without going to Settings. The polling rate is also in Settings, next to the DPI. ValTrainer can't read either from your mouse, so set them to what your mouse software uses. Every run now remembers both, and the coach's YOUR SENS HISTORY tab gets COMPARE BY: SENS, DPI, POLLING RATE or FULL SETUP (sens + DPI + polling rate together), with the same fair comparison as before. Runs played without a polling rate set are shown as unknown and never named best (suggested on Discord).
- Strafe Jump, a new movement drill: cross an open gap that an enemy rifler is holding, from cover to cover, again and again. Get to full speed while you're still in cover, run (or jump at the edge) across at full speed and keep holding the key through the landing. Walk, crouch, stop or let go of the key in the air and you're slow in his sightline. Each crossing is graded on how long he saw you, the speed you kept and your landing, with a tip for what went wrong. The defender reacts and aims by the difficulty you pick: a slow crossing that a Rookie (Iron–Bronze) misses gets you killed by a Pro (Radiant). The results show which crossings you survived, jumping or running. Honest note: VALORANT has no Counter-Strike-style bunny hop, so jumping or strafing in the air never makes you faster than running; the drill teaches keeping your speed, not gaining it. With a minimap, and recorded for the coach and 3D Rewind like the other movement drills (suggested on Discord).
- Room themes for the training rooms (the aim, Aim+ and movement drills): pick a look in Settings → Graphics → Room theme. DARK (dark grey walls, a night sky and a dim moon instead of the bright sun, so nothing burns your eyes) and DEFAULT (today's bright range) are free. Six more unlock as you level up by training: HIGH CONTRAST (level 3), MIDNIGHT (5), CONCRETE (8), SUNSET (11), DESERT (15) and NEON GRID (20). Click the setting to see every theme with a preview and the level it needs. Targets stay easy to see in every theme: in the dark rooms they get a light body with your enemy-colour outline. The maps keep their own look. Cosmetic only (suggested on Discord).

## [1.22.0] - 2026-11-22

### Added
- Your sens history, in the coach's Sensitivity panel: if you change your sensitivity between sessions, the new YOUR SENS HISTORY tab shows which sens you actually score best with. Each sens gets its runs, drills, score vs your average, accuracy and kill time. The comparison is fair: a drill is only compared with your own runs of the same drill, difficulty and gun, and sens within 2% of each other (or the same cm/360 after a DPI change) count as one. It names a best sens only once each sens has at least 10 runs over 3 drills and the difference is too big to be luck. Otherwise it says there's no clear difference yet, or how many more drills to play at a sens. If you've only played one sens so far, it points you to the Sens Finder (suggested on Discord).
- Sens Finder: Compare 2 sens. Got two sensitivities you like and can't decide? Shoot COMPARE 2 SENS on the Sens Finder's start screen, enter both (shoot a value and type it, or use the − / + cards) and play 8 short blind rounds of flicks, micro-adjustments and tracking. You only see Setting A and Setting B, in a random order. The result tells you which sens you aimed better with, by how much and how sure that is, or that there was no clear difference. It splits it up into flicks, micro-adjustments and tracking, shows the eDPI and cm/360 of both, and gives you the midpoint between them: if both feel fine and neither wins clearly, that's a reasonable middle to settle on. ValTrainer remembers the two values for next time. The normal Sens Finder works exactly as before (suggested on Discord).

## [1.21.0] - 2026-11-17

### Added
- Summit, VALORANT's newest map (suggested on Discord): B Lobby → B Main → B Site at true scale, traced from the official minimap, in Site Clear, Deathmatch, Post-Plant, Retake, Site Anchor and the agent drills. Defenders hold Close box, Close left, Boxes, Corner, the pillar cubby, B Drop, Gym door, B Link and the B Tower high ground. Heights are estimates, the B Wall stays open (dropping the walls isn't in ValTrainer) and the rope up to B Tower isn't modelled.
- A minimap in Jump Peek and Jiggle Peek (suggested on Discord), in the top-left corner like in VALORANT, so you get used to glancing at it while you peek. It shows the walls and boxes, you as an arrow with your field of view, and the Operator as a red dot only while you can see him or right after he fires or you hit him, then the dot fades where you last saw him. It turns with your view by default; pick FIXED (north up, whole area) in Settings → Gameplay → Minimap. Turn it off per drill in the drill preview (M). It's drawn from ValTrainer's own level shapes, not Riot's map art.
- Two maps from the current competitive pool (suggested on Discord), in the map picker and every map drill (Site Clear, Deathmatch, Post-Plant, Retake, Site Anchor and the agent drills):
  - **Lotus, A Main → A Site:** up the roots out of A Lobby, past the Rubble in A Main, then onto A Site through Main or through the rotating A Door and the Tree room. Defenders hold the Stairs, Top, the Drop ledge, the Hut, Default, Back site and Tree. The rotating door stands still in its open position, and the breakable wall to A Link stays shut.
  - **Corrode, B Main → B Site:** down B Lobby, along B Main and out of the Main pocket onto B Site, with the salt machine, the raised platform, B Link, B Elbow and B Tower looking down on the site.
  Both are traced at true scale from the official minimaps, like the other maps. Heights and props are close approximations, not exact copies.
- Two new maps from VALORANT's current map pool (suggested on Discord), for every map drill (Site Clear, Retake, Post-plant, Anchor, Deathmatch and the agent drills):
  - **Abyss, B Main → B Site:** push from B Lobby through B Main onto B Site, with B Tower above you, B Nest, and B Danger, the ledge across the gap. Abyss has no outer walls: if you fall off the edge, you die.
  - **Sunset, A Main → A Site:** walk up A Main from A Lobby and swing onto A Site past the Site box, Default, A Alley, A Link and Back site.
  Both are true to scale, traced from the official minimaps. The heights are estimates.

### Changed
- Footsteps you can locate by ear (suggested on Discord). Enemy footsteps are new: a sharp, hard running step with a low thump, like on VALORANT's concrete and tile, alternating left and right foot, never twice exactly the same. They change with what the enemy runs on: concrete, tile, metal walkways and containers, wooden crates, snow and sand. Each step now comes from the enemy's feet with much clearer direction: a step on your left is clearly in your left ear, and a step behind you sounds duller than one in front. Distance is easier to read: near steps are crisp, far ones duller, a little roomier and quieter, and they fade out at about 40 m, like in VALORANT. Steps behind a wall sound muffled. Walking and crouching are still silent. This works everywhere enemies run: Deathmatch, Sound Lock, Site Anchor, Peek Mix and the other bot drills. Your own steps use the new sounds too. Headphones give the best direction.
- Jump Peek now teaches the jump peek itself (suggested on Discord). Every jump from the corner is judged when you land: a clean jump peek means you saw the Operator (or already knew where he was), landed back behind the corner, and didn't shoot in the air. You get a banner telling you what went right or wrong (landed in the open, shot in the air, or saw nothing), a "Clean jump peeks" count on screen and on the results screen. The drill preview's demo now shows a proper jump peek: a running start, the jump right at the corner's edge, and the opposite key in the air. Jumping, landing inaccuracy and stopping already matched VALORANT's numbers and are unchanged; the details are in docs/research/minimap-jumppeek-1.21.md.

### Fixed
- You could slip through walls and buildings, or drop into the floor, mostly on Breeze but on most maps. When you were already brushing a long wall, a frame could push you to the far end of it, right into the building behind. Fast moves (dashes, blasts, a stutter) could also skip through thin railings. Movement now pushes you out the shortest way and splits fast moves into small steps. Running, jumping and counter-strafing feel exactly the same as before. A new check drives bodies around every map for millions of frames, with random keys, jumps, frame spikes and dashes, and none of them ends up inside a wall.
- Gaps between objects: closed 52 thin see-through slits on 9 maps, between crates and walls and between some buildings. They were too narrow to walk through, but you could see, and be seen, through them. On Breeze, these were the crate stack by the A Main exit, the Chop Shop door frame and the stairs.

## [1.20.0] - 2026-11-16

### Added
- Microshot Dense (suggested on Discord): a new Aim drill with two small heads on screen at once, close together. Hit one and it reappears right next to the other, so every shot is a tiny, precise correction at speed. Higher tiers bring smaller gaps and farther heads. Accidental double-clicks are forgiven, like in Microshot and Gridshot.
- Unlimited ammo (suggested on Discord): drills with real magazines (the bot drills, Sheriff One-Taps, the peek drills, Operator and more) get an AMMO row in their preview. Press U or click it to play without reloads; ValTrainer remembers it per drill. These runs still get a score and a coach review but don't count for your personal bests, because skipping reloads makes scores incomparable. The spray drills keep their real magazine: the magazine is the spray.
- Settings → Graphics → Renderer: pick Vulkan, DirectX 12 or OpenGL (safe graphics), or leave it on Auto. It applies when you restart ValTrainer.
- Sens Finder: aiming style and mousepad (suggested on Discord). Its start screen is now a set of cards you shoot to choose. HOW DO YOU AIM? shows Wrist, Hybrid and Arm, each with an animated drawing of what moves and where it pivots. YOUR MOUSEPAD shows Small, Medium, Large and Extended pads drawn to scale next to the same keyboard and mouse, so you can compare with your desk (or pick Not sure). The micro test, the short test and START are cards too. The test then only tries sensitivities that suit you: wrist aimers get a higher-sens range that fits a comfortable wrist turn, arm aimers a lower one, and a 180° turn always fits on your pad. The result says what was searched, e.g. "Wrist aimer · 32 cm pad: searched 15–40 cm/360". ValTrainer remembers your choices. If you leave them on Hybrid and Not sure, the test works exactly as before.
- Hush, the new Duelist (suggested on Discord), on the Agents screen with two signature drills played with her own abilities on your VALORANT keybinds:
  - **Mobility Entry (Hush):** Flow (C) drops an anchor where you aim and pulls you to it, even up onto a ledge, for an off-angle entry. Displacement (E) drags defenders out of cover toward its blast and concusses anyone who slams into a wall or another player. LMB throws it, RMB sticks it to a wall, and the key again sends it toward your crosshair.
  - **Flash & Peek (Hush):** throw Flashbulb (Q) and redirect it toward your crosshair in flight (or stick it to a wall and launch it later), then swing while the defenders are blind.

  Riot has only published the inputs, Displacement's reset every two kills and the 8-point ultimate. Every distance, speed and time here (Flow's 15 m reach, 0.4 s delay and 18 m/s, the 7 m pull, the flash's 2 s blind and so on) is an estimate, and will be updated when real values are known. Her sounds and effects are ValTrainer's own. Suspension and Telekinesis are listed, but don't have a drill.

### Changed
- Best badge per difficulty (suggested on Discord): the drill cards and the drill preview now show the best badge you earned at the difficulty you have selected, next to your best score at that difficulty. Before, they showed your best badge from any difficulty, so a badge from an easy tier also showed on Radiant.

### Fixed
- ValTrainer closing by itself as soon as a bot appeared on some laptops with Intel graphics (reported on Discord). That was the graphics driver crashing on Vulkan. Now, if ValTrainer didn't close normally last time, it restarts on DirectX 12 and says so on the menu, and if DirectX 12 crashes too, it switches to OpenGL. You can change it back in Settings → Graphics → Renderer. If you're affected on 1.19.0, start ValTrainer with the "ValTrainer (safe graphics)" shortcut in the Start menu until you update.

## [1.19.0] - 2026-11-12

### Added
- Gun skins (suggested on Discord): 15 original skin lines made for ValTrainer, in three tiers:
  - **Core** (5 lines, free from the start): Carbon Weave, Desert Camo, Anodized Teal, Damascus Steel and Two-Tone Polymer. A finish only.
  - **Signature** (7 lines): Glasswork, Thunderhead, Basalt, Oscilloscope, Rally, Frostbite and Hive. One level with everything except animation, a finisher and a special reload: the skin's own gun sounds, hit and headshot sounds, kill sounds, muzzle flash, tracers and impacts, a kill effect, a kill banner and an inspect flourish.
  - **Apex** (Foundry, Aurora, Orrery): 5 levels and 3 colour variants each. Level 2 animates the finish, level 3 adds the sounds and effects, level 4 an inspect flourish, a special reload and a kill banner, and level 5 a finisher and a kill counter on the gun. On the **Vandal and Phantom** the Apex skins are detailed 3D models of their own, held and framed like in VALORANT.
  Open the collection from SKINS on the main menu, the gun picker, Settings → General, or K in a drill's preview. Each line has a level track, its variants and what you need to unlock each part; TURNTABLE, IN HAND and SHOWCASE (a small range where a dummy is shot) preview it, with INSPECT (Y) and RELOAD (R). Pick a skin, level and variant per gun or for every gun. Settings → SKIN EFFECTS turns skin sounds, kill effects (off / gun only / full), finishers and the kill counter on or off and sets their volume; **Classic hit sounds** keeps the factory body and headshot sounds on every skin. Kill effects and finishers only play for your own kills during a run, and finishers follow VALORANT's rule: only on the kill that wins the round (Retake and the other round-based drills). Skins are cosmetic: bots, scores, stats and replays aren't affected. They're not VALORANT skins: Riot's skins, sounds and effects can't be used.
- Inspect your gun (press Y, rebindable on the KEYBINDS tab), like in VALORANT. Firing, aiming, reloading, switching or sprinting cancels it. Skins with an inspect flourish add their own effect and sound.
- Supporter codes: as a thank-you, people who donate on Ko-fi or Buy Me a Coffee get every skin, level and variant at once, including skins added later. In Settings → About → **Get my code**, enter the email you donated with and press GET (or paste a code you were given). Codes are checked offline; skins can still be earned by playing.
- Progression (to make training count): your training earns XP and levels, and stars for real improvement (new personal bests and badge rank-ups). Three daily and three weekly challenges come with one reroll a day. A weekly streak has rest tokens, so missing a week doesn't reset it. Levels, stars and coach rank-ups unlock the skins. Signature and Apex skins need real improvement, not just time: the higher Apex levels also need badge and coach rank-ups. The main menu shows your level, XP and today's challenges, and a new Progress screen shows challenges, your streak, the next unlocks and the level track. The results screen shows the XP a run earned and why. The training you've already done counts: on the first start, ValTrainer credits your past runs, PBs, badges and Lock-Ins. Progression only reads your runs; it never changes scores.
- Crosshair switcher (suggested on Discord): scroll through all the crosshair profiles saved in your VALORANT, plus crosshair codes you save in ValTrainer, like in the game. Use ◀ ▶ (or the mouse wheel over the preview) on the main menu, the pause menu and Settings, or press , and . in a drill (change them on the KEYBINDS tab). Settings can now keep up to 20 crosshair codes: paste a code to add it, then rename, copy, reorder or delete it. Nothing changes until you pick a different crosshair. ValTrainer reads the profiles VALORANT last saved on this PC; if your profiles live only in Riot's cloud, you'll see just your current crosshair.
- A short Sens Finder test (suggested on Discord): press Q on its start screen to switch to a test that takes about half the time (3 steps and lighter rounds instead of 5). It runs the same blind A/B rounds, with a slightly wider margin on the result. ValTrainer remembers your choice.
- Languages (suggested on Discord): ValTrainer is now in English, French, Spanish, Portuguese (Brazil) and German. Pick one at the top of Settings → General, or leave it on Auto to follow your VALORANT language. The translations are machine-made for now; corrections are welcome (see CONTRIBUTING.md).

### Fixed
- The coach's rank estimate was too high (reported by a player). Easy drills inflated it: crosshair placement now counts each drill's own conditions (peek and jiggle drills no longer count as perfect placement), movement habits only come from drills that don't tell you how to move, the spray tables are stricter, and the estimate leans on your core aim skills. The likely range is wider and says how much data it's based on, and the coach notes that it rates aim only: your rank also depends on game sense, utility and teamwork. You can now enter your VALORANT rank on the Profile screen to see whether your aim is ahead of or behind it and what to train. Your rank stays on this PC. Players who want to help tune the coach can copy one anonymous line (rank and skill numbers, no names) to share on Discord.
- Your gun is reloaded when you respawn (reported on Discord). Before, a drill could bring you back with the magazine you died with, or mid-reload, in Strafe Duels, Peek Duels, Site Clear, Flash Dodge, Anchor, Sound Lock, Post-plant, Retake, Jump Peek, Jiggle Peek, Smoke Execute, Mobility Entry, Flash Peek and Recon. A new duel or rep in Strafe Duels, Peek Duels and Sound Lock also starts with a full magazine. Drills where reloading is part of the practice (Sheriff One-Taps, the spray drills) are unchanged.
- An accidental double-click no longer counts as a miss in Spidershot, Gridshot and Head Flicks (reported on Discord). A shot within 150 ms of a hit, too soon to be aimed at the next target, is ignored when it misses: it doesn't lower your accuracy or score, and the coach and the Rewind leave it out. The results screen shows how many were ignored.
- The Rewind's reload bar now shows partial reloads and one-round-at-a-time reloads (Bucky, Marshal) correctly.

## [1.18.0] - 2026-10-31

### Added
- Every gun in VALORANT (suggested on Discord and GitHub): Classic, Shorty, Frenzy, Ghost, Sheriff, Bandit, Stinger, Spectre, Bucky, Judge, Bulldog, Guardian, Phantom, Vandal, Marshal, Outlaw, Operator, Ares, Odin and Warden. Each one uses VALORANT's numbers (fire rate, magazine, reload, damage by range, first-shot accuracy, spread, movement accuracy, run speed) and plays like it:
  - Shotguns fire pellets (Shorty 15, Bucky 15, Judge 12). A shot counts as one shot in the drills, and every pellet that hits does its own damage. Shorty and Bucky pellets stop at 50 m.
  - The Classic's right click fires its 3-pellet blast, and the Bucky's right click fires a canister that splits into pellets after 7.5 m.
  - The Stinger fires 4-round bursts and the Bulldog 3-round bursts when you aim.
  - The Odin's fire rate winds up from 12 to 15.6 rounds per second from the hip (aiming skips the wind-up).
  - The Operator, Marshal and Outlaw have their scopes. The Operator has a second zoom (5×) with toggle scope. The Marshal and Operator drop the scope after each shot. The Outlaw's second shot is less accurate. The Marshal and Bucky reload one round at a time, and pulling the trigger stops the reload.
  - Each gun has its own model, sounds (shot, reload, the Bucky's pump, the Odin's spin) and aim-down-sights view. The Sheriff is now a revolver.
- Pick your gun before a drill: a WEAPON row in the drill preview (click it or press B) opens a buy menu with every gun the drill allows. Your pick is remembered per drill, and Settings has a "Preferred gun" for every drill. Drills built around one gun keep it (Sheriff One-Taps, the spray drills, the Operator drill offers only snipers), and target drills leave out shotguns. Drills on a VALORANT map now open the preview too (without the live demo), so you can pick a gun there. You can also open the buy menu mid-drill with VALORANT's buy-menu key (B by default, also from the pause menu): picking a gun restarts the run with it (free play just swaps the gun), and closing it without a change carries on where you were. In Deathmatch the match keeps going, as in VALORANT: the new gun comes out when you next respawn, and the match is saved under the gun you held longest.
- Best scores per gun. The results and the drill preview show your best with the gun you used, and the Stats screen can filter by gun. Badges and the coach's rank estimate count runs with the drill's own gun (the Vandal and Phantom count for each other); runs with other guns still get a score, a best and a coach review, marked "unrated".

### Changed
- Deathmatch spawns work like VALORANT's (reported on Discord): you spawn out of every enemy's sight (also one step out), far from where you died, with your back to cover and facing the fight, and never on top of walls or ledges. Spawn protection lasts 3 s and ends when you fire or move. Bots no longer know where you are when they respawn; they hear your shots within about 25 m or when they can see you.
- Deathmatch bots move like players (reported on Discord): they strafe and counter-strafe in fights, shooting only once they've stopped (Veteran and up), speed up and brake like you do, peek corners (wide, short, crouch and jiggle peeks by difficulty), and keep away from walls instead of hugging them. They carry a Vandal or a Phantom.
- Bind's deathmatch has 2 bots instead of 3 (the area is small).
- The Operator's movement accuracy matches VALORANT (it was too forgiving), and the Sheriff and Operator are more accurate crouched, as in VALORANT.

### Not done (and why)
- The guns are made from free (CC0) models and real recordings that sound and look close; Riot's models and sounds can't be used.
- Riot doesn't publish recoil patterns, so the new guns' sprays are reconstructed from Riot's documented rules and are estimates, as are a few timings (how long the Odin takes to wind up, some recovery times). There are no wallbangs yet.
- Deathmatch bots holding a Phantom still show the Vandal-style model.

## [1.17.0] - 2026-10-24

### Added
- Sheriff One-Taps (suggested on Discord): a Sheriff drill. Enemies appear at close, mid and long range, some peeking from pillars. A headshot kills in one tap up to 30 m; past 30 m it does 145 damage to a 150 HP enemy, so you need a second tap, and the drill tells you so. Shots fired before the Sheriff has recovered count as spammed and score nothing. A ring around the crosshair shows the recovery. Results show your one-tap %, headshot %, time to kill and spammed shots. It uses VALORANT's Sheriff numbers (damage by range, fire rate, spread).
- Strafe Duels (suggested on Discord): like Counter-Strafe, but the enemy moves like a real player. Bots switch between long strafes, short ADAD micro-strafes, crouch-strafes, A-crouch-D-crouch, and jiggles, accelerating and braking like you do. They only shoot when they stop, as in VALORANT. You counter-strafe and win the duel. Higher difficulties strafe faster, mix patterns more and shoot sooner after stopping. Results show duels won, time to kill, first-shot accuracy, aim error against a moving enemy, and shots you fired while still moving.
- Keybinds in Settings (suggested on Discord): a new KEYBINDS tab lets you change every bind ValTrainer uses, with a primary and a secondary key per action, including mouse buttons (Mouse 4/5, middle click, wheel). Click a bind and press any key or mouse button; Backspace returns that slot to your VALORANT bind, and RESET ALL TO VALORANT clears every change. Your binds still come from VALORANT by default, and VALORANT itself is never changed. This helps when VALORANT's saved binds on your PC are out of date or don't match what you use.
- Sens Finder micro-adjustments (suggested on Discord): each round now includes tiny targets just off your crosshair, as well as the flicks and tracking. The recommendation weighs all three, and the results say which sensitivity was better for small corrections and which for flicks (for example "your micro-adjustments were cleaner at 0.350, your flicks were faster at 0.386"). Press M on the intro screen to skip it. A full run takes about 16 minutes instead of 13.

## [1.16.0] - 2026-10-18

### Changed
- Movement feels heavier, closer to VALORANT (a player said on Discord that it felt too light and too fast). Your run speed now depends on the gun in hand, using VALORANT's numbers: 5.40 m/s with the Vandal, Phantom or Sheriff, and 5.13 m/s with the Operator (3.69 m/s scoped). Walking, crouching and aiming are slower in proportion, and you're accurate below 27.5% of the gun's run speed, as in VALORANT. Before, every gun ran at the rifle's 5.40 m/s.
- You speed up like in VALORANT: about 0.3 s from standing to full run speed (it was 0.15 s, twice as fast). Stopping and counter-strafing are unchanged (they already matched Riot's own numbers). The Mixed Peeks bots strafe with the same acceleration.
- Jumps last as long as in VALORANT: 0.71 s in the air (it was 0.60 s), with the same height, so the ledges you can reach by jumping and crouch-jumping don't change. Riot doesn't publish these numbers; both were frame-counted from a VALORANT recording.
- The gun bob while running matches your steps: one sway left and right every two steps and one small dip per step, like VALORANT's gun sway. It used to bob more than twice as fast as a footstep, which made running look light and twitchy. The idle sway is unchanged.

### Added
- You hear your own footsteps when you run, quieter than an enemy's. Walking (shift), crouching and jumping are silent, as in VALORANT. Previously the only sound was the landing.

## [1.15.0] - 2026-10-18

### Added
- Free play (suggested on Discord): a FREE PLAY button (or F) next to START in the drill preview. The drill runs with no clock and no score on screen, saves nothing, and starts over by itself when its time is up, so you can just keep shooting. Esc → menu ends it. It's there for every drill the preview can demo (not the map drills, Reaction Test, Sens Finder or Crosshair Finder).
- Gekko's Dizzy in Flash Dodge works like in VALORANT now: she's thrown through the air, forms, hovers for a second, and spits one plasma blast at you if she sees you. Turning away doesn't help: shoot her first (20 HP, any bullet) or get out of her sight. Her blind is a blue goo blob that leaves the edges of your screen visible (1 s, then a 1 s fade).
- Vyse's Arc Rose can be shot during its windup (it breaks without flashing anyone), as in VALORANT.

### Changed
- Flashes look and sound much closer to VALORANT (suggested on Discord). Each agent's blind is now a tinted screen with light rays coming from where the flash popped (so a flash that pops to your side streams in from that side), not a plain white-out. It shrinks as the full blind runs out, and visibility comes back fastest at the start of the fade.
- New sounds for every flash: a throw, a flight sound, a windup that ends exactly on the pop (so you can time your turn by ear, like in VALORANT), a pop of its own per agent, and the "flashed" ring. Gekko's Dizzy has her own set (throw, charge, plasma blast, splat, and a sound when you shoot her).
- Flash timings checked against VALORANT patch 13.08. KAY/O's FLASH/drive flies faster when thrown overhand (18 m/s) and slower underhand (6.3 m/s), and the overhand one pops 0.8 s after it bounces (never later than 1.6 s). Yoru's Blindside flies faster (29 m/s) and stays invisible until it bounces. Skye's Guiding Light pops by itself at the end of its 2 s flight.

### Not done (and why)
- The flashes aren't 1:1 copies of VALORANT. Riot's sounds, images and effects can't be used, so everything is made from scratch to sound and look close. Agent voice lines aren't included at all.
- Some numbers aren't published by Riot, so they're estimates: how fast Phoenix's Curveball flies, how much shorter a flash gets with angle and distance, the short blind when a flash pops behind you, and how fast Dizzy drifts while she hovers.
- Gekko can't pick Dizzy back up as a globule in the drill (she simply disappears), and Reyna's Leer and Fade's Prowler aren't in Flash Dodge: they're nearsights, not flashes.

## [1.14.1] - 2026-10-17

### Changed
- Flash Dodge and Sound Lock start right away again, like the other drills on a VALORANT map. Their preview had to load the whole map a second time, which could be too much for some PCs (a player reported a crash when choosing Flash Dodge).

### Fixed
- Report a bug after a crash: the report now includes the end of the log from the session that crashed (it was only sending the log of the session you restarted into, so the crash itself was missing).

## [1.14.0] - 2026-10-16

### Added
- Drill previews: clicking a drill in the menu opens a preview instead of starting it right away. The drill plays live in it, run by the built-in simulated player (muted): it scopes in with the Operator, sprays the full length your difficulty asks for, counter-strafes, and turns flashes off-screen in Flash Dodge. Next to it: what the drill is, how long it runs, the weapon, which coach skills it trains, your best score, badge and recent runs at the chosen difficulty, and a difficulty picker. START (Space / Enter) plays it, BACK (Esc) goes back. Reaction Test, Sens Finder and Crosshair Finder run on your own reactions and picks, so they show a short note instead of a demo. Map drills (Site Clear, Deathmatch, Post-Plant, Retake, Site Anchor) and the Agents screen's drills still start right away.

### Fixed
- Icebox: the crates beside Yellow now sit against the container. A slit between them let defenders see and shoot through from across B.

## [1.13.0] - 2026-10-16

### Added
- Suggest a feature: a new button in the menu and in Settings › About sends your idea (with an optional category: new drill, agent, map, coach, UI) to #suggestions on the ValTrainer Discord. Only the ValTrainer version goes with it, nothing about your PC. When an update adds it, your post is marked Added.

### Changed
- Settings › Sensitivity: the value between the arrows is now a box you click and type into (Enter). The arrows still step ±0.01 (Shift ±0.001). Typing or an arrow switches to your own sensitivity; "VALORANT" brings back the imported one.
- Pause menu: the sensitivity box can be clicked and typed into during a drill (in 1.12.0 it ignored clicks). Clicking away applies the value, and Esc just stops typing.
- Report a bug: after sending, you're invited to the ValTrainer Discord to follow your report (JOIN DISCORD), and VIEW MY REPORT opens your post. We reply there and mark it Fixed when an update fixes it.

## [1.12.0] - 2026-10-16

### Added
- Type an exact sensitivity: in Settings › Sensitivity ("Type a sensitivity" + SET) or by clicking the number in the pause menu. "0.35" and "0,35" both work.

### Fixed
- Map fixes from a community bug report (thanks VDOW!):
  - **Ascent:** the Heaven Pillar crate sits against the Heaven railing with a second crate on top, and the site's central stack is taller.
  - **Bind:** a jumpable box was added in the back-site corner, and three low boxes are now full height.
  - **Breeze:** the back-site box is flush with the wall and taller, and the A Main exit crate is raised.
  - **Haven:** the Link-exit and Long-exit crates are double height, the C-site logs step up (crouch-jump onto the short pile, then onto the long one), and you can jump through C Window.
  - **Icebox:** a barred tunnel at ground level under B Hall now lets you see and shoot between the site and back site (nobody can walk through), the Orange crates sit against the containers, the B Green hanging container that's gone from the real map was removed, and several crates were adjusted.
  - **Split:** a see-through gap between two walls was closed, along with three more hairline gaps; Icebox had several as well.
- Crates no longer look hollow from eye height. Their tops sat a few centimetres below the rim and read as an open tray.
- Rewind: when a shot hits while the crosshair is still flying, that engagement's reaction / flick / settle / click split no longer comes out in the wrong order.

## [1.11.0] - 2026-10-15

### Added
- Rewind: replay any run from the results screen in the real game graphics: the same map, the bots moving, crouching, shooting and dying as they did, your own camera, gun and crosshair. On top of that you get the aim analysis: a crosshair trail anchored in the world, a ring on the target, every shot, slow motion (0.25×/0.5×) and a 4× close-up. A timeline marks every engagement, kill, death and coach moment. Press V for the 2D aim view. The 3D replay is recorded for new runs (a small file next to each run); older runs open in 2D. A short loading bar shows while the replay world is built.
- Utility (flashes, the spike, smokes, abilities) isn't shown in the 3D replay yet, and replays are silent.
- Rewind recordings clean themselves up. ValTrainer keeps your last 20 runs plus up to 3 examples of each problem the coach still sees, so "Show me" keeps working. It deletes examples of problems you've fixed and anything older than 30 days.
- Target Switch, Operator and Spray Transfer now feed the aim coach:
  - Target Switch: flicks between targets.
  - Operator: crosshair placement while holding the gap.
  - Spray Transfer: vertical spray control; the drag between agents isn't counted as spray error.
- Settings › About › Folders shows the recordings folder, how many runs it holds and their size. OPEN shows the folder; DELETE ALL (click twice) removes every recording. Your stats and coach results are kept.
- The Rewind's side panel breaks each engagement into reaction, flick, settle and click time. It also shows your shot spread around the target, first-bullet accuracy, shots fired while moving, and over/undershoot by flick direction.
- "Show me" on coach problems (results screen and coach profile): jumps straight to the moments of a recent run where the problem happened, e.g. each overshot flick or each time your crosshair was too low. Everything runs offline from your own runs.

### Fixed
- Aim coach accuracy. These fixes also apply to the runs you already played:
  - Sound Lock's time from spotting an enemy to hitting it no longer counts as reaction time. It's a different skill, and one Sound Lock run could rate Reaction as Iron.
  - Flashes in Site Anchor no longer rate the Utility skill. Holding an angle you get flashed by design; Utility is measured in Flash Dodge.
  - Crosshair placement only counts enemies that appear within 60° of your crosshair, in every drill. Some agent and map drills also counted enemies beside or behind you.
  - Mixed Peeks and Sound Lock count only the height of your crosshair, not its side-to-side position, because peeks can come from either side.
- "Crosshair too wide" now recommends drills that measure it: Peek Duels, Site Clear and Site Anchor.

## [1.10.0] - 2026-10-14

### Added
- Mixed Peeks (Movement): hold an angle against short, wide, crouched, double, jiggle, shoulder, walking and repeat peeks with audible approaches and reactive baits. Difficulty sets which peeks appear, how fast and unpredictable they are, and how quickly baits punish; runs feed the aim coach. Contributed by @Widowrasko (#1).
- Drills made by the community show a COMMUNITY tag on their card and credit their creator before the drill starts.

### Fixed
- Jump takeoffs are silent; landing cues distinguish standing jumps, crouch-jump techniques and high drops with a stable impact-speed threshold.
- Bots stop playing footsteps while airborne during jump peeks.

## [1.9.0] - 2026-10-11

### Added

- **Report a bug from inside ValTrainer:** a REPORT A BUG button on the menu (and in Settings → About → Help & feedback) opens a short form: a title, what happened, optional steps and what you expected, and your Discord name if you'd like a reply. SEND posts it to #bug-reports on the ValTrainer Discord together with your version, PC and graphics info, the settings that matter for bugs and the end of the log. The form shows exactly what gets sent, and your Windows user name, PC name and folders are removed first. COPY REPORT copies it to paste anywhere, and OPEN ON GITHUB still opens the GitHub issue form.

## [1.8.0] - 2026-10-09

### Added

- **ValTrainer Discord:** a DISCORD button on the menu and in Settings → About (Help & feedback) opens the invite (https://discord.gg/Y6UKUX89C8): release news, bug reports, suggestions, help and voice chats by rank.

## [1.7.1] - 2026-10-09

### Fixed

- **Peek Duels:** after the bot killed you, you never came back (from the menu and from agent training). You now respawn behind the corner a moment later and the next duel starts.
- **Only one ValTrainer at a time:** opening ValTrainer while it's already running brings the open window to the front (restoring it if it was minimized) instead of starting a second copy.

## [1.7.0] - 2026-10-08

### Added

- **Support ValTrainer:** a SUPPORT VALTRAINER button on the menu and in Settings → About opens [Buy Me a Coffee](https://buymeacoffee.com/idoraz1) or [Ko-fi](https://ko-fi.com/idoraz1) in your browser. A short panel asks once on first launch (after the updates question) and then at most every 14 days; DON'T SHOW AGAIN or Settings → About → Support reminders turns it off. ValTrainer stays free either way, and the panel makes no network requests.

## [1.6.0] - 2026-10-08

### Added

- **Crosshair Finder for every crosshair tab:** pick PRIMARY, ADS or SNIPER. ADS rounds are played aiming down sights with the Vandal; SNIPER tests the scope's centre dot with the Operator. The result changes only the tab you tested and keeps the rest of your profile, and its code turns on Use Advanced Options when VALORANT needs it.
- **See all your crosshairs:** Settings → Crosshair (and the menu, for split profiles) shows your PRIMARY, ADS and SNIPER crosshairs, with a line saying where each one is used.
- **Paste a crosshair code** in Settings → Crosshair if your crosshair didn't import.

### Changed

- **Aiming down sights looks like VALORANT:** the gun stays low and you aim over it, a thin sight outline (the "box") fades in around your crosshair, and the zoom eases in instead of jumping. Your sensitivity while aiming is unchanged.
- **New sniper scopes:** the Operator scope has VALORANT's eyepiece look with a full reticle and range marks and fades in after the gun is raised, and Chamber's Tour de Force has its own orange scope. Moving while scoped with the Operator is slower (72%), as in VALORANT.
- The Crosshair setting's second option is now CUSTOM (a Crosshair Finder result or a pasted code). A Finder result follows later changes you make in VALORANT to your other tabs.

### Fixed

- **Split crosshairs:** ValTrainer now follows VALORANT's Use Advanced Options switch, so your ADS crosshair and sniper dot appear exactly when they do in the game, and crosshairs with only vertical lines (horizontal length 0) are drawn instead of disappearing.
- Crosshairs saved in VALORANT's older settings format import correctly again (dot-only crosshairs were invisible), and unreadable crosshair data falls back to VALORANT's default crosshair with a note in Settings instead of an old one.
- Crosshair codes keep everything VALORANT writes (fade, spectated crosshair, override settings and unknown sections), and the code ValTrainer shows is a complete code VALORANT imports as is.
- Firing-error lines rest where VALORANT draws them, and the crosshair uses the aiming accuracy while aiming down sights.

## [1.5.0] - 2026-10-07

### Added

- **Lock-In replaces Warm-up.** A routine built from sports-psychology and motor-learning research to get you ready for ranked: about 12 minutes (or a 7-minute Short), all at your real sensitivity, going from easy drills to drills that adapt to you, then bots and a deathmatch. Training Day (about 20 minutes) is for practice days and is the only routine with the sens shifter (off by default, at most 10%).
  - **Check-in:** rate your energy and confidence, then pick one goal for your games ("crosshair at head height") and one cue word. An optional breathing guide (slow breaths, longer out than in) turns itself on when you feel wired.
  - **Adaptive drills:** Head Flicks, Spidershot and Gridshot adjust target size, spread and timing to keep you near 80% hits, and report the level you held.
  - **Finish on a good note:** the deathmatch bots get easier for the last minute.
  - **Hand-off:** your goal and cue, a three-step buy-phase routine, "queue now" tips and a LAUNCH VALORANT button when the Riot Client is installed. Results compare you with your usual range in neutral words, plus what went well; the graph and table are under DETAILS.
  - **Setup check:** the Lock-In screen shows whether your sens, FOV, display mode, monitor, VSync and FPS cap match VALORANT, plus a short checklist (same headset and volume, a lamp on, warm hands).
  - **Stop when you're ready:** once your adaptive drills are back in your usual range (after 3 or more Lock-Ins), you can skip straight to the deathmatch. It's only offered, never automatic.
  - **Match log (optional, stays on your PC):** after a Lock-In the menu asks once how your next match went and whether you felt locked in. After 15 answers, Lock-In shows what seems to work for you (energy before, breathing, full routine or not), labelled as a small personal sample.
  - Agent routines on the Agents screen use the same flow ("LOCK IN AS JETT").
  - Your warm-up history is kept. The sens shifter is switched off once, because shifting sensitivity right before ranked isn't supported by the research.
- **Aim targets look like VALORANT enemies:** a dark body with a fresnel rim and an outline in your enemy highlight colour, so they stand out on light and dark surfaces in every highlight colour. Settings → Enemies → Aim drill targets → CLASSIC brings back the old solid spheres.

### Changed

- The Range has a darker lower wall band and darker cover panels, and less haze, so targets have more contrast.
- **Crosshair visibility hint** in Settings → Crosshair and on the Lock-In screen: a warning when your crosshair is close to your enemy highlight colour or fades into common map colours, with a link to the Crosshair Finder.
- **Colour-blind friendly results:** better/worse is now also shown with ▲ / ▼ / = marks, not only green and red (Lock-In results, the drill table and the history graph's best/latest points).

## [1.4.4] - 2026-10-06

### Fixed

- **Automatic updates could break the installed app.** When ValTrainer took a few seconds to close after starting an update, Setup removed part of the old version, failed to replace ValTrainer.exe and rolled back, leaving an install whose update checks failed with no message. Setup now waits until ValTrainer has closed before it changes anything (and the uninstaller does too). If your update checks show an error about missing or damaged files, reinstall from [valtrainer.github.io](https://valtrainer.github.io/).
- Settings → About always says why an update check failed (it could show an empty line), and the log records the full error.

## [1.4.3] - 2026-10-04

### Added

- **Your VALORANT keybinds everywhere.** ValTrainer now imports all your keybinds from VALORANT (primary and secondary binds, keys, mouse buttons and the scroll wheel), applied on top of VALORANT's defaults and including actions you unbound. Movement, walk, crouch, jump, fire, alt fire / scope, reload, plant/defuse and every agent ability use them, and so do the on-screen hints. Settings → Imported from VALORANT lists them; hover a row to see every action.

## [1.4.2] - 2026-10-04

### Added

- **Copy your crosshair code any time:** a COPY CROSSHAIR CODE button under the crosshair preview on the menu, and in Settings → Crosshair the code of the crosshair ValTrainer uses now plus your last Crosshair Finder result, each with a COPY button. Paste it in VALORANT → Settings → Crosshair → Import Profile Code.

## [1.4.1] - 2026-10-03

### Changed

- **Updates are now opt-in.** On first start (and once after updating), ValTrainer asks "Check GitHub for new versions?". Until you choose ENABLE UPDATES it makes no network requests at all. CHECK NOW in Settings → About still checks once when you click it. If you had already turned update checks off, you aren't asked again.
- Releases are ready for free code signing through SignPath Foundation (see the [code signing policy](https://valtrainer.github.io/code-signing-policy.html)). The exe and installer now carry the full product version (x.y.z.0).
- ValTrainer has been submitted to winget, Windows' package manager. Once Microsoft approves it: `winget install Valtrainer.ValTrainer`.

### Fixed

- The warm-up summary no longer shows "DEMO DATA" in showcase screenshots.
- The simulated test player could produce invalid mouse movement at low frame rates, breaking sped-up Sens Finder test runs.

## [1.4.0] - 2026-10-03

### Added

- **Agents screen** (AGENTS on the menu): all 29 agents grouped by role. Each agent page shows the agent's abilities and which drill trains each one, signature drills played with that agent's own utility, drills for its role, and a 10-minute agent warm-up (sens shifter included).
- **Agent drills**:
  - **Flash & Peek**: throw your own flash (Phoenix, Skye, Yoru, KAY/O, Breach, Gekko) or nearsight (Reyna's Leer, Omen's Paranoia), then swing and kill the blinded defenders. Each ability works like the real one, and you can still flash yourself.
  - **Recon & Clear**: Sova's Recon Bolt (charge and bounces) or Fade's Haunt reveals defenders through walls before you clear the site.
  - **Smoke Execute** for Brimstone, Omen, Astra, Clove, Viper, Harbor and Miks: plan on a top-down tactical map, place smokes with the agent's own mechanic, then take the site while smoked defenders can't see you. Scored on the sightlines you cut and how close you got to the standard smokes, with a top-down replay of every round.
  - **Mobility Entry** for Jett (Tailwind, Updraft, and an Op + dash variant), Neon (sprint and slide), Raze (satchel boost), Reyna (Dismiss, Devour), Yoru (Gatecrash), Waylay (Lightspeed, Refract) and Iso (Double Tap shield).
  - **Chamber Guns**: Headhunter one-taps and Tour De Force holds.
  - **Site Anchor**: hold a site alone while 2–4 attackers execute (entry flashes, swings, spike plant), plain or with a sentinel setup you place like in VALORANT: Killjoy, Cypher, Deadlock, Vyse, Sage, Veto or Chamber.
- **Jumping**: jump and crouch-jump onto ledges, air strafing, airborne and landing inaccuracy, and fall damage. Your jump keybind (including mouse wheel) is imported from VALORANT. Your ability keybinds are imported too.
- **New drills**:
  - **Microshot**: tiny, close heads for small corrections.
  - **Target Switch**: three strafing agents; switch fast and watch your overflicks.
  - **Pop-up Reflex**: heads that vanish in a split second.
  - **Long-range Taps**: 30–50 m Vandal taps, with a ring that shows when the recoil has reset.
  - **Jump Peek**: spot an Operator mid-jump, then punish his miss.
  - **Jiggle Peek**: bait the Op with your shoulder, then swing during his bolt.
  - **Post-Plant**: hold an on-site, off-angle or crossfire spot while defenders retake and go for the defuse.
  - **Retake**: come in as the last defender, clear the attackers and defuse (key 4, 7 s with the half-defuse checkpoint) before the spike blows.
  - **Sound Lock**: hear positional footsteps (running audible, walking silent, muffled through walls) and pre-aim the corner they'll peek from.
- **New maps**: **Icebox** (B Main → B Site: Yellow, Top Site and the Bridge, Snowman, Kitchen, Tube, Hut) and **Breeze** (A Lobby → A Main → A Site: the pyramids and pool, Yellow, A Bridge, Mid Doors), traced at true scale from the official layouts, for every map drill and Deathmatch.
- Every map now has plant spots, retake routes and the standard controller smokes.

### Changed

- The menu now fits every drill on one screen. It has a compact map selector, and the Career screen lists agent drills per agent.
- The aim coach now also reviews the new drills.

## [1.3.0] - 2026-10-02

### Added

- **Automatic updates**: ValTrainer now updates itself, like Discord or Steam. When a new version is out, it downloads in the background (the menu shows "Downloading update 42%") and is checked against the release's published SHA-256 hash. Then the menu says "ValTrainer x.y.z is ready — RESTART TO UPDATE". Click it, or keep playing and the update installs the next time you start ValTrainer, before the menu. It takes a few seconds, ValTrainer restarts by itself, and your settings and stats are kept. This works for the installer version and the portable version; the portable version replaces its own `ValTrainer.exe`. ValTrainer now checks for updates at startup and every 6 hours instead of once a day. Settings → About adds "Download updates automatically" (on by default), the update status and a restart button. Skipped versions are never downloaded. If an update is damaged or doesn't install, ValTrainer deletes it and links to the release page instead. If you installed for all users, Windows asks for permission when you click RESTART TO UPDATE. Updating from a version before this one still needs the new installer once, run by hand.

## [1.2.0] - 2026-10-02

### Added

- **Deathmatch**: a VALORANT-style free-for-all against 3–6 bots (by map size) at your tier on Ascent, Bind, Haven or Split. First to 30 kills or the most kills in 5 minutes. Bots roam the map, hunt you, hold angles and fight each other. You respawn after 1.5 s with brief spawn protection, every kill reloads your gun, and the fallen drop health packs.
- **Warm up**: a guided warm-up routine (WARM UP on the menu). Quick (≈8 min), Standard (≈15 min) and Pro (≈25 min) run drills at your tier from easy to hard: smooth tracking and big targets first, then flicks and target switching, then strafing bots, movement and peeks, then a deathmatch. A card between drills shows what's next and the sens; you can start it early, skip it or finish the warm-up there.
- **Sens shifter** (part of the warm-up): the first drills start a little above your sens (+10, +20 or +35%) or below it, then step back to your sens. The rest of the warm-up is always at your real sens. You can turn it off, and the screen notes that there's little evidence for it either way.
- **Warm-up summary with a lock-in graph**: shows each drill as a % of your usual level (your 7-day average), with your sens over the warm-up drawn on top. It also gives start → end comparisons (for example flick time-to-kill and tracking on-target %), tells you whether you're warmed up, and compares this warm-up with your last ones. Warm-ups are saved to `warmups.json`. Drills played at a shifted sens stay out of your stats so they don't skew the coach's sens advice.
- **Crosshair Finder** (Coach): finds the crosshair you see and shoot best with, in about 6 minutes. Part 1 ranks crosshair colours and outlines by contrast against the maps and your enemy highlight colour, then times how fast you spot each one. Part 2 starts with a quick shape pick: shoot 2–4 of nine shapes to try (dot, small cross, framed dot, dynamic cross, closed plus, plus + dot, circle, circle + dot, hollow square. VALORANT can't draw a real circle or box, so like the community versions they're built from short, thick lines). Four recommended ones are already picked, so you can just shoot START. Your picks then play a bracket in short rounds of flicks, far-head micro-adjusts and a kill. Your aim decides, your "which felt better?" pick breaks ties, and the winner then faces your current crosshair. You get the result as a VALORANT crosshair code to copy into VALORANT (Settings → Crosshair → Import Profile Code); ValTrainer never changes VALORANT. "Use in ValTrainer" switches ValTrainer's crosshair to the result, and Settings → Crosshair switches back to VALORANT's.

### Fixed

- **More realistic rank estimates**: the coach rated many players about a rank too high (for example "Platinum 3 – Diamond" for a Gold player). The estimate is now based on real VALORANT rank and reaction-time data. It allows for drills played at easier tiers, a single strong skill can no longer carry it, and it leans toward the average player unless your runs clearly show otherwise. The range around it is wider and honest about the uncertainty, and the profile now labels it "aim only": your in-game rank also depends on game sense, comms and utility.

## [1.1.0] - 2026-10-02

### Added

- **Weapon hand setting**: Settings → Gameplay → Weapon hand switches the first-person gun between right and left hand. Right is the default; ValTrainer no longer follows VALORANT's left-handed option on its own (the setting shows which hand VALORANT uses).

### Changed

- **Map drills now use true-scale blockouts of the real map areas** (Ascent A Main → A Site, Bind Hookah → B Site, Haven C Long → C Site, Split A Main → A Site), traced from the official map layouts and callout positions, with real cover, heights, defender spots and flash lineups.

### Fixed

- Flash Dodge can now use defender spots on raised sites (for example Ascent A, which is about 1 m above A Main); only heaven-height spots are left out.

## [1.0.0] - 2026-10-02

The first public release of ValTrainer, a free aim, movement and utility trainer that plays with your own VALORANT settings.

### Added

- **16 drills**, each scaled to your difficulty tier:
  - Aim: Gridshot, Head Flicks, Spidershot and Strafe Tracking (a target that strafes with realistic stops and reversals).
  - VALORANT-style bot drills: Strafe Bots, Peek Practice (bots wide-swing and, on higher tiers, jiggle-peek) and Operator (2.5× scope, bolt action, bots crossing a gap at 22–45 m).
  - Recoil: Vandal Spray and Phantom Spray, with a spray chart and coaching ("pull down more", "counter the drift right") after every spray, and Spray Transfer (kill every agent in one spray).
  - Movement: Counter-Strafe, and Peek Duels where the bot holding the angle shoots back.
  - Maps: Site Clear through real chokes on Ascent, Bind, Haven and Split, against defenders holding real angles.
  - Utility: Flash Dodge against Phoenix, Breach, KAY/O, Skye, Yoru, Vyse and Gekko flashes, using VALORANT's on-screen blind rule and each agent's timings and sounds.
  - Reaction Test.
- **5 difficulty tiers calibrated to ranks**: Rookie (Iron–Bronze), Regular (Silver–Gold), Veteran (Platinum–Diamond), Elite (Ascendant–Immortal) and Pro (Radiant).
  - Bots react with a human-like delay (480 ms on Rookie down to 180 ms on Pro), move their crosshair onto you and fire the Vandal with a per-shot hit chance against your 100 HP + 50 shield.
  - Target sizes, speeds and time limits follow aim-benchmark data.
  - Every result shows the rank tier you performed at, and personal bests are kept per tier.
- **Your VALORANT settings, imported automatically** every time ValTrainer starts. It only reads VALORANT's config files and never touches the game.
  - Sensitivity with the scoped and ADS multipliers, using VALORANT's math (0.07° per count, 103° horizontal FOV) and raw mouse input, so your cm/360 is identical.
  - Your crosshair profile, drawn pixel for pixel, including movement and firing error.
  - The enemy highlight colour.
  - Movement, walk and crouch keybinds, left-handed weapon, and hold or toggle scope.
  - Resolution, display mode, monitor, VSync and FPS cap.
  - Several VALORANT accounts on one PC, a re-import button, and an override for everything in Settings.
- **Weapons**:
  - Vandal (9.75 rounds/s, 25 rounds) and Phantom (11 rounds/s, 30 rounds, damage falloff) with VALORANT-style recoil: a vertical climb that plateaus, side-locked horizontal drift, spread that grows per bullet, and recovery after a tap or a full spray.
  - Operator with a 2.5× scope and bolt action.
  - Movement error for running and walking, accuracy below 27.5% of run speed (what makes counter-strafing work), and VALORANT's stop timings.
- **Graphics**: a different look for each map, HDRI skies, sun shadows, ambient occlusion and glow, animated agents with VALORANT-style enemy outlines, a first-person viewmodel, muzzle flash, tracers and bullet holes. Four presets: Low (competitive), Medium, High and Ultra.
- **Aim coach** (COACH on the menu): every run is recorded on your PC and analysed.
  - An estimated rank, overall and for 8 skills: flicking, precision, tracking, reaction, crosshair placement, spray, movement and utility, each with a confidence level.
  - Your problems, most important first, each with your numbers, why it happens, how to fix it and which drills to practise. It spots over- and under-flicking, missing micro-adjustments, clicking while the crosshair is still moving, slow or shaky tracking, a low crosshair, clumsy stops, late spray pull-down and more, and lists your strengths.
  - A run review on every results screen: a summary, the top problems with fixes, and what went well.
  - Sensitivity advice: a recommended sens that changes by at most 18% at a time and stays within 20–80 cm/360.
- **Sens Finder**: a blind A/B test of about 13 minutes. You alternate between two unlabelled sensitivities with flicks and strafe tracking, and it narrows down to the one you score best with. You get the VALORANT sens, eDPI and cm/360 and can use it in ValTrainer straight away. Your VALORANT settings are never changed.
- **Stats**: personal bests per drill and tier, averages over your last runs, and your career totals.
- **Windows installer and portable zip**, with SHA-256 checksums. Nothing else to install (.NET is bundled).
- **Update check**: once a day ValTrainer asks GitHub whether a newer version is out and shows it on the menu. You can skip a version or turn the check off in Settings. After an update, a "What's new" panel shows the changes.
- **Settings → About**: version, graphics card, renderer and data folders, "Copy system info" and "Report a bug" for bug reports, and the open-source licenses.
- **Windows compatibility**:
  - Windows 10 (1607 or newer) and Windows 11, 64-bit.
  - Starts on PCs without a working Vulkan driver: it falls back to Direct3D 12, then to a simpler OpenGL / Direct3D 11 mode for older GPUs, virtual machines and remote desktop. A "ValTrainer (safe graphics)" shortcut starts in that mode directly.
  - The first start picks a graphics quality for your PC (Low on integrated, virtual or software GPUs).
  - Numbers always use "." as the decimal point, whatever your Windows region settings, and user names with non-English characters work.
  - A damaged settings or stats file is kept as `*.corrupt` and ValTrainer starts fresh instead of crashing.

[Unreleased]: https://github.com/idoraz1/ValTrainer/compare/v1.29.0...HEAD
[1.29.0]: https://github.com/idoraz1/ValTrainer/compare/v1.28.0...v1.29.0
[1.28.0]: https://github.com/idoraz1/ValTrainer/compare/v1.27.0...v1.28.0
[1.27.0]: https://github.com/idoraz1/ValTrainer/compare/v1.26.0...v1.27.0
[1.26.0]: https://github.com/idoraz1/ValTrainer/compare/v1.25.2...v1.26.0
[1.25.2]: https://github.com/idoraz1/ValTrainer/compare/v1.25.1...v1.25.2
[1.25.1]: https://github.com/idoraz1/ValTrainer/compare/v1.25.0...v1.25.1
[1.25.0]: https://github.com/idoraz1/ValTrainer/compare/v1.24.0...v1.25.0
[1.24.0]: https://github.com/idoraz1/ValTrainer/compare/v1.23.0...v1.24.0
[1.23.0]: https://github.com/idoraz1/ValTrainer/compare/v1.22.0...v1.23.0
[1.22.0]: https://github.com/idoraz1/ValTrainer/compare/v1.21.0...v1.22.0
[1.21.0]: https://github.com/idoraz1/ValTrainer/compare/v1.20.0...v1.21.0
[1.20.0]: https://github.com/idoraz1/ValTrainer/compare/v1.19.0...v1.20.0
[1.19.0]: https://github.com/idoraz1/ValTrainer/compare/v1.18.0...v1.19.0
[1.18.0]: https://github.com/idoraz1/ValTrainer/compare/v1.17.0...v1.18.0
[1.17.0]: https://github.com/idoraz1/ValTrainer/compare/v1.16.0...v1.17.0
[1.16.0]: https://github.com/idoraz1/ValTrainer/compare/v1.15.0...v1.16.0
[1.15.0]: https://github.com/idoraz1/ValTrainer/compare/v1.14.1...v1.15.0
[1.14.1]: https://github.com/idoraz1/ValTrainer/compare/v1.14.0...v1.14.1
[1.14.0]: https://github.com/idoraz1/ValTrainer/compare/v1.13.0...v1.14.0
[1.13.0]: https://github.com/idoraz1/ValTrainer/compare/v1.12.0...v1.13.0
[1.12.0]: https://github.com/idoraz1/ValTrainer/compare/v1.11.0...v1.12.0
[1.11.0]: https://github.com/idoraz1/ValTrainer/compare/v1.10.0...v1.11.0
[1.10.0]: https://github.com/idoraz1/ValTrainer/compare/v1.9.0...v1.10.0
[1.9.0]: https://github.com/idoraz1/ValTrainer/compare/v1.8.0...v1.9.0
[1.8.0]: https://github.com/idoraz1/ValTrainer/compare/v1.7.1...v1.8.0
[1.7.1]: https://github.com/idoraz1/ValTrainer/compare/v1.7.0...v1.7.1
[1.7.0]: https://github.com/idoraz1/ValTrainer/compare/v1.6.0...v1.7.0
[1.6.0]: https://github.com/idoraz1/ValTrainer/compare/v1.5.0...v1.6.0
[1.5.0]: https://github.com/idoraz1/ValTrainer/compare/v1.4.4...v1.5.0
[1.4.4]: https://github.com/idoraz1/ValTrainer/compare/v1.4.3...v1.4.4
[1.4.3]: https://github.com/idoraz1/ValTrainer/compare/v1.4.2...v1.4.3
[1.4.2]: https://github.com/idoraz1/ValTrainer/compare/v1.4.1...v1.4.2
[1.4.1]: https://github.com/idoraz1/ValTrainer/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/idoraz1/ValTrainer/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/idoraz1/ValTrainer/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/idoraz1/ValTrainer/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/idoraz1/ValTrainer/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/idoraz1/ValTrainer/releases/tag/v1.0.0
