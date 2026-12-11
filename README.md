# Sniper3D

Welcome to **Sniper3D**, a unique sniper simulation game where you navigate a tabletop setting, strategically eliminating targets while avoiding detection.

## Gameplay Overview

In **Sniper3D**, you control a sniper on a tabletop environment filled with toy soldiers, guards, and civilians. Your primary objective is to silently eliminate the main target without triggering alarms. Here are the key elements of the gameplay:

- **Stealthy Elimination**: Use stealth and precision to take out the main target without alerting guards or civilians.
- **Tabletop Environment**: Navigate a detailed tabletop scenario where toy soldiers patrol and guards watch for suspicious activity.
- **Alarm System**: Guards will raise an alarm if they detect suspicious behavior or are shot at. Civilians can also alert guards by reaching the alarm button.
- **Bonus Objectives**: Earn extra points by completing bonus objectives, such as eliminating secondary targets or avoiding civilian casualties.
- **Information Gathering**: Utilize the ability to check names and status of all NPCs as you move around the table, helping you plan your strategy.

## Planned Game Modes

See **[ROADMAP.md](ROADMAP.md)** for the full plan: phases, tasks and open design questions.

- **Night Mode**: Experience a darker setting where visibility is limited to areas lit by lamps or guards' flashlights.
- **Pizza Escort Mode**: Escort a toy truck carrying a pineapple pizza while defending it from toy soldiers aiming to add ketchup. Preventing them from reaching the pizza is crucial for successfully escorting the truck to its destination.

## Dynamic Elements

- **Random Events**: Encounter dynamic events such as a bonus target entering the scene, causing a gathering of people, or a cat appearing on the table, providing a broad view of the area.
- **Environmental Challenges**: Deal with challenges like an ant invading the table, drawing guards away to eliminate it, or rain from a flower pot affecting your shot accuracy and ability to lure guards.

**Sniper3D** combines strategic planning, precision shooting, and dynamic challenges in a miniature world where every move counts. Are you ready to take on the tabletop sniper challenge?

---

## About this version

This repository is a cleaned-up copy of the original work-in-progress project
[Johan4863/01_UnityGame_Sniper3D_2024_wip](https://github.com/Johan4863/01_UnityGame_Sniper3D_2024_wip).
The original repository is left untouched.

**Unity version:** Unity 6 (6000.3.10f1). The project was upgraded from 2022.3.23f1. Open the `Whispering Death` folder in Unity Hub.
Main level: `Assets/Maps/sample.unity`, menu: `Assets/Maps/menu.unity`.

### Mission (Basic mode)

Kill the target to win. You lose if the alarm goes off and the target escapes (10 s),
if you run out of ammo, or if a time limit runs out. The alarm can be raised by:

- a **wounded guard**: he runs faster on a new route and calls it in after 3 s, unless you finish him
- an NPC that **finds a body**: guards stop and call it in after 3 s
- a **civilian reaching the alarm button**: civilians near a shot NPC panic and run for it
- the **security camera**, which pans across the table and spots bodies (it can't be destroyed)

HP: target 1, guards 5, civilians 1 (body shot 1, headshot 3). Magazine of 6 + 6 spare.
Score: target, guards, headshots, silent and time bonuses; each dead civilian costs 20%.
All rules live in `Assets/Resources/Modes/Basic.asset` (a `ModeRules` asset).

Each run starts with a **mission brief** (the game waits for Enter / A):

- **Additional target:** a random guard or civilian. The brief only gives the start of the
  name; the intel view shows it under its cover role. Bonus points.
- **Spies:** hidden among the civilians. Killing one gives intel: it reveals the additional
  target, or else the guard routes. Bonus points, no civilian penalty.
- **Decoy (toy car):** shoot it once and the nearest patrolling guard walks over, stays 10 s,
  then returns to his patrol.
- **Side objectives:** no civilian kills, under 90 s, only the target, everyone but civilians
  undetected, the target after all guards, the spy without civilian kills. Shown live in the
  intel panel and on the results screen; each one completed adds points.

Extra civilians, their names and the random seed are set on the level's **Mission Setup** object.

### Controls

Keyboard + mouse and gamepad (Xbox layout) both work. The game switches to the
gamepad as soon as you touch it, and back when you move the mouse.

| Action | Keyboard / mouse | Gamepad |
| --- | --- | --- |
| Aim | Mouse | Right or left stick (moves an on-screen crosshair) |
| Steady camera (hold breath) | Hold right mouse button | Hold LT (also slows the crosshair) |
| Shoot (1 s cooldown) | Left mouse button | RT or A |
| Reload (only with an empty magazine) | R | X |
| Walk to previous / next viewpoint | A / D | LB / RB |
| Intel view: names, known roles and colors above NPCs, plus the intel panel (brief, objectives) | V | Y |
| Restart level | F5 | Back / View |
| Results screen: retry / menu | Enter / Esc | A / B |
| Start (menu) | Space | A or Start |

Gamepads use the **Input System** package (Xbox, PlayStation, Switch Pro and most other
controllers; button names above use the Xbox layout). *Active Input Handling* must be set
to **Both** in *Project Settings > Player*. With only the legacy Input Manager, just XInput
(Xbox) pads on Windows are supported. All input goes through `Assets/Scripts/GameInput.cs`.

**Aim assist** (`Assets/Scripts/AimAssist.cs`), strongest on controller:

- *Friction:* the crosshair slows down over a target.
- *Magnetism:* while you move the stick, the crosshair is gently pulled towards a nearby target.
- *Tracking:* once on a target, the crosshair follows it as the NPC walks or the camera walks around the table.
- *Bullet magnetism:* a narrow miss is redirected to the nearest target (small radius on mouse, larger on controller).
- The crosshair turns yellow while locked on. Only living, visible soldiers and targets are assisted; civilians are ignored so the assist never helps you hit them. All strengths are static fields in `AimAssist` (`AimAssist.Enabled = false` turns it off).

### Fixes and improvements

- **Builds work again:** `FieldOfViewEditor` (uses `UnityEditor`) moved to `Assets/Scripts/Editor`, so it is no longer compiled into player builds.
- **Shooting:** one clear shooting path instead of two overlapping ones. Every shot uses ammo and plays a sound (missed shots used to be free and silent). Head hits are found through `GetComponentInParent`, and dead NPCs no longer soak up bullets.
- **Laser sight:** the laser now shows on whichever camera is active (it used to disappear after switching cameras). The aim marker is created once and reused instead of being created and destroyed every frame, and it has no collider that could block the ray.
- **Alarm:** wounding an NPC now alerts all NPCs that have an escape route. Before, it alerted one arbitrary NPC (`FindObjectOfType`).
- **AI:** a dead target no longer keeps running along its escape route, and dead NPCs stop wobbling. Patrol and escape movement share one method.
- **Intel view (V):** colors are toggled once per key press and the original colors are restored. Before, each NPC toggled every color, so with an even number of NPCs nothing changed, and "restoring" painted everything white.
- **Cameras:** `CameraSwitcher` now starts on the configured camera with the correct index. NPC name labels face the active camera instead of `Camera.main`.
- **Restart (R)** reloads by scene name, so it works even when the scene is not in Build Settings. Both maps were added to Build Settings.
- `CameraMovement2.cs` renamed to `CameraMovement.cs` to match its class name (Unity requires this). Scripts with Polish comments were re-saved as UTF-8.
- Cinematic camera: switching viewpoints walks one camera around the table along an arc (eased start/stop, footstep bob, sway) with a subtle handheld wobble while standing. Tunable on the `CameraSwitcher` component; turn off `cinematicTransitions` for hard cuts.
- Aim assist (friction, magnetism, tracking, bullet magnetism), tuned mainly for controller.
- Scene hierarchy organized into categories with colored separators (`--- NAME ---` objects, drawn by `HierarchySeparators.cs`, tagged EditorOnly). Use *GameObject > Create Separator* to add more.
- Gamepad support through a central `GameInput` class (virtual crosshair, precise aim, all actions mapped).
- Upgraded to Unity 6: TextMesh Pro sample scripts fixed for the new UV API, deprecated `FindObjectsOfType` replaced.
- Null and empty-array guards added in the HUD, name toggle and image switcher; HUD updates only when ammo changes.
