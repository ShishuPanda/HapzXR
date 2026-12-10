using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Climbing;

namespace TowerSafetyVR
{
    /// <summary>
    /// Guards XRI ClimbInteractable ladder rungs so unsafe climbing attempts
    /// (missing PPE/Weather check or missing initial tie-off) trigger immediate feedback.
    /// </summary>
    [RequireComponent(typeof(ClimbInteractable))]
    public class TowerClimbGate : MonoBehaviour
    {
        [SerializeField] private bool isUpperSection;
        private ClimbInteractable _climbInteractable;

        private void Awake()
        {
            _climbInteractable = GetComponent<ClimbInteractable>();
        }

        private void OnEnable()
        {
            if (_climbInteractable != null)
            {
                _climbInteractable.selectEntered.AddListener(OnRungGrabbed);
            }
        }

        private void OnDisable()
        {
            if (_climbInteractable != null)
            {
                _climbInteractable.selectEntered.RemoveListener(OnRungGrabbed);
            }
        }

        public void Configure(bool upperSection)
        {
            isUpperSection = upperSection;
        }

        private void OnRungGrabbed(SelectEnterEventArgs args)
        {
            var mgr = TrainingSessionManager.Instance;
            if (mgr == null || mgr.IsEnded) return;

            if (!mgr.Checklist.IsStep1Complete)
            {
                mgr.LogMistake(
                    "CLIMB_RUNG_NO_PPE",
                    "Unsafe Climb Attempt",
                    "You grabbed the tower ladder without completing the Weather/Permit check and PPE kit!",
                    15
                );
                return;
            }

            if (!mgr.Checklist.LowerAnchorReached)
            {
                mgr.LogMistake(
                    "CLIMB_RUNG_NO_ANCHOR",
                    "Unanchored Climb Attempt",
                    "Clip Lanyard A to the Lower Anchor Ring before climbing the ladder!",
                    15
                );
                return;
            }

            if (isUpperSection && !mgr.Checklist.MidAnchorReached)
            {
                mgr.LogMistake(
                    "CLIMB_RUNG_NO_MID",
                    "100% Tie-Off Progression Error",
                    "Clip your second lanyard to the Mid Anchor Ring before ascending the upper ladder section!",
                    15
                );
            }
        }
    }
}
