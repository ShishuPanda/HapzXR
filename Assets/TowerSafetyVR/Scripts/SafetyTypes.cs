using System;

namespace TowerSafetyVR
{
    public enum TrainingMode
    {
        Guided,
        Test
    }

    public enum TrainingPhase
    {
        Step1_PreClimbPrep = 0,
        Step2_SafeAscent = 1,
        Step3_LotoAndService = 2,
        Completed = 3
    }

    public enum AnchorPointId
    {
        None = 0,
        Lower = 1,
        Mid = 2,
        Upper = 3
    }

    public enum InteractableActionType
    {
        WeatherBoardCheck,
        PPE_Helmet,
        PPE_Gloves,
        PPE_HarnessValid,
        PPE_HarnessDamaged,
        Anchor_Lower,
        Anchor_Mid,
        Anchor_Upper,
        LOTO_BreakerSwitch,
        LOTO_PadlockAndTag,
        LOTO_VoltageTester,
        RRU_ServiceUnit,
        ClimbStepAssist
    }

    public enum HazardZoneType
    {
        TowerBaseAccess,
        MidClimbCheckpoint,
        TopPlatformCheckpoint,
        RF_ExclusionCone
    }

    [Serializable]
    public class SafetyMistakeRecord
    {
        public string Timestamp;
        public TrainingPhase Phase;
        public string Title;
        public string Reason;
        public int PenaltyPoints;

        public SafetyMistakeRecord(float elapsedSeconds, TrainingPhase phase, string title, string reason, int penaltyPoints)
        {
            int mins = (int)(elapsedSeconds / 60f);
            int secs = (int)(elapsedSeconds % 60f);
            Timestamp = $"{mins:00}:{secs:00}";
            Phase = phase;
            Title = title;
            Reason = reason;
            PenaltyPoints = penaltyPoints;
        }
    }

    [Serializable]
    public class SafetyChecklistState
    {
        // Step 1: Pre-Climb PPE & Weather Check
        public bool WeatherChecked;
        public bool HelmetEquipped;
        public bool GlovesEquipped;
        public bool HarnessEquipped;

        // Step 2: Safe Ascent with 100% Dual-Lanyard Tie-Off
        public bool LowerAnchorReached;
        public bool MidAnchorReached;
        public bool UpperAnchorReached;
        public bool OnUpperPlatform;

        // Step 3: LOTO Power-Down, Zero-Energy Check & RRU Servicing
        public bool LotoBreakerOff;
        public bool LotoPadlockApplied;
        public bool ZeroEnergyVerified;
        public bool RruServiced;

        public bool IsStep1Complete => WeatherChecked && HelmetEquipped && GlovesEquipped && HarnessEquipped;
        public bool IsStep2Complete => LowerAnchorReached && MidAnchorReached && UpperAnchorReached && OnUpperPlatform;
        public bool IsStep3Complete => LotoBreakerOff && LotoPadlockApplied && ZeroEnergyVerified && RruServiced;

        public void Reset()
        {
            WeatherChecked = false;
            HelmetEquipped = false;
            GlovesEquipped = false;
            HarnessEquipped = false;

            LowerAnchorReached = false;
            MidAnchorReached = false;
            UpperAnchorReached = false;
            OnUpperPlatform = false;

            LotoBreakerOff = false;
            LotoPadlockApplied = false;
            ZeroEnergyVerified = false;
            RruServiced = false;
        }
    }
}
