using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Climbing;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TowerSafetyVR.Editor
{
    public static class TowerSceneBuilder
    {
        private const string ScenePath = "Assets/TowerSafetyVR/Scenes/TowerSafetyTraining.unity";
        private const string MatFolder = "Assets/TowerSafetyVR/Materials";

        [MenuItem("Tools/Tower Safety VR/Build Training Scene")]
        public static void BuildTrainingScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Configure directional light
            var lightGo = GameObject.Find("Directional Light");
            if (lightGo != null)
            {
                lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                var light = lightGo.GetComponent<Light>();
                if (light != null)
                {
                    light.intensity = 1.35f;
                    light.color = new Color(1f, 0.97f, 0.92f);
                }
            }

            // Remove default Main Camera because XR Origin brings its own Main Camera
            var defaultCam = GameObject.Find("Main Camera");
            if (defaultCam != null)
            {
                Object.DestroyImmediate(defaultCam);
            }

            // Create Materials
            var mats = CreatePaletteMaterials();

            // 1. XR Interaction Manager & EventSystem
            var xriManagerGo = new GameObject("XR Interaction Manager");
            xriManagerGo.AddComponent<XRInteractionManager>();

            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            var uiInputModule = eventSystemGo.AddComponent<XRUIInputModule>();
            uiInputModule.enableXRInput = true;
            uiInputModule.enableMouseInput = true;
            uiInputModule.enableTouchInput = true;

            // 2. XR Origin (XR Rig) & XR Device Simulator
            var spawnPoint = new GameObject("PlayerSpawnPoint");
            spawnPoint.transform.position = new Vector3(0f, 0.05f, -4.6f);
            spawnPoint.transform.rotation = Quaternion.identity;

            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab");
            GameObject xrOriginGo = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            xrOriginGo.transform.SetPositionAndRotation(spawnPoint.transform.position, spawnPoint.transform.rotation);

            var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Samples/XR Interaction Toolkit/3.7.0/XR Device Simulator/XR Device Simulator.prefab");
            if (simPrefab != null)
            {
                PrefabUtility.InstantiatePrefab(simPrefab);
            }

            // 3. Rooftop Environment
            BuildRooftopEnvironment(mats);

            // 4. PPE & Weather Table (Step 1)
            BuildPpeAndWeatherStation(mats);

            // 5. Telecom Tower, Ladder, Anchors & Upper Platform (Step 2)
            BuildTowerAndPlatform(mats);

            // 6. LOTO Cabinet, Sector Antenna, RF Cone & RRU (Step 3)
            BuildLotoAndAntennaEquipment(mats, out GameObject rfConeObj, out Renderer rfConeRend, out Renderer antennaLedRend, out Renderer lotoLedRend);

            // 7. Lanyard Dual-Tether System
            var lanyardGo = new GameObject("LanyardTieOffSystem");
            var lanyardSys = lanyardGo.AddComponent<LanyardTieOffSystem>();
            var lineA = CreateLanyardLine(lanyardGo.transform, "LanyardA_Line", mats["CyanGlow"]);
            var lineB = CreateLanyardLine(lanyardGo.transform, "LanyardB_Line", mats["SafetyYellow"]);
            Camera xrCam = xrOriginGo.GetComponentInChildren<Camera>(true);
            lanyardSys.Configure(xrCam != null ? xrCam.transform : xrOriginGo.transform, lineA, lineB);

            // 8. TrainingSessionManager
            var managerGo = new GameObject("TrainingSessionManager");
            var audioSrc = managerGo.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            var popClip = AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/DemoAssets/Audio/Button Pop.wav");
            var sessionMgr = managerGo.AddComponent<TrainingSessionManager>();
            sessionMgr.ConfigureReferences(
                xrOriginGo.transform,
                spawnPoint.transform,
                lanyardSys,
                rfConeObj,
                rfConeRend,
                antennaLedRend,
                lotoLedRend
            );
            var soMgr = new SerializedObject(sessionMgr);
            soMgr.FindProperty("feedbackAudioSource").objectReferenceValue = audioSrc;
            soMgr.FindProperty("stepSuccessClip").objectReferenceValue = popClip;
            soMgr.ApplyModifiedPropertiesWithoutUndo();

            // 9. World-Space Boards & Screen-Space HUD
            var uiManagerGo = new GameObject("TrainingUIManager");
            var uiMgr = uiManagerGo.AddComponent<TrainingUIManager>();
            BuildWorldBoards(uiMgr, mats);
            var reticleHint = BuildHudOverlay(uiMgr);

            // 10. Desktop Quick-Interact Helper (Reticle + [F] fallback alongside XR Ray)
            var quickInteract = uiManagerGo.AddComponent<DesktopQuickInteract>();
            quickInteract.Configure(xrCam, reticleHint);

            // Save Scene and add to Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TowerSceneBuilder] Successfully built and saved " + ScenePath);
        }

        private static Dictionary<string, Material> CreatePaletteMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var dict = new Dictionary<string, Material>();

            Material MakeMat(string name, Color color, float metallic = 0.1f, float smoothness = 0.35f, bool emissive = false, bool transparent = false)
            {
                string path = $"{MatFolder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.color = color;
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                if (emissive)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * 0.6f);
                }
                if (transparent)
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 3000;
                }
                EditorUtility.SetDirty(mat);
                return mat;
            }

            dict["Concrete"] = MakeMat("ConcreteRooftop", new Color(0.45f, 0.47f, 0.50f), 0.0f, 0.15f);
            dict["ConcreteDark"] = MakeMat("ParapetDark", new Color(0.27f, 0.29f, 0.32f), 0.05f, 0.2f);
            dict["Steel"] = MakeMat("TowerSteel", new Color(0.62f, 0.66f, 0.70f), 0.65f, 0.55f);
            dict["SteelDark"] = MakeMat("CabinetSteel", new Color(0.22f, 0.25f, 0.29f), 0.5f, 0.45f);
            dict["TableWood"] = MakeMat("TableSurface", new Color(0.36f, 0.28f, 0.22f), 0.0f, 0.25f);
            dict["SafetyYellow"] = MakeMat("SafetyYellow", new Color(0.96f, 0.76f, 0.08f), 0.1f, 0.5f);
            dict["SafetyGreen"] = MakeMat("SafetyGreen", new Color(0.14f, 0.78f, 0.34f), 0.1f, 0.45f);
            dict["SafetyOrange"] = MakeMat("SafetyOrange", new Color(0.95f, 0.42f, 0.08f), 0.1f, 0.45f);
            dict["DangerRed"] = MakeMat("DangerRed", new Color(0.88f, 0.16f, 0.16f), 0.15f, 0.45f);
            dict["CyanGlow"] = MakeMat("CyanAnchor", new Color(0.10f, 0.85f, 0.95f), 0.3f, 0.7f, emissive: true);
            dict["AntennaWhite"] = MakeMat("AntennaWhite", new Color(0.92f, 0.94f, 0.96f), 0.15f, 0.6f);
            dict["RFHazardCone"] = MakeMat("RFHazardCone", new Color(1.0f, 0.28f, 0.06f, 0.34f), 0f, 0.2f, emissive: true, transparent: true);
            dict["LedLive"] = MakeMat("LedLive", new Color(1.0f, 0.18f, 0.1f), 0f, 0.8f, emissive: true);
            dict["ShelterWall"] = MakeMat("ShelterWall", new Color(0.76f, 0.78f, 0.75f), 0.05f, 0.25f);
            dict["ClipboardBlue"] = MakeMat("ClipboardBlue", new Color(0.16f, 0.42f, 0.78f), 0.1f, 0.4f);

            return dict;
        }

        private static void BuildRooftopEnvironment(Dictionary<string, Material> mats)
        {
            var env = new GameObject("Environment_Rooftop");

            // Main rooftop deck
            var deck = CreateBox("RooftopDeck", env.transform, new Vector3(0f, -0.25f, 0f), new Vector3(18f, 0.5f, 18f), mats["Concrete"]);
            deck.AddComponent<TeleportationArea>();

            // Parapet walls
            CreateBox("Parapet_North", env.transform, new Vector3(0f, 0.55f, 8.85f), new Vector3(18f, 1.1f, 0.3f), mats["ConcreteDark"]);
            CreateBox("Parapet_South", env.transform, new Vector3(0f, 0.55f, -8.85f), new Vector3(18f, 1.1f, 0.3f), mats["ConcreteDark"]);
            CreateBox("Parapet_East", env.transform, new Vector3(8.85f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 18f), mats["ConcreteDark"]);
            CreateBox("Parapet_West", env.transform, new Vector3(-8.85f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 18f), mats["ConcreteDark"]);

            // BTS Equipment Shelter & AC Units (background context)
            CreateBox("BTS_Shelter", env.transform, new Vector3(-5.6f, 1.4f, 4.2f), new Vector3(4.2f, 2.8f, 4.6f), mats["ShelterWall"]);
            CreateBox("BTS_ShelterDoor", env.transform, new Vector3(-3.48f, 1.05f, 4.2f), new Vector3(0.08f, 2.1f, 1.0f), mats["SteelDark"]);
            CreateBox("HVAC_Unit", env.transform, new Vector3(-6.2f, 0.6f, -3.8f), new Vector3(1.6f, 1.2f, 1.2f), mats["Steel"]);

            // Tower Base Exclusion Perimeter Tape (visual yellow frame)
            CreateBox("HazardTape_Front", env.transform, new Vector3(0f, 0.01f, -0.35f), new Vector3(3.4f, 0.02f, 0.12f), mats["SafetyYellow"], withCollider: false);
            CreateBox("HazardTape_Left", env.transform, new Vector3(-1.65f, 0.01f, 1.6f), new Vector3(0.12f, 0.02f, 4.0f), mats["SafetyYellow"], withCollider: false);
            CreateBox("HazardTape_Right", env.transform, new Vector3(1.65f, 0.01f, 1.6f), new Vector3(0.12f, 0.02f, 4.0f), mats["SafetyYellow"], withCollider: false);
        }

        private static void BuildPpeAndWeatherStation(Dictionary<string, Material> mats)
        {
            var root = new GameObject("Zone1_PPE_And_Weather");

            // Table
            CreateBox("PPE_TableTop", root.transform, new Vector3(-1.55f, 0.85f, -2.0f), new Vector3(2.8f, 0.08f, 1.0f), mats["TableWood"]);
            CreateBox("PPE_TableLeg_FL", root.transform, new Vector3(-2.85f, 0.42f, -2.4f), new Vector3(0.1f, 0.84f, 0.1f), mats["SteelDark"]);
            CreateBox("PPE_TableLeg_FR", root.transform, new Vector3(-0.25f, 0.42f, -2.4f), new Vector3(0.1f, 0.84f, 0.1f), mats["SteelDark"]);
            CreateBox("PPE_TableLeg_BL", root.transform, new Vector3(-2.85f, 0.42f, -1.6f), new Vector3(0.1f, 0.84f, 0.1f), mats["SteelDark"]);
            CreateBox("PPE_TableLeg_BR", root.transform, new Vector3(-0.25f, 0.42f, -1.6f), new Vector3(0.1f, 0.84f, 0.1f), mats["SteelDark"]);

            // 1. Weather & Permit Clipboard + Anemometer Pole
            var weather = CreateInteractableBox(
                "Weather_Permit_Board",
                root.transform,
                new Vector3(-2.55f, 0.96f, -2.0f),
                new Vector3(0.36f, 0.12f, 0.46f),
                mats["ClipboardBlue"],
                InteractableActionType.WeatherBoardCheck,
                hideOnDone: false
            );
            CreateBox("Anemometer_Mast", weather.transform, new Vector3(0f, 0.16f, -0.15f), new Vector3(0.04f, 0.25f, 0.04f), mats["Steel"], withCollider: false);
            CreateWorldLabel(weather.transform, "Weather & Permit\n(Wind 12 km/h)", new Vector3(0f, 0.42f, 0f), 1.8f);

            // 2. Safety Helmet
            var helmet = CreateInteractableSphere(
                "PPE_Safety_Helmet",
                root.transform,
                new Vector3(-1.98f, 1.03f, -2.0f),
                new Vector3(0.32f, 0.26f, 0.34f),
                mats["SafetyYellow"],
                InteractableActionType.PPE_Helmet,
                hideOnDone: true
            );
            CreateWorldLabel(helmet.transform, "Safety Helmet", new Vector3(0f, 0.35f, 0f), 1.8f);

            // 3. Insulated Gloves
            var gloves = CreateInteractableBox(
                "PPE_Insulated_Gloves",
                root.transform,
                new Vector3(-1.45f, 0.94f, -2.0f),
                new Vector3(0.30f, 0.08f, 0.28f),
                mats["SafetyOrange"],
                InteractableActionType.PPE_Gloves,
                hideOnDone: true
            );
            CreateWorldLabel(gloves.transform, "Insulated Gloves", new Vector3(0f, 0.35f, 0f), 1.8f);

            // 4. Certified Harness (Green)
            var validHarness = CreateInteractableBox(
                "PPE_Certified_Harness",
                root.transform,
                new Vector3(-0.92f, 0.99f, -2.0f),
                new Vector3(0.34f, 0.20f, 0.36f),
                mats["SafetyGreen"],
                InteractableActionType.PPE_HarnessValid,
                hideOnDone: true
            );
            CreateWorldLabel(validHarness.transform, "Certified Harness\n(Dual Lanyard)", new Vector3(0f, 0.38f, 0f), 1.8f);

            // 5. Damaged Harness Trap (Red)
            var badHarness = CreateInteractableBox(
                "PPE_Damaged_Harness",
                root.transform,
                new Vector3(-0.38f, 0.99f, -2.0f),
                new Vector3(0.34f, 0.20f, 0.36f),
                mats["DangerRed"],
                InteractableActionType.PPE_HarnessDamaged,
                hideOnDone: false
            );
            CreateWorldLabel(badHarness.transform, "Frayed Harness\n[INSPECT CAREFULLY]", new Vector3(0f, 0.38f, 0f), 1.7f);
        }

        private static void BuildTowerAndPlatform(Dictionary<string, Material> mats)
        {
            var root = new GameObject("Zone2_Telecom_Tower");

            // 4 Tower corner posts rising from Y=0 to Y=8.5m around Z=2.3, X=+-1.75
            float[] xs = { -1.75f, 1.75f };
            float[] zs = { 0.85f, 3.85f };
            foreach (float x in xs)
            {
                foreach (float z in zs)
                {
                    CreateBox($"TowerLeg_{x}_{z}", root.transform, new Vector3(x, 4.25f, z), new Vector3(0.14f, 8.5f, 0.14f), mats["Steel"]);
                }
            }

            // Tower cross-braces
            CreateBox("TowerBrace_Left1", root.transform, new Vector3(-1.75f, 2.5f, 2.35f), new Vector3(0.08f, 0.08f, 3.0f), mats["Steel"]);
            CreateBox("TowerBrace_Right1", root.transform, new Vector3(1.75f, 2.5f, 2.35f), new Vector3(0.08f, 0.08f, 3.0f), mats["Steel"]);
            CreateBox("TowerBrace_Back1", root.transform, new Vector3(0f, 2.5f, 3.85f), new Vector3(3.5f, 0.08f, 0.08f), mats["Steel"]);
            CreateBox("TowerBrace_TopBack", root.transform, new Vector3(0f, 8.4f, 3.85f), new Vector3(3.5f, 0.12f, 0.12f), mats["Steel"]);
            CreateSphere("Aviation_Beacon", root.transform, new Vector3(1.75f, 8.6f, 3.85f), new Vector3(0.22f, 0.22f, 0.22f), mats["LedLive"], withCollider: false);

            // Upper Work Platform (Y = 5.0m)
            var upperDeck = CreateBox("UpperPlatform_Deck", root.transform, new Vector3(0f, 4.92f, 2.35f), new Vector3(3.6f, 0.16f, 3.1f), mats["SteelDark"]);
            upperDeck.AddComponent<TeleportationArea>();

            // Platform Safety Guardrails (Y = 5.0 to 6.05) - leave ladder gap at front center (X in [-0.55, 0.55], Z = 0.82)
            CreateBox("Rail_Back", root.transform, new Vector3(0f, 6.0f, 3.85f), new Vector3(3.6f, 0.08f, 0.08f), mats["SafetyYellow"]);
            CreateBox("Rail_Left", root.transform, new Vector3(-1.75f, 6.0f, 2.35f), new Vector3(0.08f, 0.08f, 3.1f), mats["SafetyYellow"]);
            CreateBox("Rail_Right", root.transform, new Vector3(1.75f, 6.0f, 2.35f), new Vector3(0.08f, 0.08f, 3.1f), mats["SafetyYellow"]);
            CreateBox("Rail_FrontLeft", root.transform, new Vector3(-1.15f, 6.0f, 0.85f), new Vector3(1.2f, 0.08f, 0.08f), mats["SafetyYellow"]);
            CreateBox("Rail_FrontRight", root.transform, new Vector3(1.15f, 6.0f, 0.85f), new Vector3(1.2f, 0.08f, 0.08f), mats["SafetyYellow"]);

            // Ladder Rails (Z = 0.74, X = +-0.34, Y = 0 to 5.4)
            CreateBox("Ladder_Rail_L", root.transform, new Vector3(-0.34f, 2.7f, 0.74f), new Vector3(0.06f, 5.4f, 0.06f), mats["SafetyYellow"]);
            CreateBox("Ladder_Rail_R", root.transform, new Vector3(0.34f, 2.7f, 0.74f), new Vector3(0.06f, 5.4f, 0.06f), mats["SafetyYellow"]);

            // Lower Climbable Rungs (Y = 0.45 .. 2.45)
            CreateClimbRungGroup("Ladder_LowerClimbable", root.transform, 0.45f, 2.45f, 6, 0.74f, mats["Steel"], isUpperSection: false);
            // Upper Climbable Rungs (Y = 2.85 .. 4.85)
            CreateClimbRungGroup("Ladder_UpperClimbable", root.transform, 2.85f, 4.85f, 6, 0.74f, mats["Steel"], isUpperSection: true);

            // 3 Tie-Off Anchor Rings (100% Tie-Off)
            CreateAnchorPoint("Anchor_Lower", root.transform, new Vector3(-0.56f, 1.25f, 0.70f), mats["CyanGlow"], InteractableActionType.Anchor_Lower, "Lower Anchor\n[100% Tie-Off]");
            CreateAnchorPoint("Anchor_Mid", root.transform, new Vector3(0.56f, 2.85f, 0.70f), mats["CyanGlow"], InteractableActionType.Anchor_Mid, "Mid Anchor\n[Clip 2nd Lanyard]");
            CreateAnchorPoint("Anchor_Upper", root.transform, new Vector3(-0.62f, 5.85f, 1.10f), mats["CyanGlow"], InteractableActionType.Anchor_Upper, "Top Anchor\n[Upper Platform]");

            // Simulator-Friendly Climb Step Assist Handles
            var step1 = CreateInteractableBox(
                "ClimbStep_ToMid",
                root.transform,
                new Vector3(0.56f, 1.25f, 0.70f),
                new Vector3(0.22f, 0.22f, 0.14f),
                mats["SafetyGreen"],
                InteractableActionType.ClimbStepAssist,
                hideOnDone: false
            );
            CreateWorldLabel(step1.transform, "Climb Step\n(Or Grab Rungs)", new Vector3(0.25f, 0.3f, 0f), 1.6f);

            var step2 = CreateInteractableBox(
                "ClimbStep_ToTop",
                root.transform,
                new Vector3(-0.56f, 2.85f, 0.70f),
                new Vector3(0.22f, 0.22f, 0.14f),
                mats["SafetyGreen"],
                InteractableActionType.ClimbStepAssist,
                hideOnDone: false
            );
            CreateWorldLabel(step2.transform, "Climb to Top\n(After Mid Tie-Off)", new Vector3(-0.28f, 0.3f, 0f), 1.6f);

            // Spatial Hazard Zones
            CreateHazardZone("Zone_TowerBaseAccess", root.transform, new Vector3(0f, 0.9f, 0.55f), new Vector3(1.5f, 1.6f, 0.8f), HazardZoneType.TowerBaseAccess);
            CreateHazardZone("Zone_MidClimbCheckpoint", root.transform, new Vector3(0f, 3.0f, 0.55f), new Vector3(1.5f, 1.2f, 1.0f), HazardZoneType.MidClimbCheckpoint);
            CreateHazardZone("Zone_TopPlatformCheckpoint", root.transform, new Vector3(0f, 5.65f, 1.45f), new Vector3(2.2f, 1.3f, 0.9f), HazardZoneType.TopPlatformCheckpoint);
        }

        private static void BuildLotoAndAntennaEquipment(
            Dictionary<string, Material> mats,
            out GameObject rfConeObj,
            out Renderer rfConeRend,
            out Renderer antennaLedRend,
            out Renderer lotoLedRend)
        {
            var root = new GameObject("Zone3_LOTO_And_RF_Equipment");

            // Masthead LOTO Cabinet on Left side of Upper Platform
            CreateBox("LOTO_Cabinet_Body", root.transform, new Vector3(-1.32f, 5.85f, 2.35f), new Vector3(0.45f, 1.05f, 0.75f), mats["SteelDark"]);
            var lotoLedObj = CreateSphere("LOTO_Status_LED", root.transform, new Vector3(-1.08f, 6.28f, 2.35f), new Vector3(0.10f, 0.10f, 0.10f), mats["LedLive"], withCollider: false);
            lotoLedRend = lotoLedObj.GetComponent<Renderer>();

            // 1. Breaker Switch with rotating lever
            var breakerGo = CreateInteractableBox(
                "LOTO_BreakerSwitch",
                root.transform,
                new Vector3(-1.06f, 5.95f, 2.12f),
                new Vector3(0.14f, 0.24f, 0.16f),
                mats["SafetyYellow"],
                InteractableActionType.LOTO_BreakerSwitch,
                hideOnDone: false
            );
            var leverPivot = new GameObject("BreakerLeverPivot");
            leverPivot.transform.SetParent(breakerGo.transform, false);
            leverPivot.transform.localPosition = new Vector3(0.06f, 0f, 0f);
            CreateBox("BreakerLever", leverPivot.transform, new Vector3(0.08f, 0.08f, 0f), new Vector3(0.18f, 0.06f, 0.06f), mats["DangerRed"], withCollider: false);
            breakerGo.GetComponent<TowerInteractableItem>().Configure(InteractableActionType.LOTO_BreakerSwitch, breakerGo.GetComponent<Renderer>(), null, false, null, leverPivot.transform);
            CreateWorldLabel(breakerGo.transform, "1. Main Breaker\n(Switch OFF)", new Vector3(0.15f, 0.26f, 0f), 1.4f);

            // 2. Padlock & Danger Tag
            var padlockSlot = CreateInteractableBox(
                "LOTO_PadlockAndTag",
                root.transform,
                new Vector3(-1.06f, 5.62f, 2.12f),
                new Vector3(0.14f, 0.18f, 0.16f),
                mats["SafetyOrange"],
                InteractableActionType.LOTO_PadlockAndTag,
                hideOnDone: false
            );
            var appliedLock = CreateBox("Applied_LOTO_Lock", padlockSlot.transform, new Vector3(0.12f, -0.02f, 0f), new Vector3(0.10f, 0.16f, 0.10f), mats["DangerRed"], withCollider: false);
            appliedLock.SetActive(false);
            padlockSlot.GetComponent<TowerInteractableItem>().Configure(InteractableActionType.LOTO_PadlockAndTag, padlockSlot.GetComponent<Renderer>(), null, false, appliedLock, null);
            CreateWorldLabel(padlockSlot.transform, "2. Padlock & Tag\n(Apply LOTO)", new Vector3(0.15f, 0.24f, 0f), 1.4f);

            // 3. Zero-Energy Voltage Tester
            var tester = CreateInteractableBox(
                "LOTO_VoltageTester",
                root.transform,
                new Vector3(-1.06f, 5.80f, 2.58f),
                new Vector3(0.14f, 0.22f, 0.18f),
                mats["ClipboardBlue"],
                InteractableActionType.LOTO_VoltageTester,
                hideOnDone: false
            );
            CreateWorldLabel(tester.transform, "3. Zero-Energy\nMultimeter Check", new Vector3(0.15f, 0.26f, 0f), 1.4f);

            // Sector Antenna on Right-Back Mast
            CreateBox("Antenna_MountPole", root.transform, new Vector3(1.38f, 6.15f, 3.35f), new Vector3(0.14f, 2.3f, 0.14f), mats["Steel"]);
            CreateBox("Sector_Antenna_Panel", root.transform, new Vector3(1.22f, 6.45f, 3.35f), new Vector3(0.18f, 1.45f, 0.48f), mats["AntennaWhite"]);
            var antLedObj = CreateSphere("Antenna_TX_LED", root.transform, new Vector3(1.12f, 7.0f, 3.35f), new Vector3(0.11f, 0.11f, 0.11f), mats["LedLive"], withCollider: false);
            antennaLedRend = antLedObj.GetComponent<Renderer>();
            CreateWorldLabel(antLedObj.transform, "Sector Antenna\n(Stay Behind!)", new Vector3(-0.15f, 0.35f, 0f), 1.6f);

            // RF Exclusion Cone projecting left-ward from the Sector Antenna across the right-back floor
            rfConeObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rfConeObj.name = "RF_Hazard_ExclusionCone";
            rfConeObj.transform.SetParent(root.transform, false);
            rfConeObj.transform.position = new Vector3(0.35f, 5.85f, 3.35f);
            rfConeObj.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            rfConeObj.transform.localScale = new Vector3(1.15f, 0.85f, 1.15f);
            var coneCol = rfConeObj.GetComponent<Collider>();
            coneCol.isTrigger = true;
            rfConeRend = rfConeObj.GetComponent<Renderer>();
            rfConeRend.sharedMaterial = mats["RFHazardCone"];
            rfConeObj.AddComponent<HazardZoneTrigger>().Configure(HazardZoneType.RF_ExclusionCone);
            CreateWorldLabel(rfConeObj.transform, "LIVE RF ZONE\n[Do Not Enter]", new Vector3(0f, 0f, -0.75f), 1.5f);

            // RRU (Remote Radio Unit) mounted safely on the front-right strut (accessible from LOTO side)
            CreateBox("RRU_Housing", root.transform, new Vector3(0.85f, 5.85f, 2.25f), new Vector3(0.36f, 0.56f, 0.42f), mats["Steel"]);
            var rruUnit = CreateInteractableBox(
                "RRU_ServiceUnit",
                root.transform,
                new Vector3(0.62f, 5.80f, 2.25f),
                new Vector3(0.16f, 0.24f, 0.22f),
                mats["SafetyGreen"],
                InteractableActionType.RRU_ServiceUnit,
                hideOnDone: false
            );
            CreateWorldLabel(rruUnit.transform, "4. RRU Feeder Port\n(Service After LOTO)", new Vector3(-0.15f, 0.36f, 0f), 1.5f);
        }

        private static void BuildWorldBoards(TrainingUIManager uiMgr, Dictionary<string, Material> mats)
        {
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            // 1. Briefing & Checklist Board (Rooftop right of table)
            var briefingText = CreateWorldBoard(
                "WorldBoard_Briefing",
                new Vector3(1.85f, 1.65f, -1.95f),
                Quaternion.Euler(0f, 22f, 0f),
                new Vector2(2.0f, 1.65f),
                new Color(0.08f, 0.12f, 0.19f, 0.96f),
                font,
                26f,
                "<b>TELECOM ROOFTOP TOWER SAFETY VR</b>\nLoading Training Checklist..."
            );

            // 2. Score Summary & Mistake Log Board (Rooftop right-mid)
            var summaryHeaderAndBody = CreateSummaryWorldBoard(
                "WorldBoard_Summary",
                new Vector3(3.65f, 1.65f, -0.35f),
                Quaternion.Euler(0f, 52f, 0f),
                new Vector2(2.25f, 1.65f),
                font
            );

            // 3. Upper Platform LOTO Telemetry Board
            var lotoText = CreateWorldBoard(
                "WorldBoard_LOTO_Status",
                new Vector3(-1.32f, 6.85f, 2.35f),
                Quaternion.Euler(0f, -90f, 0f),
                new Vector2(1.55f, 0.85f),
                new Color(0.08f, 0.12f, 0.18f, 0.96f),
                font,
                30f,
                "<b>MASTHEAD LOTO & RF STATUS</b>\nBreaker: ON (LIVE)"
            );

            uiMgr.ConfigureWorldBoards(
                briefingText,
                lotoText,
                summaryHeaderAndBody.titleText,
                summaryHeaderAndBody.bodyText,
                summaryHeaderAndBody.headerBg
            );
        }

        private static TMP_Text BuildHudOverlay(TrainingUIManager uiMgr)
        {
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            var canvasGo = new GameObject("HUD_Overlay_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Top Bar
            var topBar = CreateUiPanel("TopBar", canvasGo.transform, new Color(0.06f, 0.09f, 0.14f, 0.88f));
            var topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.sizeDelta = new Vector2(0f, 96f);
            topRt.anchoredPosition = Vector2.zero;

            var headerText = CreateUiText("HeaderText", topBar.transform, font, 22f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
            SetRect(headerText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.74f, 1f), new Vector2(20f, 0f), new Vector2(0f, -4f));

            var promptText = CreateUiText("PromptText", topBar.transform, font, 19f, FontStyles.Normal, TextAlignmentOptions.Left, new Color(0.55f, 0.92f, 1f));
            SetRect(promptText.rectTransform, new Vector2(0f, 0f), new Vector2(0.74f, 0.52f), new Vector2(20f, 4f), new Vector2(0f, 0f));

            var lanyardText = CreateUiText("LanyardStatusText", topBar.transform, font, 17f, FontStyles.Bold, TextAlignmentOptions.Right, new Color(1f, 0.86f, 0.42f));
            SetRect(lanyardText.rectTransform, new Vector2(0.66f, 0.05f), new Vector2(0.84f, 0.95f), Vector2.zero, new Vector2(-10f, 0f));

            // Mode & Restart Buttons on Top Right
            var modeBtn = CreateUiButton("ModeToggleButton", topBar.transform, font, "Mode: GUIDED", new Color(0.14f, 0.44f, 0.72f), out TMP_Text modeBtnText);
            SetRect(modeBtn.GetComponent<RectTransform>(), new Vector2(0.845f, 0.18f), new Vector2(0.92f, 0.82f), Vector2.zero, Vector2.zero);

            var restartBtn = CreateUiButton("RestartButton", topBar.transform, font, "Restart", new Color(0.65f, 0.24f, 0.18f), out _);
            SetRect(restartBtn.GetComponent<RectTransform>(), new Vector2(0.925f, 0.18f), new Vector2(0.99f, 0.82f), Vector2.zero, Vector2.zero);

            // Immediate Feedback Alert Banner
            var alertRoot = CreateUiPanel("AlertBanner", canvasGo.transform, new Color(0.62f, 0.10f, 0.10f, 0.95f));
            var alertRt = alertRoot.GetComponent<RectTransform>();
            alertRt.anchorMin = new Vector2(0.20f, 1f);
            alertRt.anchorMax = new Vector2(0.80f, 1f);
            alertRt.pivot = new Vector2(0.5f, 1f);
            alertRt.sizeDelta = new Vector2(0f, 110f);
            alertRt.anchoredPosition = new Vector2(0f, -108f);

            var alertTitle = CreateUiText("AlertTitle", alertRoot.transform, font, 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            SetRect(alertTitle.rectTransform, new Vector2(0f, 0.52f), new Vector2(1f, 0.96f), new Vector2(18f, 0f), new Vector2(-18f, 0f));

            var alertBody = CreateUiText("AlertBody", alertRoot.transform, font, 19f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.98f, 0.95f, 0.92f));
            SetRect(alertBody.rectTransform, new Vector2(0f, 0.04f), new Vector2(1f, 0.54f), new Vector2(18f, 0f), new Vector2(-18f, 0f));

            // Controls Legend (Bottom-Left, toggle with F1)
            var controlsRoot = CreateUiPanel("ControlsLegend", canvasGo.transform, new Color(0.05f, 0.07f, 0.11f, 0.80f));
            var ctrlRt = controlsRoot.GetComponent<RectTransform>();
            ctrlRt.anchorMin = new Vector2(0f, 0f);
            ctrlRt.anchorMax = new Vector2(0f, 0f);
            ctrlRt.pivot = new Vector2(0f, 0f);
            ctrlRt.sizeDelta = new Vector2(540f, 128f);
            ctrlRt.anchoredPosition = new Vector2(16f, 16f);

            var ctrlText = CreateUiText("ControlsText", controlsRoot.transform, font, 16f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Color(0.88f, 0.92f, 0.98f));
            ctrlText.text = "<b>XR DEVICE SIMULATOR CONTROLS  ([F1] Hide)</b>\n" +
                            "• <b>WASD</b>: Move   |   <b>Right-Click + Drag</b>: Look Around\n" +
                            "• <b>T / Y</b>: Toggle Left / Right Hand   |   <b>G</b>: Grip / Climb Rung\n" +
                            "• <b>Left-Click</b>: Controller Trigger   |   <b>[F]</b>: Quick-Interact Aimed Target";
            SetRect(ctrlText.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 8f), new Vector2(-12f, -8f));

            // Center Crosshair / Reticle Hint
            var reticleText = CreateUiText("CenterReticleHint", canvasGo.transform, font, 18f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.9f, 1f, 0.95f));
            reticleText.text = "+";
            var retRt = reticleText.rectTransform;
            retRt.anchorMin = new Vector2(0.5f, 0.5f);
            retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.pivot = new Vector2(0.5f, 0.5f);
            retRt.sizeDelta = new Vector2(680f, 44f);
            retRt.anchoredPosition = new Vector2(0f, -24f);

            // End Summary Modal
            var summaryModal = CreateUiPanel("EndSummaryModal", canvasGo.transform, new Color(0.06f, 0.09f, 0.15f, 0.96f));
            var sumRt = summaryModal.GetComponent<RectTransform>();
            sumRt.anchorMin = new Vector2(0.24f, 0.16f);
            sumRt.anchorMax = new Vector2(0.76f, 0.84f);
            sumRt.offsetMin = Vector2.zero;
            sumRt.offsetMax = Vector2.zero;

            var sumTitle = CreateUiText("SummaryModalTitle", summaryModal.transform, font, 30f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            SetRect(sumTitle.rectTransform, new Vector2(0f, 0.84f), new Vector2(1f, 0.98f), new Vector2(20f, 0f), new Vector2(-20f, 0f));

            var sumBody = CreateUiText("SummaryModalBody", summaryModal.transform, font, 20f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Color(0.92f, 0.95f, 0.98f));
            SetRect(sumBody.rectTransform, new Vector2(0f, 0.16f), new Vector2(1f, 0.82f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

            var modalRestart = CreateUiButton("ModalRestartButton", summaryModal.transform, font, "Restart Training", new Color(0.15f, 0.52f, 0.30f), out _);
            SetRect(modalRestart.GetComponent<RectTransform>(), new Vector2(0.35f, 0.04f), new Vector2(0.65f, 0.13f), Vector2.zero, Vector2.zero);
            summaryModal.SetActive(false);

            uiMgr.ConfigureHud(
                headerText,
                promptText,
                lanyardText,
                alertRoot,
                alertRoot.GetComponent<UnityEngine.UI.Image>(),
                alertTitle,
                alertBody,
                controlsRoot,
                modeBtn,
                modeBtnText,
                restartBtn,
                modalRestart,
                summaryModal,
                sumTitle,
                sumBody
            );

            return reticleText;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool withCollider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            return go;
        }

        private static GameObject CreateSphere(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool withCollider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            return go;
        }

        private static GameObject CreateInteractableBox(
            string name,
            Transform parent,
            Vector3 pos,
            Vector3 scale,
            Material mat,
            InteractableActionType actionType,
            bool hideOnDone)
        {
            var go = CreateBox(name, parent, pos, scale, mat, withCollider: true);
            go.AddComponent<XRSimpleInteractable>();
            var item = go.AddComponent<TowerInteractableItem>();
            item.Configure(actionType, go.GetComponent<Renderer>(), null, hideOnDone);
            return go;
        }

        private static GameObject CreateInteractableSphere(
            string name,
            Transform parent,
            Vector3 pos,
            Vector3 scale,
            Material mat,
            InteractableActionType actionType,
            bool hideOnDone)
        {
            var go = CreateSphere(name, parent, pos, scale, mat, withCollider: true);
            go.AddComponent<XRSimpleInteractable>();
            var item = go.AddComponent<TowerInteractableItem>();
            item.Configure(actionType, go.GetComponent<Renderer>(), null, hideOnDone);
            return go;
        }

        private static void CreateAnchorPoint(
            string name,
            Transform parent,
            Vector3 pos,
            Material mat,
            InteractableActionType actionType,
            string label)
        {
            var go = CreateSphere(name, parent, pos, new Vector3(0.24f, 0.24f, 0.24f), mat, withCollider: true);
            var snap = new GameObject("SnapPoint");
            snap.transform.SetParent(go.transform, false);
            go.AddComponent<XRSimpleInteractable>();
            var item = go.AddComponent<TowerInteractableItem>();
            item.Configure(actionType, go.GetComponent<Renderer>(), snap.transform, false);
            CreateWorldLabel(go.transform, label, new Vector3(0f, 0.28f, 0f), 1.6f);
        }

        private static void CreateClimbRungGroup(
            string name,
            Transform parent,
            float startY,
            float endY,
            int count,
            float zPos,
            Material mat,
            bool isUpperSection)
        {
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            var rb = group.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var climb = group.AddComponent<ClimbInteractable>();
            climb.selectMode = InteractableSelectMode.Multiple;
            group.AddComponent<TowerClimbGate>().Configure(isUpperSection);

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (float)i / (count - 1);
                float y = Mathf.Lerp(startY, endY, t);
                var rung = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rung.name = $"Rung_{i + 1}";
                rung.transform.SetParent(group.transform, false);
                rung.transform.localPosition = new Vector3(0f, y, zPos);
                rung.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                rung.transform.localScale = new Vector3(0.055f, 0.34f, 0.055f);
                rung.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        private static void CreateHazardZone(string name, Transform parent, Vector3 pos, Vector3 size, HazardZoneType type)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            go.AddComponent<HazardZoneTrigger>().Configure(type);
        }

        private static LineRenderer CreateLanyardLine(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.startWidth = 0.025f;
            lr.endWidth = 0.025f;
            lr.sharedMaterial = mat;
            lr.enabled = false;
            return lr;
        }

        private static void CreateWorldLabel(Transform target, string text, Vector3 worldOffset, float widthMeters)
        {
            var go = new GameObject(target.name + "_Label");
            Transform container = target.parent != null ? target.parent : target;
            go.transform.SetParent(container, false);
            go.transform.position = target.position + worldOffset;
            go.transform.localScale = Vector3.one;
            var tmp = go.AddComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 1.1f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.98f, 0.88f);
            tmp.rectTransform.sizeDelta = new Vector2(widthMeters, 0.55f);
        }

        private static TMP_Text CreateWorldBoard(
            string name,
            Vector3 pos,
            Quaternion rot,
            Vector2 sizeMeters,
            Color bgColor,
            TMP_FontAsset font,
            float fontSize,
            string initialText)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, rot);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(sizeMeters.x * 400f, sizeMeters.y * 400f);
            go.transform.localScale = Vector3.one * 0.0025f;

            var bg = CreateUiPanel("Background", go.transform, bgColor);
            SetRect(bg.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            var txt = CreateUiText("BoardText", bg.transform, font, fontSize, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
            txt.text = initialText;
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(28f, 24f), new Vector2(-28f, -24f));
            return txt;
        }

        private static (TMP_Text titleText, TMP_Text bodyText, UnityEngine.UI.Image headerBg) CreateSummaryWorldBoard(
            string name,
            Vector3 pos,
            Quaternion rot,
            Vector2 sizeMeters,
            TMP_FontAsset font)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, rot);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(sizeMeters.x * 400f, sizeMeters.y * 400f);
            go.transform.localScale = Vector3.one * 0.0025f;

            var bg = CreateUiPanel("Background", go.transform, new Color(0.08f, 0.11f, 0.17f, 0.95f));
            SetRect(bg.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var header = CreateUiPanel("Header", bg.transform, new Color(0.14f, 0.25f, 0.42f, 0.95f));
            SetRect(header.GetComponent<RectTransform>(), new Vector2(0f, 0.84f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            var title = CreateUiText("Title", header.transform, font, 32f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            title.text = "SCORE SUMMARY & MISTAKE LOG";
            SetRect(title.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -4f));

            var body = CreateUiText("Body", bg.transform, font, 24f, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
            body.text = "Score: 100 / 100\nViolations: 0";
            SetRect(body.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.83f), new Vector2(26f, 20f), new Vector2(-26f, -14f));

            return (title, body, header.GetComponent<UnityEngine.UI.Image>());
        }

        private static GameObject CreateUiPanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static TMP_Text CreateUiText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions align,
            Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static UnityEngine.UI.Button CreateUiButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string label,
            Color bgColor,
            out TMP_Text labelTmp)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            labelTmp = CreateUiText("Label", go.transform, font, 18f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            labelTmp.text = label;
            SetRect(labelTmp.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));
            return go.GetComponent<UnityEngine.UI.Button>();
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>();
            list.Add(new EditorBuildSettingsScene(path, true));
            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (existing.path != path)
                {
                    list.Add(existing);
                }
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
