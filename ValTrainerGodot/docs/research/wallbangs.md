# Shooting through walls (wallbangs)

Used by `src/Game/Wallbang.cs`. Riot publishes the penetration tier of every gun, but no numbers for thickness or damage.

## What is documented

| Fact | Source |
|---|---|
| Three tiers. Low: Classic, Shorty, Frenzy, Stinger, Bucky. Medium: Ghost, Spectre, Judge, Bulldog, Phantom, Vandal, Marshal. High: Sheriff, Guardian, Operator, Ares, Odin | in-game shop, `valorant-gs/`, tracker.gg |
| Wood lets every gun through, stone stops low, metal stops everything except high | TheGamer, April 2020 |
| Damage is lower behind a wall. A target inside or touching the wall takes full damage: the loss starts when the bullet comes out | Dexerto and mein-MMO, August 2020 |
| The hole tells you: a bullet hole means the bullet went through. Sparks (TheGamer) or a crater (Dexerto, mein-MMO) mean it didn't. The articles disagree on what a crater means | as named |

The articles are from 2020; nothing newer with measurements was found (searched 2026-12-26).

## Our estimates (EST in the code)

- Reach in metres of wood: low 0.6, medium 2.2, high 4. One metre of stone counts as 4 m of wood, metal as 2.5 m.
- Walls in a row share the reach. Boxes that touch are one wall.
- Damage left behind a wall: 80% for the thinnest, down to 30% when the whole reach is used.
- Floors and platforms stop every bullet.

To replace an estimate, measure it in VALORANT's practice range or a custom game: same gun, same distance, damage through a wall and
next to it.

## Rules of ours

- A box behaves like the texture you see (`MapSpot.MatOf`); a map can name another material per box (`BoxDef.Mat`).
- Only the player's bullets go through walls. Bots shoot at what they see.
- The training rooms don't change: a box without a material stops every bullet, so old records stay comparable.
- 1v3 Clutch's tracking part keeps its own rule (only what you can see counts).

Sources: <https://www.thegamer.com/valorant-shoot-through-walls/>,
<https://dexerto.com/valorant/valorant-breakdown-reveals-how-you-can-kill-enemies-through-solid-walls-1407636>,
<https://mein-mmo.de/en/wallbangs-in-valorant-are-even-stronger-than-you-thought,537635>,
<https://tracker.gg/valorant/articles/valorant-every-wallbang-spots-on-lotus>
