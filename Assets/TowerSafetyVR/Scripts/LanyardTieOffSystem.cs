using UnityEngine;

namespace TowerSafetyVR
{
    /// <summary>
    /// Simulates dual-lanyard 100% tie-off fall protection with visual LineRenderer tethers
    /// anchored between the climber's harness point and tower anchor rings.
    /// </summary>
    public class LanyardTieOffSystem : MonoBehaviour
    {
        [SerializeField] private Transform harnessOriginFollowTarget;
        [SerializeField] private LineRenderer lanyardALine;
        [SerializeField] private LineRenderer lanyardBLine;
        [SerializeField] private Vector3 harnessLocalOffset = new Vector3(0f, -0.35f, 0f);

        public AnchorPointId LanyardAAnchor { get; private set; } = AnchorPointId.None;
        public AnchorPointId LanyardBAnchor { get; private set; } = AnchorPointId.None;

        private Transform _anchorATransform;
        private Transform _anchorBTransform;
        private bool _nextClipUsesA = true;

        public bool HasAnyAnchorAttached => LanyardAAnchor != AnchorPointId.None || LanyardBAnchor != AnchorPointId.None;
        public int AttachedCount => (LanyardAAnchor != AnchorPointId.None ? 1 : 0) + (LanyardBAnchor != AnchorPointId.None ? 1 : 0);

        public void Configure(Transform followTarget, LineRenderer lineA, LineRenderer lineB)
        {
            harnessOriginFollowTarget = followTarget;
            lanyardALine = lineA;
            lanyardBLine = lineB;
            UpdateVisuals();
        }

        public bool IsAnchoredAt(AnchorPointId id)
        {
            return LanyardAAnchor == id || LanyardBAnchor == id;
        }

        public void ResetLanyards()
        {
            LanyardAAnchor = AnchorPointId.None;
            LanyardBAnchor = AnchorPointId.None;
            _anchorATransform = null;
            _anchorBTransform = null;
            _nextClipUsesA = true;
            UpdateVisuals();
        }

        /// <summary>
        /// Clips a free lanyard to the requested anchor, or toggles safely without violating 100% tie-off.
        /// </summary>
        public bool TryClipOrTransfer(AnchorPointId targetAnchor, Transform snapTransform, out string message, out bool isViolation)
        {
            isViolation = false;

            // Enforce step-by-step anchor progression when moving higher.
            if (targetAnchor == AnchorPointId.Mid && !IsAnchoredAt(AnchorPointId.Lower) && !IsAnchoredAt(AnchorPointId.Mid))
            {
                isViolation = true;
                message = "Must clip Lanyard A to the Lower Anchor before transferring to the Mid Anchor!";
                return false;
            }

            if (targetAnchor == AnchorPointId.Upper && !IsAnchoredAt(AnchorPointId.Mid) && !IsAnchoredAt(AnchorPointId.Upper))
            {
                isViolation = true;
                message = "Must remain anchored to the Mid Anchor before clipping onto the Upper Platform Anchor!";
                return false;
            }

            // If clicking an already-anchored ring when it is the ONLY anchor attached above ground -> violation!
            if (IsAnchoredAt(targetAnchor))
            {
                if (AttachedCount <= 1 && targetAnchor != AnchorPointId.Lower)
                {
                    isViolation = true;
                    message = "Cannot unclip your only attached lanyard above 1.8m! Clip your second lanyard to the next anchor first (100% Tie-Off).";
                    return false;
                }

                if (AttachedCount == 2)
                {
                    // Safely unclip the lanyard at this lower/old anchor
                    if (LanyardAAnchor == targetAnchor)
                    {
                        LanyardAAnchor = AnchorPointId.None;
                        _anchorATransform = null;
                        _nextClipUsesA = true;
                        UpdateVisuals();
                        message = $"Lanyard A unclipped from {targetAnchor}. Lanyard B remains safely anchored.";
                        return true;
                    }
                    if (LanyardBAnchor == targetAnchor)
                    {
                        LanyardBAnchor = AnchorPointId.None;
                        _anchorBTransform = null;
                        _nextClipUsesA = false;
                        UpdateVisuals();
                        message = $"Lanyard B unclipped from {targetAnchor}. Lanyard A remains safely anchored.";
                        return true;
                    }
                }

                message = $"Already anchored at {targetAnchor}. Proceed to next anchor or rung.";
                return false;
            }

            // Clip a free lanyard, or transfer the older lanyard if both are currently occupied
            if (LanyardAAnchor == AnchorPointId.None)
            {
                AttachLanyardA(targetAnchor, snapTransform);
                message = $"Lanyard A clipped to {targetAnchor} Anchor.";
                return true;
            }

            if (LanyardBAnchor == AnchorPointId.None)
            {
                AttachLanyardB(targetAnchor, snapTransform);
                message = $"Lanyard B clipped to {targetAnchor} Anchor (100% dual tie-off active!).";
                return true;
            }

            // Both lanyards are attached: leap-frog the lower/older one safely while the other stays clipped!
            if (_nextClipUsesA)
            {
                AttachLanyardA(targetAnchor, snapTransform);
                _nextClipUsesA = false;
                message = $"Lanyard A transferred to {targetAnchor} while Lanyard B stayed locked.";
            }
            else
            {
                AttachLanyardB(targetAnchor, snapTransform);
                _nextClipUsesA = true;
                message = $"Lanyard B transferred to {targetAnchor} while Lanyard A stayed locked.";
            }
            return true;
        }

        private void AttachLanyardA(AnchorPointId id, Transform t)
        {
            LanyardAAnchor = id;
            _anchorATransform = t;
            UpdateVisuals();
        }

        private void AttachLanyardB(AnchorPointId id, Transform t)
        {
            LanyardBAnchor = id;
            _anchorBTransform = t;
            UpdateVisuals();
        }

        private void LateUpdate()
        {
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            Vector3 origin = harnessOriginFollowTarget != null
                ? harnessOriginFollowTarget.TransformPoint(harnessLocalOffset)
                : transform.position;

            UpdateLine(lanyardALine, origin, _anchorATransform);
            UpdateLine(lanyardBLine, origin, _anchorBTransform);
        }

        private static void UpdateLine(LineRenderer lr, Vector3 origin, Transform target)
        {
            if (lr == null) return;
            if (target == null)
            {
                lr.enabled = false;
                return;
            }

            lr.enabled = true;
            lr.positionCount = 2;
            lr.SetPosition(0, origin);
            lr.SetPosition(1, target.position);
        }
    }
}
