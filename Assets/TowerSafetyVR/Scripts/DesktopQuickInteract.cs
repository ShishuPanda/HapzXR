using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerSafetyVR
{
    /// <summary>
    /// Optional desktop Editor Play Mode convenience: displays a subtle look-reticle label
    /// and allows pressing [F] to trigger the aimed TowerInteractableItem alongside
    /// standard XR Device Simulator controller ray/grip interactions.
    /// </summary>
    public class DesktopQuickInteract : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private TMP_Text reticleHintText;
        [SerializeField] private float maxDistance = 5.5f;

        private TowerInteractableItem _currentTarget;

        public void Configure(Camera cam, TMP_Text hintText)
        {
            targetCamera = cam;
            reticleHintText = hintText;
        }

        private void Update()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
            }

            _currentTarget = null;
            Ray ray = new Ray(targetCamera.transform.position, targetCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                _currentTarget = hit.collider.GetComponentInParent<TowerInteractableItem>();
            }

            if (reticleHintText != null)
            {
                if (_currentTarget != null)
                {
                    reticleHintText.text = $"[+] {_currentTarget.gameObject.name}  (XR Ray / Press [F])";
                }
                else
                {
                    reticleHintText.text = "+";
                }
            }

            if (_currentTarget != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                _currentTarget.TriggerAction();
            }
        }
    }
}
