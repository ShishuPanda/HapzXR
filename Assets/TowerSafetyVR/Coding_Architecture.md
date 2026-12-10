# Coding Architecture & Connectivity Guide — Tower Climber Safety VR

This document explains how every C# script in `Assets/TowerSafetyVR/` connects together in **plain, everyday terms**, followed by an **architectural prompt blueprint** showing how to specify this kind of connected system up front.

---

## 1. The Big Picture (In Layman Terms)

Think of the codebase like a **real-world safety training center** with 5 clear roles:

1. **The Clipboard & Rulebook (`SafetyTypes.cs`)** — Just definitions: what the 3 steps are, what every button/tool is called, and what a mistake record looks like.
2. **The Safety Instructor (`TrainingSessionManager.cs`)** — The brain in the middle. It keeps score (`100` down to `0`), tracks which step you are on (`Step 1 → Step 2 → Step 3 → Done`), checks if you did something out of order, and shouts announcements (`OnFeedbackBanner`, `OnStateChanged`, `OnSessionEnded`) whenever something happens.
3. **The Interactive Props & Sensors (`TowerInteractableItem.cs`, `DesktopQuickInteract.cs`, `TowerClimbGate.cs`, `HazardZoneTrigger.cs`)** — The physical objects you click/grab (helmet, harness, LOTO breaker, RRU) and invisible tripwires (ladder entry, RF radiation cone). They **do not decide rules themselves**—they simply tap the Safety Instructor on the shoulder and say *"The trainee just touched X!"*
4. **The Harness & Dual Lanyards (`LanyardTieOffSystem.cs`)** — Tracks where your two safety hooks (`Lanyard A` and `Lanyard B`) are clipped, draws the two glowing tether lines, and refuses to let you unclip your only hook while high up on the tower.
5. **The Scoreboard & Screens (`TrainingUIManager.cs`)** — Listens to announcements from the Safety Instructor and updates the top HUD bar, red/green warning banners, checklist board, LOTO screen, and final Pass/Fail summary.

And one Editor helper—**The Stage Crew (`TowerSceneBuilder.cs`)**—builds the 3D rooftop, tower, UI boards, and wires all the above scripts together in `TowerSafetyTraining.unity`.

---

## 2. How Everything Connects (Data & Event Flow)

```mermaid
flowchart TD
    User["Trainee (XR Ray / Grip / [F] Key)"] --> Item["TowerInteractableItem\n(PPE, Weather, Anchors, LOTO, RRU)"]
    User --> Desktop["DesktopQuickInteract\n(Camera Ray + [F] Key)"]
    Desktop --> Item
    User --> Rungs["TowerClimbGate\n(ClimbInteractable Rungs)"]
    User --> Zones["HazardZoneTrigger\n(Ladder Base, Mid, Top, RF Cone)"]

    Item -->|"HandleInteractableAction(action, this)"| Mgr["TrainingSessionManager\n(Brain, State Machine & Score)"]
    Rungs -->|"LogMistake(...)"| Mgr
    Zones -->|"EvaluateHazardZone(zoneType)"| Mgr

    Mgr <-->|"TryClipOrTransfer() / IsAnchoredAt()"| Lanyard["LanyardTieOffSystem\n(Lanyard A & B + LineRenderers)"]

    Mgr -->|"OnStateChanged / OnFeedbackBanner / OnSessionEnded"| UI["TrainingUIManager\n(HUD, Alerts, World Boards, Summary)"]
    Item -.->|"Polls IsActionRecommendedNext()"| Mgr
```

### Why This Structure Works
- **No spaghetti cross-references:** Props (`TowerInteractableItem`) never talk directly to UI panels (`TrainingUIManager`), and UI panels never check colliders. Everything flows through `TrainingSessionManager`.
- **One reusable prop script instead of 13 separate scripts:** Whether you click the Helmet, the Damaged Harness, the LOTO Breaker, or the RRU, they all use the same `TowerInteractableItem` script—just configured with a different `InteractableActionType` enum value.
- **VR + Desktop work identically:** Whether triggered by an XR controller ray (`XRSimpleInteractable.selectEntered`) or the `[F]` key (`DesktopQuickInteract`), both call the exact same `TriggerAction()` method.

---

## 3. Script-by-Script Connectivity Breakdown

| File | Role | Talks To | Listens To |
|---|---|---|---|
| `SafetyTypes.cs` | Shared enums (`TrainingPhase`, `InteractableActionType`, `HazardZoneType`) and data classes (`SafetyChecklistState`, `SafetyMistakeRecord`) | *(Data only)* | Used by all scripts |
| `TrainingSessionManager.cs` | Enforces Step 1 → 2 → 3 order, computes score (`100`, `-15` per mistake), manages `Guided` vs `Test` mode, toggles RF cone & LEDs | `LanyardTieOffSystem`, `TowerInteractableItem` (on reset), `CharacterController` (spawn/climb step) | Called by `TowerInteractableItem`, `TowerClimbGate`, `HazardZoneTrigger`, `TrainingUIManager` |
| `TowerInteractableItem.cs` | Wraps `XRSimpleInteractable`; handles hover/guided glow pulsing and visual completion (hide item, rotate breaker lever, show padlock) | `TrainingSessionManager.HandleInteractableAction`, `IsActionRecommendedNext` | `XRSimpleInteractable.selectEntered`, `DesktopQuickInteract` |
| `DesktopQuickInteract.cs` | Casts a ray from `Camera.main` center; updates `[+]` reticle text; triggers `TriggerAction()` on `[F]` | `TowerInteractableItem` | `Keyboard.current.fKey` |
| `LanyardTieOffSystem.cs` | Manages `LanyardAAnchor` & `LanyardBAnchor`; enforces 100% tie-off rule; updates two `LineRenderer` tethers in `LateUpdate` | `LineRenderer` (A & B) | Called by `TrainingSessionManager` |
| `TowerClimbGate.cs` | Guards XRI `ClimbInteractable` rungs so grabbing rungs before Step 1 or without tie-off logs a violation | `TrainingSessionManager.LogMistake` | `ClimbInteractable.selectEntered` |
| `HazardZoneTrigger.cs` | Trigger collider that detects the XR Origin / Player entering ladder checkpoints or the live RF cone | `TrainingSessionManager.EvaluateHazardZone` | Unity `OnTriggerEnter` / `OnTriggerStay` |
| `TrainingUIManager.cs` | Updates Screen HUD, alert toast, World-Space Briefing/LOTO/Summary boards, `[F1]` controls legend, and Mode/Restart buttons | `TrainingSessionManager`, `LanyardTieOffSystem` | `OnStateChanged`, `OnFeedbackBanner`, `OnSessionEnded`, UI `Button.onClick` |
| `TowerSceneBuilder.cs` | Editor-only builder (`Tools/Tower Safety VR/Build Training Scene`) that generates materials, greybox geometry, XR Rig, Simulator, and UI | All components above | Unity Editor Menu |

---

## 4. Architectural Prompt Blueprint (How an Architect Plans This Up Front)

Below is how you can frame a coding-architecture prompt to an AI so the connectivity is planned **before** a single line of code is written:

> **Architectural Specification Prompt:**
>
> *"Design and implement a modular Unity 6 + XR Interaction Toolkit (`3.7.0`) training architecture for a 3-step Tower Climber Safety VR scenario using an event-driven hub-and-spoke pattern:*
>
> *1. **Data Layer (`SafetyTypes.cs`):** Define enums for `TrainingMode` (`Guided`, `Test`), `TrainingPhase` (`Step1_PreClimbPrep`, `Step2_SafeAscent`, `Step3_LotoAndService`, `Completed`), `AnchorPointId`, `InteractableActionType`, and `HazardZoneType`, plus `SafetyChecklistState` and `SafetyMistakeRecord`.*
>
> *2. **Central State & Scoring Hub (`TrainingSessionManager.cs`):** Own the phase state machine, starting score (`100`), violation penalty (`-15` with `2.0 s` per-key cooldown), and pass/fail evaluation (`Score >= 70` and `Mistakes <= 2`). Expose C# events (`OnStateChanged`, `OnFeedbackBanner`, `OnMistakeLogged`, `OnSessionEnded`) so UI and environment react without tight coupling.*
>
> *3. **Input-Agnostic Interactables (`TowerInteractableItem.cs` + `DesktopQuickInteract.cs`):** Create one parameterized `XRSimpleInteractable` wrapper driven by `InteractableActionType` that forwards all actions to `TrainingSessionManager.HandleInteractableAction()`, polls `IsActionRecommendedNext()` for Guided-mode emission pulsing, and supports a desktop `[F]` center-ray fallback for non-headset testing.*
>
> *4. **Fall-Protection & Spatial Guards (`LanyardTieOffSystem.cs`, `TowerClimbGate.cs`, `HazardZoneTrigger.cs`):** Model dual lanyards (`A` and `B`) with `LineRenderer` tethers that block unclipping the sole anchor above ground; guard XRI `ClimbInteractable` rungs and spatial trigger zones (ladder entry, mid/top checkpoints, and live RF exclusion cone) by forwarding violations to the central manager.*
>
> *5. **Decoupled Presentation (`TrainingUIManager.cs`):** Subscribe strictly to `TrainingSessionManager` events to drive both World-Space VR boards (Briefing, LOTO Telemetry, Score Summary) and the Screen-Space HUD (live prompt, mistake toast, Mode/Restart controls, `[F1]` simulator legend).*
>
> *6. **Reproducible Scene Assembly (`Editor/TowerSceneBuilder.cs`):** Provide an Editor builder script that constructs the greybox rooftop, tower, LOTO/RF props, XR Origin, XR Device Simulator, and serialized UI bindings cleanly with zero Edit-Mode material leaks."*
