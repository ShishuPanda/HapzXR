using UnityEngine;

namespace TowerSafetyVR
{
    /// <summary>
    /// Trigger volume that enforces spatial safety checks (tower base entry,
    /// mid/top climb checkpoints, and active RF radiation exclusion cone).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class HazardZoneTrigger : MonoBehaviour
    {
        [SerializeField] private HazardZoneType zoneType;

        public void Configure(HazardZoneType type)
        {
            zoneType = type;
            var col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            CheckTrigger(other);
        }

        private void OnTriggerStay(Collider other)
        {
            if (zoneType == HazardZoneType.RF_ExclusionCone)
            {
                CheckTrigger(other);
            }
        }

        private void CheckTrigger(Collider other)
        {
            if (TrainingSessionManager.Instance == null) return;

            // Accept either the XR Origin CharacterController or Main Camera / Player collider
            bool isPlayer = other.CompareTag("Player")
                || other.CompareTag("MainCamera")
                || other.GetComponent<CharacterController>() != null
                || other.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null;

            if (isPlayer)
            {
                TrainingSessionManager.Instance.EvaluateHazardZone(zoneType, other);
            }
        }
    }
}
