# Crouch Peek drill (1.29)

Request (Discord, "Crouch Peeking"): a drill where you peek out and crouch at once, so the headshot the enemy has lined up
goes over you.

## 1. What the guides say

| Point | Source |
|---|---|
| Crouching makes the enemy bring his crosshair down for a headshot; useful as a mix-up because good players pre-aim head height | [Sportskeeda, 4 best crouching tips](https://www.sportskeeda.com/valorant/valorant-movement-guide-4-best-crouching-tips-beginners), [win.gg, How to peek corners](https://win.gg/news/how-to-peek-corners-in-valorant-like-a-pro/) |
| It can also put your head on the crosshair of an enemy who aims at your chest, so it is a surprise and not a habit | [win.gg, Crouching is a terrible idea](https://win.gg/news/crouching-in-valorant-is-a-terrible-idea-and-heres-why/), [The Global Gaming, When to crouch](https://theglobalgaming.com/valorant/should-you-crouch) |
| Newer players' crosshairs are often too low for it to work | [Sportskeeda, Peeking guide](https://www.sportskeeda.com/valorant/valorant-peeking-guide-how-clear-angles-effectively) |

These were read as search summaries on 2026-12-26. None of them gives a crouch time in milliseconds, so the drill's times
below are our own calibration, not VALORANT figures.

**What the drill says about it:** "A surprise, not a habit" is in its description.

## 2. The drill (`src/Modes/CrouchPeekMode.cs`, key `crouchpeek`)

- **Room:** Jump Peek's corner (`OpAngleMode.CornerArena`). You wait 1.3 m behind the edge; the enemy stands on one of six
  spots 14-25 m away that can't see you there.
- **Enemy:** Strafe Jump's rifler (`GapHolderBrain`) with a tighter aim, because he pre-aims one known corner
  (`SettleMul` 0.25). He holds the edge at standing head height. His aim follows you sideways at once, but follows a change
  of height only `HeightLag` later (`AimDownS`): 1.30 / 1.05 / 0.80 / 0.64 / 0.52 s for Rookie … Pro, close to the tier's
  time to kill in Peek Practice. That window is what a good crouch buys; after it he hits your crouched head.
- **Every bullet is a real ray.** For a miss, the same ray is tested against you standing: a head hit there counts as a
  headshot ducked.
- **Grades:** clean = kill, alive, and the crouch key down no later than the tier's reaction time minus 70 ms after he can
  see you (300 ms at Rookie and Regular, 220 at Veteran, 155 at Elite, 110 at Pro) and no more than 100 ms before. Faults: stood, late,
  too early (crept out crouched). The badge is the share of clean peeks (`Difficulty.BadgeWinRate`).

## 3. Check with the scripted player (`--movescript auto --cpstyle good|stand|late|early`, 80 s, seed 1)

Simulated aim set to fit the tier. Share of peeks that ended in a kill:

| Tier | Crouch ~110 ms after showing | Standing |
|---|---|---|
| Veteran | 12 of 22 | 4 of 31 |
| Pro | 10 of 24 | 1 of 32 |

At Veteran no shot hit the crouching player in the first 700 ms; standing, 29 of 44 did.
