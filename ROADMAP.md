# Sniper3D — Roadmap

> **Pitch:** You are a sniper who moves by walking between observation points around a table. Your goal: eliminate the target silently.
>
> You work in a world of espionage. Pick who to kill and who to spare, avoid guards, cameras and traps, and remember that one wrong shot can bring the whole table down on you.

Size: **S** ≈ a day, **M** ≈ a few days, **L** ≈ a week or more (one developer).

---

## Where we are now

Already in the game (`Assets/Maps/sample.unity`):

- Camera "operator" that walks between 8 viewpoints around the table, with handheld sway
- Laser sight, shooting with cooldown, 10 rounds, head and body damage
- Keyboard + mouse and gamepad (Input System), aim assist
- NPCs: soldier, target and civilian, with patrol routes and an escape route
- Wounding an NPC makes NPCs flee along the escape route
- Intel view (**V**): NPC names and role colors
- Restart (**R**), organized scene hierarchy

**Parts that exist but are not wired up yet:**

- `CivilianAI` can run to the alarm box, but nothing calls `SetCanRun`.
- `FieldOfView` computes `canSeePlayer`, but nothing reads it, and it looks for a "Player" that doesn't exist on the table.
- There is no alarm, score, win/lose or results screen yet.
- HP values in the scene don't match the design (target `health 1 / maxHP 2`, guard `2`).
- The menu scene doesn't lead into the level.

---

## Phase 1 — Core loop (Basic mode MVP) ✅

> Done in code; still needs a playtest pass in Unity. Defaults chosen for the open questions:
> the alarm doesn't end the mission by itself, the target escapes 10 s later; civilian penalty
> stacks (0.8 per kill); running out of ammo fails the mission. All of these are settings in
> `Assets/Resources/Modes/Basic.asset`.

Goal: one complete mission from start to finish, with alarm, score and a results screen.

| # | Task | Size | Notes |
|---|------|------|-------|
| 1.1 | ✅ **Mode rules as data:** a `ModeRules` ScriptableObject holding HP per role, alarm delays, ammo, timers and flags | M | Base for every later mode: modes become data instead of code forks |
| 1.2 | ✅ **NPC roles:** an `NpcRole` enum (Target, Guard, Civilian, Spy, AdditionalTarget) that replaces tag checks; HP comes from the rules (Target 1, Guard 5, Civilian 1, Spy 1) | M | Keep tags for colliders and heads |
| 1.3 | ✅ **Game events bus:** `OnKill`, `OnShot`, `OnBodyFound`, `OnAlarm`, `OnMissionEnd` | S | Score, objectives and events all listen here |
| 1.4 | ✅ **Alarm system:** an `AlarmManager` with a pending state and a countdown (default 3 s) that can be cancelled when the caller dies | M | |
| 1.5 | ✅ **Shot guard:** speed boost, switches to a new route, raises the alarm after 3 s (unless killed first) | S | Extends the current `targetAlerted` |
| 1.6 | ✅ **Body discovery:** reuse `FieldOfView` to look for `DeadEnemy` bodies; the guard stops and calls reinforcements after 3 s | M | Fix the FOV target mask |
| 1.7 | ✅ **Alarm-button civilians:** a panicking civilian runs to the alarm box; reaching it raises the alarm | S | Call `CivilianAI.SetCanRun` |
| 1.8 | ✅ **Security cameras:** indestructible, detect bodies inside a view cone, raise the alarm | M | Shares the detection code from 1.6 |
| 1.9 | ✅ **Magazine and reload:** per-map ammo; reload only after the last round of the magazine | S | Extend `AmmoHud` |
| 1.10 | ✅ **Score and results:** target killed = win; alarm or out of ammo = lose (as the rules define); civilian kill −20%; results screen | M | Decide how penalties stack (see Open questions) |
| 1.11 | ✅ **Flow:** menu → level → results → retry/menu | S | |

**Done when:** a mission can be played start to finish, the alarm can be triggered in every listed way, and a score is shown.

---

## Phase 2 — Basic mode depth

> 2.1–2.7 done in code (needs a playtest). Also done: the 3D main menu with camera shots,
> Level 2 (The Desk) with a random layout on every run, the loading screen and best scores.
> 2.8 (polish) is next.

| # | Task | Size | Notes |
|---|------|------|-------|
| 2.1 | ✅ **Intel v2:** V shows names and roles; mission brief UI | S | Builds on the current V toggle |
| 2.2 | ✅ **Additional target:** hidden from V; only a name hint in the brief; can be a guard or a civilian (HP of that unit) | M | Needs name tags on all NPCs |
| 2.3 | ✅ **Spies:** 1 HP, hidden among civilians; killing one reveals intel, for example the additional target's identity or a guard route | M | |
| 2.4 | ✅ **Decoys:** shoot a decoy (such as a car) once and the nearest guard walks to it, stays 10 s, then returns to patrol | M | Needs a "go to point" AI state |
| 2.5 | ✅ **Side objectives framework:** checked from the events bus and shown on the results screen | M | |
| 2.6 | ✅ **Basic side objectives:** no civilian kills; finish under X time; kill only the target; kill everyone except civilians undetected; kill the target after all guards; kill the spy without killing civilians | M | Each is small once 2.5 exists |
| 2.7 | ✅ **AI states refactor:** Patrol, Investigate, Flee, Alarmed and Dead as a small state machine (replaces `SimpleAI`'s if-chains) | M | Do this before 2.4 if `SimpleAI` gets messy |
| 2.8 | **Level 1 polish:** layout, audio, hit feedback, death animations | M | |
| 2.9 | ✅ **Main menu rework:** 3D hideout, Cinemachine shot per page, level select with dioramas and best scores, settings | M | |
| 2.10 | ✅ **Level 2 - The Desk:** big desk, runtime random layout (props, routes, NPCs, devices, viewpoints) | L | `LevelGenerator` |
| 2.11 | ✅ **Loading screen:** turning toy model, funny tips, progress | S | |
| 2.13 | ✅ **Sniper tricks:** accident kills (toppling stacks, electric shocks), bodies falling off the table are hidden, combos, score popups, rating, slow-motion final kill | M | |
| 2.14 | ✅ **Level 1 redo:** dinner-party table (4 x 6) with cover, five hazards on the routes, two guards | M | `table_level.py` |
| 2.15 | **More hazard types** (swinging lamp, rolling can) | S | |
| 2.12 | **More generated levels:** other themes (kitchen table, workshop bench) using `LevelGenerator` | M | |

---

## Phase 3 — Random events

Build the framework first, then the events from cheapest to most expensive.

| # | Event | Size | Needs |
|---|-------|------|-------|
| 3.0 | **Event director:** random start time, one event at a time, per-mode on/off | S | Phase 1 |
| 3.1 | **New target:** a VIP appears, NPCs gather in the open around it, bonus points for killing it | M | AI "gather" state, score bonus |
| 3.2 | **Ant:** every NPC flees to an unreachable spot until the ant leaves | M | AI flee-to-point state |
| 3.3 | **Buddy:** a friend arrives at one side and blocks that viewpoint and its two neighbours until the match ends (8 → 5 cameras) | S | Let `CameraSwitcher` skip blocked viewpoints |
| 3.4 | **Watering can:** "rain" across the map, during which sounds aren't heard (traps, explosions) | L | **Requires a noise system** (sounds that NPCs react to); build that first |
| 3.5 | **Cat:** walks onto the table and blocks a big part of the view; immortal for 30 s, after that one shot makes it leave | L | Animated model, blocking collider, timer |

---

## Phase 4 — SA Extreme mode

Mostly a new `ModeRules` asset, plus a few new rules.

- Time limit (HUD timer)
- At most 2 guard kills; the third one fails the mission
- Killing a civilian raises the alarm immediately
- Guards have 1 HP
- Killing the target causes chaos: every NPC panics
- A guard who finds a body raises the alarm immediately
- After the target dies, survive 20 s without an alarm to win
- 5 rounds total

Size: **M** once Phase 1 rules are data-driven.

---

## Phase 5 — Night Hunt mode

| # | Task | Size |
|---|------|------|
| 5.1 | Dark lighting setup for the map; no V | M |
| 5.2 | Guard flashlights: spotlights tied to the `FieldOfView` cone; detection only in light | M |
| 5.3 | Shootable lamps: a destroyed lamp darkens its area, and bodies there can't be seen from afar | M |
| 5.4 | Viewpoint red light: the player's camera view is shown as a red light (see Open questions) | S |
| 5.5 | Side objective: finish without destroying lamps | S |

---

## Phase 6 — Escort mode

| # | Task | Size |
|---|------|------|
| 6.1 | Multi-table map with connected tables, and a camera path that moves with the convoy | L |
| 6.2 | Payload (chicken leg, or pineapple pizza going to the trash can) moving along a path to extraction | M |
| 6.3 | Ketchup-launcher enemies: shoot the enemies; their projectiles hit the payload | M |
| 6.4 | Contamination meter; score = how clean the payload is at extraction | S |
| 6.5 | Side objectives: no contamination; more than 90% contamination (joke objective); finish without hitting an enemy directly | S |

---

## Phase 7 — Polish and release

- Settings: aim assist on/off and strength, sensitivity, audio, key and button rebinding
- Save best scores and completed objectives
- Tutorial or first-mission guidance
- Builds and a playtest round

---

## Dependencies

```
1.1 ModeRules ─┬─> 1.2 Roles ─> 1.10 Score ─> 2.5 Objectives ─> 2.6
               ├─> Phase 4 (Extreme)
               └─> Phase 5 (Night)
1.3 Events bus ─> 1.4 Alarm ─┬─> 1.5 / 1.6 / 1.7 / 1.8
                             └─> 3.0 Event director ─> 3.x events
1.6 Body detection ─> 1.8 Cameras, 5.2 Flashlights, 5.3 Lamps
Noise system ─> 3.4 Watering can
2.7 AI states ─> 2.4 Decoys, 3.1, 3.2
```

---

## Open questions

1. **Civilian penalty:** is each civilian kill −20% of the final score (multiplicative, so 2 kills = 64%) or −20 points? Is there a floor?
2. **"Additional target has the same HP as the unit":** does it simply use the HP of the role it is disguised as? Does killing it count as a civilian kill if it's disguised as a civilian?
3. **Spy intel:** what exactly does a spy kill reveal? It needs a fixed list (the additional target's identity, a camera position, a guard route...).
4. **Lose conditions in Basic mode:** does the alarm end the mission, or only lower the score? What happens when ammo runs out?
5. **Night Hunt, "camera view shown as a red light":** is this the player's position being visible to guards (a risk), or a red-tinted view for the player?
6. **Cat:** before the 30 s pass, does a shot just do nothing, or is it also noisy?
7. **Buddy:** does it arrive on a random side or a fixed one? If the player is standing at one of the blocked viewpoints when it arrives, where does the player go?
8. **Escort mode:** does the player still use the table viewpoints, or a moving camera that follows the convoy?
