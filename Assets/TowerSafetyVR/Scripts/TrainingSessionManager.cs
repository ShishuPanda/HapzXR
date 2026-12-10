using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowerSafetyVR
{
    /// <summary>
    /// Central state machine, ordered-step enforcer, mistake logger, and scoring controller
    /// for the Tower Climber Safety VR training scenario.
    /// </summary>
    public class TrainingSessionManager : MonoBehaviour
    {
        public static TrainingSessionManager Instance { get; private set; }

        [Header("Scoring Rules")]
        [SerializeField] private int startingScore = 100;
        [SerializeField] private int defaultPenalty = 15;
        [SerializeField] private int passingScoreThreshold = 70;
        [SerializeField] private int maxAllowedMistakes = 2;

        [Header("Scene References")]
        [SerializeField] private Transform xrOriginTransform;
        [SerializeField] private Transform startSpawnPoint;
        [SerializeField] private Transform upperPlatformSpawnPoint;
        [SerializeField] private LanyardTieOffSystem lanyardSystem;
        [SerializeField] private GameObject rfHazardConeObject;
        [SerializeField] private Renderer rfHazardConeRenderer;
        [SerializeField] private Renderer antennaStatusLedRenderer;
        [SerializeField] private Renderer lotoStatusLedRenderer;

        [Header("Audio Feedback (Optional)")]
        [SerializeField] private AudioSource feedbackAudioSource;
        [SerializeField] private AudioClip stepSuccessClip;
        [SerializeField] private AudioClip mistakeAlertClip;

        public TrainingMode CurrentMode { get; private set; } = TrainingMode.Guided;
        public TrainingPhase CurrentPhase { get; private set; } = TrainingPhase.Step1_PreClimbPrep;
        public SafetyChecklistState Checklist { get; } = new SafetyChecklistState();
        public List<SafetyMistakeRecord> Mistakes { get; } = new List<SafetyMistakeRecord>();

        public int Score { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public bool IsEnded { get; private set; }
        public bool Passed { get; private set; }

        public event Action OnStateChanged;
        public event Action<string, string, bool> OnFeedbackBanner; // title, detail, isPositive
        public event Action<SafetyMistakeRecord> OnMistakeLogged;
        public event Action<bool> OnSessionEnded;

        private readonly Dictionary<string, float> _mistakeCooldowns = new Dictionary<string, float>();
        private const float MistakeCooldownSeconds = 2.0f;
        private GameObject _midLadderFoothold;
        private Behaviour _gravityProvider;
        private Behaviour _moveProvider;
        private bool _movementLocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Score = startingScore;
        }

        private void Start()
        {
            UpdateEnvironmentHazards();
            NotifyStateChanged();
            RaiseFeedback(
                "Step 1: Pre-Climb Safety Check",
                "Inspect the Weather & Permit board and equip valid PPE (Helmet, Gloves, Certified Harness) on the table.",
                true
            );
        }

        private void Update()
        {
            if (!IsEnded)
            {
                ElapsedSeconds += Time.deltaTime;
            }
        }

        public void ConfigureReferences(
            Transform xrOrigin,
            Transform spawnPoint,
            LanyardTieOffSystem lanyards,
            GameObject rfCone,
            Renderer rfRenderer,
            Renderer antennaLed,
            Renderer lotoLed)
        {
            xrOriginTransform = xrOrigin;
            startSpawnPoint = spawnPoint;
            lanyardSystem = lanyards;
            rfHazardConeObject = rfCone;
            rfHazardConeRenderer = rfRenderer;
            antennaStatusLedRenderer = antennaLed;
            lotoStatusLedRenderer = lotoLed;
        }

        public void SetMode(TrainingMode mode)
        {
            CurrentMode = mode;
            NotifyStateChanged();
            RaiseFeedback(
                $"Switched to {mode} Mode",
                mode == TrainingMode.Guided
                    ? "Guided highlights and step hints are enabled."
                    : "Test Mode active: highlights hidden. Perform all safety steps in order.",
                true
            );
        }

        public void ToggleMode()
        {
            SetMode(CurrentMode == TrainingMode.Guided ? TrainingMode.Test : TrainingMode.Guided);
        }

        public void ResetSession()
        {
            Checklist.Reset();
            Mistakes.Clear();
            _mistakeCooldowns.Clear();
            Score = startingScore;
            ElapsedSeconds = 0f;
            IsEnded = false;
            Passed = false;
            CurrentPhase = TrainingPhase.Step1_PreClimbPrep;

            if (lanyardSystem != null)
            {
                lanyardSystem.ResetLanyards();
            }

            if (_midLadderFoothold != null)
            {
                _midLadderFoothold.SetActive(false);
            }
            SetGravityEnabled(true);

            foreach (var item in FindObjectsByType<TowerInteractableItem>())
            {
                item.ResetItemState();
            }

            if (xrOriginTransform != null && startSpawnPoint != null)
            {
                var cc = xrOriginTransform.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                xrOriginTransform.SetPositionAndRotation(startSpawnPoint.position, startSpawnPoint.rotation);
                if (cc != null) cc.enabled = true;
            }

            UpdateEnvironmentHazards();
            NotifyStateChanged();
            RaiseFeedback(
                $"Session Restarted ({CurrentMode} Mode)",
                "Step 1: Check Weather/Permit board and equip valid PPE before approaching the tower.",
                true
            );
        }

        public bool IsRfHazardActive => !Checklist.LotoBreakerOff;
        public bool IsElectricalIsolated => Checklist.LotoBreakerOff && Checklist.LotoPadlockApplied && Checklist.ZeroEnergyVerified;

        public void HandleInteractableAction(InteractableActionType action, TowerInteractableItem source)
        {
            if (IsEnded) return;

            switch (action)
            {
                case InteractableActionType.WeatherBoardCheck:
                    if (!Checklist.WeatherChecked)
                    {
                        Checklist.WeatherChecked = true;
                        source.MarkCompletedVisual(true);
                        PlayPositive();
                        RaiseFeedback("Weather & Permit Verified", "Wind speed 12 km/h (safe < 35 km/h). No lightning. Climb permit active.", true);
                        EvaluatePhaseProgression();
                    }
                    break;

                case InteractableActionType.PPE_Helmet:
                    if (!Checklist.HelmetEquipped)
                    {
                        Checklist.HelmetEquipped = true;
                        source.MarkCompletedVisual(true);
                        PlayPositive();
                        RaiseFeedback("Safety Helmet Equipped", "IS-compliant helmet with chin strap secured.", true);
                        EvaluatePhaseProgression();
                    }
                    break;

                case InteractableActionType.PPE_Gloves:
                    if (!Checklist.GlovesEquipped)
                    {
                        Checklist.GlovesEquipped = true;
                        source.MarkCompletedVisual(true);
                        PlayPositive();
                        RaiseFeedback("Insulated Gloves Equipped", "Cut-resistant & electrically rated gloves worn.", true);
                        EvaluatePhaseProgression();
                    }
                    break;

                case InteractableActionType.PPE_HarnessValid:
                    if (!Checklist.HarnessEquipped)
                    {
                        Checklist.HarnessEquipped = true;
                        source.MarkCompletedVisual(true);
                        PlayPositive();
                        RaiseFeedback("Certified Harness Equipped", "Full-body harness + dual shock-absorbing lanyards inspected & worn.", true);
                        EvaluatePhaseProgression();
                    }
                    break;

                case InteractableActionType.PPE_HarnessDamaged:
                    LogMistake(
                        "PPE_DAMAGED",
                        "Defective PPE Equipped",
                        "Frayed webbing and cracked D-ring detected! TSSC/OSHA pre-climb inspection requires rejecting damaged harnesses.",
                        defaultPenalty
                    );
                    break;

                case InteractableActionType.Anchor_Lower:
                    HandleAnchorInteraction(AnchorPointId.Lower, source);
                    break;

                case InteractableActionType.Anchor_Mid:
                    HandleAnchorInteraction(AnchorPointId.Mid, source);
                    break;

                case InteractableActionType.Anchor_Upper:
                    HandleAnchorInteraction(AnchorPointId.Upper, source);
                    break;

                case InteractableActionType.ClimbStepAssist:
                    HandleClimbStepAssist();
                    break;

                case InteractableActionType.LOTO_BreakerSwitch:
                    HandleLotoBreaker(source);
                    break;

                case InteractableActionType.LOTO_PadlockAndTag:
                    HandleLotoPadlock(source);
                    break;

                case InteractableActionType.LOTO_VoltageTester:
                    HandleVoltageCheck(source);
                    break;

                case InteractableActionType.RRU_ServiceUnit:
                    HandleRruService(source);
                    break;
            }

            NotifyStateChanged();
        }

        private void HandleAnchorInteraction(AnchorPointId anchorId, TowerInteractableItem source)
        {
            if (!Checklist.IsStep1Complete)
            {
                LogMistake(
                    "ANCHOR_NO_PPE",
                    "Pre-Climb Check Incomplete",
                    "You must verify Weather/Permit and equip Helmet, Gloves, and Certified Harness before tying onto the tower.",
                    defaultPenalty
                );
                return;
            }

            if (lanyardSystem == null) return;

            bool success = lanyardSystem.TryClipOrTransfer(anchorId, source.AnchorSnapPoint, out string message, out bool isViolation);
            if (isViolation)
            {
                LogMistake("TIEOFF_" + anchorId, "100% Tie-Off Violation", message, defaultPenalty);
                return;
            }

            if (success)
            {
                if (anchorId == AnchorPointId.Lower) Checklist.LowerAnchorReached = true;
                if (anchorId == AnchorPointId.Mid) Checklist.MidAnchorReached = true;
                if (anchorId == AnchorPointId.Upper)
                {
                    Checklist.UpperAnchorReached = true;
                    SetGravityEnabled(true);
                }

                source.MarkCompletedVisual(true);
                PlayPositive();
                RaiseFeedback($"Anchored at {anchorId} Tie-Off", message, true);
                EvaluatePhaseProgression();
            }
            else
            {
                RaiseFeedback("Anchor Status", message, true);
            }
        }

        private void HandleClimbStepAssist()
        {
            if (!Checklist.IsStep1Complete)
            {
                LogMistake(
                    "CLIMB_NO_PPE",
                    "Unsafe Ascent Attempt",
                    "Do not climb without Weather/Permit verification and full PPE (Helmet, Gloves, Certified Harness).",
                    defaultPenalty
                );
                return;
            }

            if (lanyardSystem == null || !lanyardSystem.HasAnyAnchorAttached)
            {
                LogMistake(
                    "CLIMB_NO_TIEOFF",
                    "Unanchored Climb Attempt",
                    "Attach at least one lanyard to the Lower Anchor before ascending the tower ladder (100% tie-off rule).",
                    defaultPenalty
                );
                return;
            }

            if (xrOriginTransform == null) return;

            var cc = xrOriginTransform.GetComponent<CharacterController>();
            float currentY = xrOriginTransform.position.y;

            if (currentY < 2.2f)
            {
                if (!Checklist.LowerAnchorReached)
                {
                    LogMistake("SKIP_LOWER", "Lower Tie-Off Skipped", "Clip a lanyard to the Lower Anchor before climbing.", defaultPenalty);
                    return;
                }
                Vector3 midPos = new Vector3(xrOriginTransform.position.x, 2.5f, xrOriginTransform.position.z);
                EnsureMidLadderFoothold(midPos);
                SetGravityEnabled(false);
                MoveRigSafely(cc, midPos);
                RaiseFeedback("Reached Mid-Tower Level", "Clip your free lanyard to the Mid Anchor BEFORE unclipping the lower anchor.", true);
            }
            else if (currentY < 4.5f)
            {
                if (!lanyardSystem.IsAnchoredAt(AnchorPointId.Mid))
                {
                    LogMistake(
                        "SKIP_MID_ANCHOR",
                        "100% Tie-Off Progression Error",
                        "Clip your second lanyard to the Mid Anchor before climbing to the Upper Platform.",
                        defaultPenalty
                    );
                    return;
                }
                if (_midLadderFoothold != null)
                {
                    _midLadderFoothold.SetActive(false);
                }
                Vector3 topPos = upperPlatformSpawnPoint != null
                    ? upperPlatformSpawnPoint.position
                    : new Vector3(0f, 5.15f, 1.35f);
                MoveRigSafely(cc, topPos);
                Checklist.OnUpperPlatform = true;
                PlayPositive();
                RaiseFeedback("Arrived on Upper Platform", "Clip a lanyard to the Top Anchor, stay behind the Sector Antenna, and begin LOTO!", true);
                EvaluatePhaseProgression();
            }
        }

        private void SetGravityEnabled(bool enabled)
        {
            _movementLocked = !enabled;
            if (xrOriginTransform != null)
            {
                if (_gravityProvider == null || _moveProvider == null)
                {
                    foreach (var b in xrOriginTransform.GetComponentsInChildren<Behaviour>(true))
                    {
                        string typeName = b.GetType().Name;
                        if (_gravityProvider == null && typeName == "GravityProvider")
                        {
                            _gravityProvider = b;
                        }
                        else if (_moveProvider == null && (typeName == "DynamicMoveProvider" || typeName == "ContinuousMoveProvider"))
                        {
                            _moveProvider = b;
                        }
                    }
                }
                var cc = xrOriginTransform.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = enabled;
            }
            if (_gravityProvider != null)
            {
                _gravityProvider.enabled = enabled;
            }
            if (_moveProvider != null)
            {
                _moveProvider.enabled = enabled;
            }
        }

        private void EnsureMidLadderFoothold(Vector3 midPos)
        {
            if (_midLadderFoothold == null)
            {
                _midLadderFoothold = new GameObject("MidLadderFoothold");
                var col = _midLadderFoothold.AddComponent<BoxCollider>();
                col.size = new Vector3(3.0f, 0.1f, 3.0f);
            }
            _midLadderFoothold.transform.position = new Vector3(midPos.x, midPos.y - 0.05f, midPos.z);
            _midLadderFoothold.SetActive(true);
        }

        private void MoveRigSafely(CharacterController cc, Vector3 targetPos)
        {
            if (cc != null) cc.enabled = false;
            xrOriginTransform.position = targetPos;
            if (cc != null && !_movementLocked) cc.enabled = true;
        }

        public void NotifyReachedUpperPlatform()
        {
            if (IsEnded || Checklist.OnUpperPlatform) return;
            if (!Checklist.IsStep1Complete || lanyardSystem == null || !lanyardSystem.IsAnchoredAt(AnchorPointId.Mid))
            {
                return;
            }
            Checklist.OnUpperPlatform = true;
            PlayPositive();
            EvaluatePhaseProgression();
            NotifyStateChanged();
        }

        private void HandleLotoBreaker(TowerInteractableItem source)
        {
            if (CurrentPhase < TrainingPhase.Step3_LotoAndService)
            {
                LogMistake(
                    "LOTO_EARLY",
                    "Out-of-Order Action",
                    "Complete Pre-Climb Prep and Safe Ascent with Top Anchor tie-off before operating the platform LOTO disconnect.",
                    defaultPenalty
                );
                return;
            }

            if (!Checklist.LotoBreakerOff)
            {
                Checklist.LotoBreakerOff = true;
                source.MarkCompletedVisual(true);
                UpdateEnvironmentHazards();
                PlayPositive();
                RaiseFeedback(
                    "Main RRU Breaker Switched OFF",
                    "RF transmitter powered down! Now apply your personal LOTO Padlock & Warning Tag before testing zero energy.",
                    true
                );
                EvaluatePhaseProgression();
            }
        }

        private void HandleLotoPadlock(TowerInteractableItem source)
        {
            if (!Checklist.LotoBreakerOff)
            {
                LogMistake(
                    "LOCK_WHILE_LIVE",
                    "LOTO Sequence Error",
                    "Switch the Main RRU Breaker OFF before applying the Lockout Padlock and Danger Tag.",
                    defaultPenalty
                );
                return;
            }

            if (!Checklist.LotoPadlockApplied)
            {
                Checklist.LotoPadlockApplied = true;
                source.MarkCompletedVisual(true);
                PlayPositive();
                RaiseFeedback(
                    "LOTO Padlock & Tag Applied",
                    "Circuit locked against accidental re-energization. Next: verify Zero Energy with the Multimeter.",
                    true
                );
                EvaluatePhaseProgression();
            }
        }

        private void HandleVoltageCheck(TowerInteractableItem source)
        {
            if (!Checklist.LotoBreakerOff || !Checklist.LotoPadlockApplied)
            {
                LogMistake(
                    "TEST_BEFORE_LOCK",
                    "Unsafe Zero-Energy Test",
                    "Turn OFF the breaker and lock/tag it out first, then verify 0.0V with the multimeter.",
                    defaultPenalty
                );
                return;
            }

            if (!Checklist.ZeroEnergyVerified)
            {
                Checklist.ZeroEnergyVerified = true;
                source.MarkCompletedVisual(true);
                PlayPositive();
                RaiseFeedback(
                    "Zero Energy Verified (0.0V DC / 0 W/m2 RF)",
                    "Equipment is electrically dead and RF safe. You may now service the RRU Feeder Connector.",
                    true
                );
                EvaluatePhaseProgression();
            }
        }

        private void HandleRruService(TowerInteractableItem source)
        {
            if (CurrentPhase < TrainingPhase.Step3_LotoAndService)
            {
                LogMistake(
                    "RRU_EARLY",
                    "Out-of-Order RRU Work",
                    "Complete PPE check, 100% tie-off ascent, and LOTO isolation before touching the RRU.",
                    defaultPenalty
                );
                return;
            }

            if (!Checklist.LotoBreakerOff || !Checklist.LotoPadlockApplied || !Checklist.ZeroEnergyVerified)
            {
                LogMistake(
                    "RRU_LIVE_WORK",
                    "Live Electrical & RF Hazard!",
                    "Never service the RRU before completing LOTO (1. Breaker OFF, 2. Padlock & Tag, 3. Zero-Energy Test)!",
                    defaultPenalty
                );
                return;
            }

            if (!Checklist.RruServiced)
            {
                Checklist.RruServiced = true;
                source.MarkCompletedVisual(true);
                PlayPositive();
                RaiseFeedback("RRU Servicing Complete", "Faulty RF feeder jumper secured and weatherproofed safely.", true);
                EvaluatePhaseProgression();
            }
        }

        public void EvaluateHazardZone(HazardZoneType zoneType, Collider playerCollider)
        {
            if (IsEnded) return;

            switch (zoneType)
            {
                case HazardZoneType.TowerBaseAccess:
                    if (!Checklist.IsStep1Complete)
                    {
                        LogMistake(
                            "ZONE_NO_PPE",
                            "Unsafe Ladder Entry",
                            "Pre-climb safety incomplete! Verify Weather/Permit and equip Helmet, Gloves, and Certified Harness first.",
                            defaultPenalty
                        );
                    }
                    else if (lanyardSystem != null && !lanyardSystem.HasAnyAnchorAttached)
                    {
                        LogMistake(
                            "ZONE_NO_TIEOFF",
                            "No Fall Arrest Tie-Off",
                            "Clip a lanyard to the Lower Anchor before stepping onto the tower ladder.",
                            defaultPenalty
                        );
                    }
                    break;

                case HazardZoneType.MidClimbCheckpoint:
                    if (lanyardSystem == null || !lanyardSystem.HasAnyAnchorAttached)
                    {
                        LogMistake(
                            "ZONE_MID_UNTIED",
                            "100% Tie-Off Violation at Height",
                            "You entered the mid-tower zone without an active lanyard anchor!",
                            defaultPenalty
                        );
                    }
                    break;

                case HazardZoneType.TopPlatformCheckpoint:
                    if (lanyardSystem == null || (!lanyardSystem.IsAnchoredAt(AnchorPointId.Mid) && !lanyardSystem.IsAnchoredAt(AnchorPointId.Upper)))
                    {
                        LogMistake(
                            "ZONE_TOP_UNTIED",
                            "Unsecured Platform Transition",
                            "Anchor to the Mid or Top Anchor before stepping onto the Upper Platform!",
                            defaultPenalty
                        );
                    }
                    else
                    {
                        NotifyReachedUpperPlatform();
                    }
                    break;

                case HazardZoneType.RF_ExclusionCone:
                    if (IsRfHazardActive)
                    {
                        LogMistake(
                            "ZONE_RF_EXPOSURE",
                            "RF Radiation Exclusion Violation!",
                            "DoT India EMF norms (1/10th ICNIRP) exceeded in front of active Sector Antenna! Power down via LOTO before entering.",
                            defaultPenalty
                        );
                    }
                    break;
            }
        }

        private void EvaluatePhaseProgression()
        {
            if (CurrentPhase == TrainingPhase.Step1_PreClimbPrep && Checklist.IsStep1Complete)
            {
                CurrentPhase = TrainingPhase.Step2_SafeAscent;
                RaiseFeedback(
                    "Step 1 Complete -> Step 2: Safe Ascent",
                    "Clip Lanyard A to the Lower Anchor, climb using rungs (or Climb Step), and maintain 100% tie-off up to the Top Anchor.",
                    true
                );
            }
            else if (CurrentPhase == TrainingPhase.Step2_SafeAscent && Checklist.IsStep2Complete)
            {
                CurrentPhase = TrainingPhase.Step3_LotoAndService;
                RaiseFeedback(
                    "Step 2 Complete -> Step 3: LOTO & Servicing",
                    "Stay out of the orange RF cone! 1) Breaker OFF, 2) Apply Padlock & Tag, 3) Verify Zero Energy, 4) Service RRU.",
                    true
                );
            }
            else if (CurrentPhase == TrainingPhase.Step3_LotoAndService && Checklist.IsStep3Complete)
            {
                CurrentPhase = TrainingPhase.Completed;
                CompleteSession();
            }
        }

        private void CompleteSession()
        {
            IsEnded = true;
            Passed = Score >= passingScoreThreshold && Mistakes.Count <= maxAllowedMistakes;
            string verdict = Passed ? "PASSED" : "FAILED (Retraining Required)";
            RaiseFeedback(
                $"Training Complete: {verdict}",
                $"Final Score: {Score}/100 | Mistakes: {Mistakes.Count}. Review the Summary Board.",
                Passed
            );
            OnSessionEnded?.Invoke(Passed);
            NotifyStateChanged();
        }

        public void LogMistake(string key, string title, string reason, int penalty)
        {
            if (IsEnded) return;

            if (_mistakeCooldowns.TryGetValue(key, out float lastTime) && Time.time - lastTime < MistakeCooldownSeconds)
            {
                return;
            }
            _mistakeCooldowns[key] = Time.time;

            Score = Mathf.Max(0, Score - penalty);
            var record = new SafetyMistakeRecord(ElapsedSeconds, CurrentPhase, title, reason, penalty);
            Mistakes.Add(record);

            PlayNegative();
            RaiseFeedback($"SAFETY VIOLATION (-{penalty} pts): {title}", reason, false);
            OnMistakeLogged?.Invoke(record);
            NotifyStateChanged();
        }

        public bool IsActionRecommendedNext(InteractableActionType action)
        {
            if (IsEnded) return false;

            switch (CurrentPhase)
            {
                case TrainingPhase.Step1_PreClimbPrep:
                    return (action == InteractableActionType.WeatherBoardCheck && !Checklist.WeatherChecked)
                        || (action == InteractableActionType.PPE_Helmet && !Checklist.HelmetEquipped)
                        || (action == InteractableActionType.PPE_Gloves && !Checklist.GlovesEquipped)
                        || (action == InteractableActionType.PPE_HarnessValid && !Checklist.HarnessEquipped);

                case TrainingPhase.Step2_SafeAscent:
                    if (!Checklist.LowerAnchorReached)
                        return action == InteractableActionType.Anchor_Lower;
                    if (!Checklist.MidAnchorReached)
                        return action == InteractableActionType.Anchor_Mid || action == InteractableActionType.ClimbStepAssist;
                    if (!Checklist.OnUpperPlatform)
                        return action == InteractableActionType.ClimbStepAssist;
                    if (!Checklist.UpperAnchorReached)
                        return action == InteractableActionType.Anchor_Upper;
                    return false;

                case TrainingPhase.Step3_LotoAndService:
                    if (!Checklist.LotoBreakerOff) return action == InteractableActionType.LOTO_BreakerSwitch;
                    if (!Checklist.LotoPadlockApplied) return action == InteractableActionType.LOTO_PadlockAndTag;
                    if (!Checklist.ZeroEnergyVerified) return action == InteractableActionType.LOTO_VoltageTester;
                    if (!Checklist.RruServiced) return action == InteractableActionType.RRU_ServiceUnit;
                    return false;
            }

            return false;
        }

        private void UpdateEnvironmentHazards()
        {
            bool rfActive = IsRfHazardActive;
            if (rfHazardConeObject != null)
            {
                rfHazardConeObject.SetActive(rfActive);
            }
            if (rfHazardConeRenderer != null && rfHazardConeRenderer.material != null)
            {
                rfHazardConeRenderer.material.color = rfActive
                    ? new Color(1f, 0.25f, 0.05f, 0.34f)
                    : new Color(0.15f, 0.7f, 1f, 0.1f);
            }
            if (antennaStatusLedRenderer != null && antennaStatusLedRenderer.material != null)
            {
                Color led = rfActive ? new Color(1f, 0.18f, 0.05f) : new Color(0.1f, 0.85f, 0.35f);
                antennaStatusLedRenderer.material.color = led;
                antennaStatusLedRenderer.material.SetColor("_EmissionColor", led * 2f);
            }
            if (lotoStatusLedRenderer != null && lotoStatusLedRenderer.material != null)
            {
                Color led = IsElectricalIsolated ? new Color(0.1f, 0.9f, 0.35f)
                    : Checklist.LotoBreakerOff ? new Color(1f, 0.75f, 0.1f)
                    : new Color(1f, 0.15f, 0.15f);
                lotoStatusLedRenderer.material.color = led;
                lotoStatusLedRenderer.material.SetColor("_EmissionColor", led * 2f);
            }
        }

        private void PlayPositive()
        {
            if (feedbackAudioSource != null && stepSuccessClip != null)
            {
                feedbackAudioSource.PlayOneShot(stepSuccessClip, 0.7f);
            }
        }

        private void PlayNegative()
        {
            if (feedbackAudioSource != null && mistakeAlertClip != null)
            {
                feedbackAudioSource.PlayOneShot(mistakeAlertClip, 0.8f);
            }
        }

        private void RaiseFeedback(string title, string detail, bool isPositive)
        {
            OnFeedbackBanner?.Invoke(title, detail, isPositive);
        }

        private void NotifyStateChanged()
        {
            OnStateChanged?.Invoke();
        }
    }
}
