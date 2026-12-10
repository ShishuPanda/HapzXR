using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TowerSafetyVR
{
    /// <summary>
    /// Updates both the World-Space VR training boards and the Desktop Simulator HUD overlay
    /// (live step prompt, immediate mistake alert toast, checklist, LOTO telemetry, and Pass/Fail summary).
    /// </summary>
    public class TrainingUIManager : MonoBehaviour
    {
        [Header("HUD Overlay")]
        [SerializeField] private TMP_Text hudHeaderText;
        [SerializeField] private TMP_Text hudPromptText;
        [SerializeField] private TMP_Text hudLanyardText;
        [SerializeField] private GameObject alertBannerRoot;
        [SerializeField] private UnityEngine.UI.Image alertBannerBackground;
        [SerializeField] private TMP_Text alertTitleText;
        [SerializeField] private TMP_Text alertBodyText;
        [SerializeField] private GameObject controlsLegendRoot;
        [SerializeField] private UnityEngine.UI.Button modeToggleButton;
        [SerializeField] private TMP_Text modeToggleButtonText;
        [SerializeField] private UnityEngine.UI.Button restartButton;
        [SerializeField] private UnityEngine.UI.Button modalRestartButton;

        [Header("World-Space Boards")]
        [SerializeField] private TMP_Text briefingBoardText;
        [SerializeField] private TMP_Text lotoPanelText;
        [SerializeField] private TMP_Text summaryBoardTitleText;
        [SerializeField] private TMP_Text summaryBoardBodyText;
        [SerializeField] private UnityEngine.UI.Image summaryBoardHeaderBg;
        [SerializeField] private GameObject summaryHudModalRoot;
        [SerializeField] private TMP_Text summaryHudTitleText;
        [SerializeField] private TMP_Text summaryHudBodyText;

        private float _alertHideTime;
        private bool _hasActiveAlert;

        public void ConfigureHud(
            TMP_Text header,
            TMP_Text prompt,
            TMP_Text lanyard,
            GameObject alertRoot,
            UnityEngine.UI.Image alertBg,
            TMP_Text alertTitle,
            TMP_Text alertBody,
            GameObject controlsRoot,
            UnityEngine.UI.Button modeBtn,
            TMP_Text modeBtnText,
            UnityEngine.UI.Button restartBtn,
            UnityEngine.UI.Button modalRestartBtn,
            GameObject summaryModal,
            TMP_Text summaryModalTitle,
            TMP_Text summaryModalBody)
        {
            hudHeaderText = header;
            hudPromptText = prompt;
            hudLanyardText = lanyard;
            alertBannerRoot = alertRoot;
            alertBannerBackground = alertBg;
            alertTitleText = alertTitle;
            alertBodyText = alertBody;
            controlsLegendRoot = controlsRoot;
            modeToggleButton = modeBtn;
            modeToggleButtonText = modeBtnText;
            restartButton = restartBtn;
            modalRestartButton = modalRestartBtn;
            summaryHudModalRoot = summaryModal;
            summaryHudTitleText = summaryModalTitle;
            summaryHudBodyText = summaryModalBody;
        }

        public void ConfigureWorldBoards(
            TMP_Text briefing,
            TMP_Text lotoPanel,
            TMP_Text summaryTitle,
            TMP_Text summaryBody,
            UnityEngine.UI.Image summaryHeaderBg)
        {
            briefingBoardText = briefing;
            lotoPanelText = lotoPanel;
            summaryBoardTitleText = summaryTitle;
            summaryBoardBodyText = summaryBody;
            summaryBoardHeaderBg = summaryHeaderBg;
        }

        private void OnEnable()
        {
            if (modeToggleButton != null)
            {
                modeToggleButton.onClick.AddListener(HandleModeToggleClicked);
            }
            if (restartButton != null)
            {
                restartButton.onClick.AddListener(HandleRestartClicked);
            }
            if (modalRestartButton != null)
            {
                modalRestartButton.onClick.AddListener(HandleRestartClicked);
            }

            SubscribeToManager();
        }

        private void Start()
        {
            SubscribeToManager();
            RefreshAllUI();
        }

        private void OnDisable()
        {
            if (modeToggleButton != null)
            {
                modeToggleButton.onClick.RemoveListener(HandleModeToggleClicked);
            }
            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(HandleRestartClicked);
            }
            if (modalRestartButton != null)
            {
                modalRestartButton.onClick.RemoveListener(HandleRestartClicked);
            }

            var mgr = TrainingSessionManager.Instance;
            if (mgr != null)
            {
                mgr.OnStateChanged -= RefreshAllUI;
                mgr.OnFeedbackBanner -= ShowFeedbackBanner;
                mgr.OnSessionEnded -= HandleSessionEnded;
            }
        }

        private void SubscribeToManager()
        {
            var mgr = TrainingSessionManager.Instance;
            if (mgr == null) return;

            mgr.OnStateChanged -= RefreshAllUI;
            mgr.OnFeedbackBanner -= ShowFeedbackBanner;
            mgr.OnSessionEnded -= HandleSessionEnded;

            mgr.OnStateChanged += RefreshAllUI;
            mgr.OnFeedbackBanner += ShowFeedbackBanner;
            mgr.OnSessionEnded += HandleSessionEnded;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame && controlsLegendRoot != null)
            {
                controlsLegendRoot.SetActive(!controlsLegendRoot.activeSelf);
            }

            if (_hasActiveAlert && Time.time >= _alertHideTime)
            {
                _hasActiveAlert = false;
                if (alertBannerRoot != null)
                {
                    alertBannerRoot.SetActive(false);
                }
            }

            RefreshHeaderTimerOnly();
        }

        private void HandleModeToggleClicked()
        {
            if (TrainingSessionManager.Instance != null)
            {
                TrainingSessionManager.Instance.ToggleMode();
            }
        }

        private void HandleRestartClicked()
        {
            if (summaryHudModalRoot != null)
            {
                summaryHudModalRoot.SetActive(false);
            }
            if (TrainingSessionManager.Instance != null)
            {
                TrainingSessionManager.Instance.ResetSession();
            }
        }

        private void ShowFeedbackBanner(string title, string detail, bool isPositive)
        {
            if (alertBannerRoot == null) return;

            alertBannerRoot.SetActive(true);
            _hasActiveAlert = true;
            _alertHideTime = Time.time + (isPositive ? 4.5f : 7.0f);

            if (alertBannerBackground != null)
            {
                alertBannerBackground.color = isPositive
                    ? new Color(0.08f, 0.36f, 0.18f, 0.94f)
                    : new Color(0.62f, 0.10f, 0.10f, 0.96f);
            }
            if (alertTitleText != null) alertTitleText.text = title;
            if (alertBodyText != null) alertBodyText.text = detail;
        }

        private void HandleSessionEnded(bool passed)
        {
            RefreshAllUI();
            if (summaryHudModalRoot != null)
            {
                summaryHudModalRoot.SetActive(true);
            }
        }

        private void RefreshHeaderTimerOnly()
        {
            var mgr = TrainingSessionManager.Instance;
            if (mgr == null || hudHeaderText == null) return;

            int mins = (int)(mgr.ElapsedSeconds / 60f);
            int secs = (int)(mgr.ElapsedSeconds % 60f);
            string phaseLabel = mgr.CurrentPhase switch
            {
                TrainingPhase.Step1_PreClimbPrep => "STEP 1/3: PPE & WEATHER",
                TrainingPhase.Step2_SafeAscent => "STEP 2/3: 100% TIE-OFF CLIMB",
                TrainingPhase.Step3_LotoAndService => "STEP 3/3: LOTO & RF SERVICE",
                _ => "TRAINING COMPLETE"
            };
            hudHeaderText.text = $"{phaseLabel}   |   MODE: {mgr.CurrentMode.ToString().ToUpper()}   |   SCORE: {mgr.Score}/100   |   MISTAKES: {mgr.Mistakes.Count}   |   TIME: {mins:00}:{secs:00}";
        }

        public void RefreshAllUI()
        {
            var mgr = TrainingSessionManager.Instance;
            if (mgr == null) return;

            RefreshHeaderTimerOnly();

            if (modeToggleButtonText != null)
            {
                modeToggleButtonText.text = mgr.CurrentMode == TrainingMode.Guided ? "Mode: GUIDED" : "Mode: TEST";
            }

            if (hudPromptText != null)
            {
                hudPromptText.text = BuildCurrentHintText(mgr);
            }

            var lanyards = FindAnyObjectByType<LanyardTieOffSystem>();
            if (hudLanyardText != null && lanyards != null)
            {
                hudLanyardText.text = $"Lanyard A: {lanyards.LanyardAAnchor}   |   Lanyard B: {lanyards.LanyardBAnchor}";
            }

            if (briefingBoardText != null)
            {
                briefingBoardText.text = BuildBriefingBoardText(mgr);
            }

            if (lotoPanelText != null)
            {
                lotoPanelText.text = BuildLotoPanelText(mgr);
            }

            UpdateSummaryDisplays(mgr);
        }

        private static string BuildCurrentHintText(TrainingSessionManager mgr)
        {
            if (mgr.IsEnded)
            {
                return mgr.Passed
                    ? "PASSED! Review your Score Summary and Mistake Log, or click Restart."
                    : "FAILED (Retraining Required). Review the Mistake Log and click Restart.";
            }

            if (mgr.CurrentMode == TrainingMode.Test)
            {
                return mgr.CurrentPhase switch
                {
                    TrainingPhase.Step1_PreClimbPrep => "TEST MODE — Complete Pre-Climb Weather & PPE inspection (avoid defective gear).",
                    TrainingPhase.Step2_SafeAscent => "TEST MODE — Ascend safely to the Upper Platform using 100% dual-lanyard tie-off.",
                    TrainingPhase.Step3_LotoAndService => "TEST MODE — Isolate power (LOTO), verify zero energy, stay clear of live RF, and service RRU.",
                    _ => ""
                };
            }

            var c = mgr.Checklist;
            if (!c.WeatherChecked) return "Next: Inspect the Weather & Climb Permit Clipboard on the PPE table.";
            if (!c.HelmetEquipped) return "Next: Equip the Safety Helmet on the PPE table.";
            if (!c.GlovesEquipped) return "Next: Equip the Insulated Safety Gloves on the PPE table.";
            if (!c.HarnessEquipped) return "Next: Equip the GREEN Certified Harness (avoid the damaged red harness!).";
            if (!c.LowerAnchorReached) return "Next: Clip Lanyard A onto the Lower Tower Anchor Ring before climbing.";
            if (!c.MidAnchorReached) return "Next: Climb to Mid-Tower (or click Climb Step), then clip Lanyard B onto the Mid Anchor.";
            if (!c.OnUpperPlatform) return "Next: Climb onto the Upper Platform while staying anchored to Mid Anchor.";
            if (!c.UpperAnchorReached) return "Next: Clip onto the Top Platform Anchor Ring (stay behind the Sector Antenna!).";
            if (!c.LotoBreakerOff) return "Next: At the LOTO Cabinet, switch the Main RRU Breaker OFF to shut down RF emissions.";
            if (!c.LotoPadlockApplied) return "Next: Apply your personal LOTO Padlock & Danger Tag onto the breaker.";
            if (!c.ZeroEnergyVerified) return "Next: Use the Multimeter / Zero-Energy Tester to verify 0.0V & 0 RF.";
            if (!c.RruServiced) return "Next: Service the RRU Feeder Jumper safely.";
            return "All steps completed!";
        }

        private static string BuildBriefingBoardText(TrainingSessionManager mgr)
        {
            var c = mgr.Checklist;
            static string Mark(bool done) => done ? "<color=#5CFF8D>[DONE]</color>" : "<color=#FFD166>[    ]</color>";

            var sb = new StringBuilder();
            sb.AppendLine("<b>TELECOM ROOFTOP TOWER SAFETY VR</b>");
            sb.AppendLine($"Mode: <b>{mgr.CurrentMode}</b>  |  Pass: Score >= 70 & <= 2 Mistakes");
            sb.AppendLine("----------------------------------------");
            sb.AppendLine("<b>STEP 1: PRE-CLIMB PREP</b>");
            sb.AppendLine($"  {Mark(c.WeatherChecked)} Verify Weather & Climb Permit");
            sb.AppendLine($"  {Mark(c.HelmetEquipped)} Equip Safety Helmet");
            sb.AppendLine($"  {Mark(c.GlovesEquipped)} Equip Insulated Gloves");
            sb.AppendLine($"  {Mark(c.HarnessEquipped)} Inspect & Equip Certified Harness");
            sb.AppendLine("<b>STEP 2: SAFE ASCENT (100% TIE-OFF)</b>");
            sb.AppendLine($"  {Mark(c.LowerAnchorReached)} Clip Lanyard to Lower Anchor");
            sb.AppendLine($"  {Mark(c.MidAnchorReached)} Climb & Clip Mid Anchor");
            sb.AppendLine($"  {Mark(c.OnUpperPlatform && c.UpperAnchorReached)} Reach Top & Clip Upper Anchor");
            sb.AppendLine("<b>STEP 3: LOTO & RF SAFE SERVICING</b>");
            sb.AppendLine($"  {Mark(c.LotoBreakerOff)} Switch Main Breaker OFF");
            sb.AppendLine($"  {Mark(c.LotoPadlockApplied)} Apply Lockout Padlock & Tag");
            sb.AppendLine($"  {Mark(c.ZeroEnergyVerified)} Verify Zero Energy (0.0V)");
            sb.AppendLine($"  {Mark(c.RruServiced)} Service RRU Feeder Unit");
            return sb.ToString();
        }

        private static string BuildLotoPanelText(TrainingSessionManager mgr)
        {
            var c = mgr.Checklist;
            string txState = mgr.IsRfHazardActive
                ? "<color=#FF5A36>TX ACTIVE - RF HAZARD CONE LIVE</color>"
                : "<color=#5CFF8D>TX SHUT DOWN - RF SAFE ZONE</color>";
            string voltage = c.ZeroEnergyVerified
                ? "<color=#5CFF8D>0.0V DC / 0.00 W/m2 (VERIFIED)</color>"
                : c.LotoBreakerOff
                    ? "<color=#FFD166>ISOLATED (UNVERIFIED - TEST NOW)</color>"
                    : "<color=#FF5A36>230V AC / -48V DC LIVE</color>";

            return $"<b>MASTHEAD LOTO & RF STATUS</b>\n" +
                   $"Breaker: {(c.LotoBreakerOff ? "<color=#5CFF8D>OFF</color>" : "<color=#FF5A36>ON</color>")}\n" +
                   $"Padlock & Tag: {(c.LotoPadlockApplied ? "<color=#5CFF8D>LOCKED</color>" : "<color=#FFD166>NONE</color>")}\n" +
                   $"Energy Check: {voltage}\n" +
                   $"Sector Antenna: {txState}";
        }

        private void UpdateSummaryDisplays(TrainingSessionManager mgr)
        {
            string title;
            Color headerColor;
            if (!mgr.IsEnded)
            {
                title = "TRAINING IN PROGRESS";
                headerColor = new Color(0.14f, 0.25f, 0.42f, 0.95f);
            }
            else if (mgr.Passed)
            {
                title = "RESULT: PASS (CERTIFIED SAFE)";
                headerColor = new Color(0.10f, 0.48f, 0.22f, 0.96f);
            }
            else
            {
                title = "RESULT: FAIL (RETRAINING REQUIRED)";
                headerColor = new Color(0.62f, 0.12f, 0.12f, 0.96f);
            }

            var sb = new StringBuilder();
            int mins = (int)(mgr.ElapsedSeconds / 60f);
            int secs = (int)(mgr.ElapsedSeconds % 60f);
            sb.AppendLine($"Score: <b>{mgr.Score} / 100</b>   |   Time: <b>{mins:00}:{secs:00}</b>   |   Violations: <b>{mgr.Mistakes.Count}</b>");
            sb.AppendLine("----------------------------------------");
            sb.AppendLine("<b>MISTAKE LOG:</b>");

            if (mgr.Mistakes.Count == 0)
            {
                sb.AppendLine("<color=#5CFF8D>No safety violations logged. Excellent compliance!</color>");
            }
            else
            {
                int count = Mathf.Min(mgr.Mistakes.Count, 6);
                for (int i = 0; i < count; i++)
                {
                    var m = mgr.Mistakes[i];
                    sb.AppendLine($"[{m.Timestamp}] <color=#FF7B7B>{m.Title}</color> (-{m.PenaltyPoints})");
                    sb.AppendLine($"  {m.Reason}");
                }
                if (mgr.Mistakes.Count > 6)
                {
                    sb.AppendLine($"...and {mgr.Mistakes.Count - 6} more violations.");
                }
            }

            string body = sb.ToString();
            if (summaryBoardTitleText != null) summaryBoardTitleText.text = title;
            if (summaryBoardBodyText != null) summaryBoardBodyText.text = body;
            if (summaryBoardHeaderBg != null) summaryBoardHeaderBg.color = headerColor;

            if (summaryHudTitleText != null) summaryHudTitleText.text = title;
            if (summaryHudBodyText != null) summaryHudBodyText.text = body;
        }
    }
}
