# Tower Climber Safety VR — Project Document

**Role / Assignment:** HapzXR AR/VR Developer Assignment  
**Target Platform:** Unity 6 (`URP 17.4.0`) + XR Interaction Toolkit (`3.7.0`) + XR Device Simulator (Desktop) / OpenXR (Meta Quest)  
**Scenario Duration:** 2–5 minutes (Vertical Slice)  

---

## 1. Project Scope

### Who is the trainee, and what do they already know?
- **Trainee Profile:** Newly onboarded / entry-level telecom field technician in India assigned to ground-based and rooftop Base Transceiver Station (BTS) cellular towers.
- **Prior Knowledge:** Familiar with basic hand tools, general electrical awareness, and site terminology, but has **not** yet practiced high-risk working-at-height procedures, dual-lanyard 100% tie-off transitions, Lockout/Tagout (LOTO) sequences, or RF exclusion-zone discipline on a live tower.

### Which 3 risks did you choose to train, and why?
1. **Falls from Height (Missing PPE / Broken 100% Tie-Off)**
   - *Why:* Falls are the #1 cause of fatal and severe injuries for telecom tower climbers. Technicians frequently skip pre-climb harness inspections or unclip both lanyards during ladder/platform transitions.
2. **Live Radio Frequency (RF) Radiation Exposure**
   - *Why:* Active 4G/5G panel antennas emit invisible non-ionizing EMF radiation. India’s Department of Telecommunications (DoT) enforces strict EMF limits (1/10th of ICNIRP) and requires transmitters to be isolated before maintenance in front of antenna sectors.
3. **Electrical Shock & Unexpected Re-Energization (LOTO Failure)**
   - *Why:* Remote Radio Units (RRUs) and tower power cabinets carry hazardous AC/DC power. Technicians must follow the strict Lockout/Tagout sequence (Breaker OFF → Padlock & Tag → Zero-Energy Voltage Test) before servicing equipment.

### What must the trainee do correctly in the simulation?
The trainee must complete **3 ordered phases** enforced by `TrainingSessionManager`:

1. **Step 1 — Pre-Climb PPE & Weather Check (`Step1_PreClimbPrep`)**
   - Inspect the **Weather & Permit Board** (`WeatherBoardCheck`).
   - Equip **Helmet** (`PPE_Helmet`), **Gloves** (`PPE_Gloves`), and **Certified Harness** (`PPE_HarnessValid`).
   - *Trap:* Selecting the **Damaged Harness** (`PPE_HarnessDamaged`) triggers an immediate safety violation and explanation.
2. **Step 2 — 100% Tie-Off Ascent (`Step2_SafeAscent`)**
   - Clip **Lanyard A** to the **Lower Anchor** (`Anchor_Lower`).
   - Ascend to mid-tower (`ClimbStep_ToMid` / `ClimbInteractable`).
   - Clip **Lanyard B** to the **Mid Anchor** (`Anchor_Mid`) while Lanyard A remains locked (100% dual tie-off).
   - Ascend to the **Upper Platform** (`ClimbStep_ToTop`) and clip to the **Upper Anchor** (`Anchor_Upper`).
   - *Guard:* Attempting to unclip the sole attached lanyard above ground is blocked with a 100% tie-off violation.
3. **Step 3 — LOTO & RF-Safe RRU Service (`Step3_LotoAndService`)**
   - Stay clear of the live red **RF Exclusion Cone** (`RF_ExclusionCone`) while power is on.
   - Switch **LOTO Breaker OFF** (`LOTO_BreakerSwitch`) → cuts RF hazard cone and updates status LEDs.
   - Apply **Padlock & Tag** (`LOTO_PadlockAndTag`).
   - Verify zero energy with the **Voltage Tester** (`LOTO_VoltageTester`).
   - Service the **RRU Unit** (`RRU_ServiceUnit`).

### How does the simulation decide Pass or Fail?
- **Starting Score:** `100`
- **Violation Penalty:** `-15` points per safety mistake (with a `2.0 s` per-key cooldown so trigger volumes do not double-penalize), recorded as a timestamped `SafetyMistakeRecord` with phase, title, and reason.
- **Pass Criteria:** **`Score >= 70`** AND **`Mistakes <= 2`** upon completing all 3 steps. Otherwise, the session ends as **FAIL**.
- **Modes:** Supports **Guided Mode** (pulsing blue highlights on the next recommended action) and **Test Mode** (highlights hidden for unassisted assessment) in the same scene.

### What was cut / What would be built next
- **Cut for 3–4 hour scope:** Photorealistic 3D tower/city art, multiplayer, login/account menus, recorded voiceover narration, and full physics-based hand-over-hand IK rung climbing.
- **Next steps:**
  1. Build and comfort-test the APK directly on Meta Quest hardware.
  2. Add spatialized voiceover prompts (Hindi/English toggle for Indian field crews).
  3. Add an emergency **Suspension Trauma / Rescue Plan** drill and exportable JSON/CSV trainee reports for LMS integration.

---

## 2. Research Sources (Cited)

1. **Department of Telecommunications (DoT), Government of India — EMF Radiation & TERM Cell Compliance**  
   https://dot.gov.in/  
   *Used for:* India’s strict BTS EMF exposure limits (1/10th of global ICNIRP: 0.45 W/m² at 900 MHz, 0.9 W/m² at 1800 MHz, 1.0 W/m² at 2100+ MHz / 5G) and mandatory transmitter power-down/isolation before maintenance.
2. **Digital Infrastructure Providers Association (DIPA) — Indian Telecom Infrastructure & EMF Safety**  
   https://dipa.co.in/  
   *Used for:* Context on Indian rooftop and ground-based cellular tower operations and EMF compliance.
3. **OSHA — Communication Towers Safety (29 CFR 1926 Subpart M & 29 CFR 1910.268)**  
   https://www.osha.gov/communication-towers  
   *Used for:* 100% tie-off requirement using twin-leg lanyards, 5,000 lb anchor rating standards, and RF/electrical hazard awareness.
4. **OSHA — Control of Hazardous Energy (Lockout/Tagout — 29 CFR 1910.147)**  
   https://www.osha.gov/control-hazardous-energy  
   *Used for:* Exact Step 3 LOTO order (Isolate/Breaker OFF → Lock & Tag → Verify Zero Energy).
5. **eLCOSH — Fall Protection & PPE Harness Inspection**  
   https://www.elcosh.org/  
   *Used for:* Pre-climb PPE inspection criteria (catching damaged webbing/hardware before ascent).

---

## 3. Full Prompt Transcript & AI Critique

| # | Tool | Prompt Summary | Kept / Changed |
|---|---|---|---|
| 1 | Antigravity (Gemini) | Designed 5-part coding architecture (`SafetyTypes`, `TrainingSessionManager` Mediator/FSM, `TrainingUIManager` Observer, `TowerInteractableItem` + `DesktopQuickInteract` `[F]` adapter, and invariant guards) and generated `TowerSceneBuilder` + all scripts. | **Kept** the decoupled hub-and-spoke architecture and Guided/Test mode support; **refined** desktop climb controls. |
| 2 | Antigravity (Gemini) | *"tell me how to showcase everything with control"* | **Kept** the `[F]` / `[F1]` / XR Device Simulator walkthrough structure for the demo recording. |
| 3 | Antigravity (Gemini) | *"wasn't it suppose to climb the ladder the harness is getting attached but it is not climbing"* | **Clarified** that `ClimbStep_ToMid` / `ClimbStep_ToTop` green boxes trigger `ClimbStepAssist` via `[F]`. |
| 4 | Antigravity (Gemini) | *"no see it is like im getting a jump and coming down from the ladder"* / *"gravity should be off till i get to the UpperPlatform_Deck and attach to Anchor_Upper"* | **Caught AI bug & fixed:** The initial `MoveRigSafely` teleported `XR Origin` to `y = 2.5` while XRI's `GravityProvider` remained active, pulling the player right back to the ground. Changed `TrainingSessionManager` to disable `GravityProvider` during mid-ladder ascent and re-enable it only after `Anchor_Upper` is attached. |
| 5 | Antigravity (Gemini) | *"give me the proper resources which i can tell that i did research from this"* | **Kept** verified DoT India, DIPA, OSHA, and eLCOSH citations and direct links. |
| 6 | Antigravity (Gemini) | *"except video do everything else too based on the project. Including github publish."* | **Kept** `Project_Document.md` and published the clean Unity project to GitHub (`ShishuPanda`). |

### AI Mistake Caught & How It Was Resolved
- **What went wrong:** When implementing desktop ladder climbing (`HandleClimbStepAssist`), the AI teleported `XR Origin` up to `y = 2.5` without accounting for XRI Starter Assets' `GravityProvider` on the `CharacterController`. In Play Mode, the player immediately fell back to the rooftop floor.
- **What I did instead:** Identified the gravity pull during Play Mode testing, instructed the AI to keep `GravityProvider` disabled from the moment the climber leaves the ground until they reach `UpperPlatform_Deck` **and** clip onto `Anchor_Upper`, and verified the fix in `TrainingSessionManager.cs`.

---

## 4. Rough Time Log

| Phase | Activity | Time |
|---|---|---|
| 1 | Research (India DoT EMF norms, OSHA 100% tie-off & LOTO, eLCOSH PPE) & scope definition | ~0.5 hrs |
| 2 | Architecture design (`SafetyTypes`, Mediator/FSM, Observer UI, Invariant Guards) | ~0.5 hrs |
| 3 | Scene generation (`TowerSceneBuilder`), XR Rig + XR Device Simulator setup, UI boards | ~1.25 hrs |
| 4 | Play Mode testing, fixing mid-ladder `GravityProvider` fall bug, Guided/Test verification | ~0.75 hrs |
| 5 | Documentation (`Coding_Architecture.md`, `Project_Document.md`) & GitHub repository publish | ~0.5 hrs |
| **Total** | | **~3.5 hrs** |

---

## 5. Package & Asset Credits
- **Unity 6** with **Universal Render Pipeline (URP)** (`com.unity.render-pipelines.universal` `17.4.0`)
- **Unity XR Interaction Toolkit** (`com.unity.xr.interaction.toolkit` `3.7.0`), including **Starter Assets** and **XR Device Simulator** sample assets
- **Unity OpenXR Plugin** (`com.unity.xr.openxr` `1.16.1`) & **XR Plugin Management** (`4.5.4`)
- **Unity Input System** (`1.19.0`) & **Unity uGUI / TextMeshPro** (`2.0.0`)
- All tower, rooftop, PPE, LOTO, and RF cone geometry/materials are procedurally generated greybox primitives via `TowerSceneBuilder.cs`.
