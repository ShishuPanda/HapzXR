using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace TowerSafetyVR
{
    /// <summary>
    /// Reusable XRSimpleInteractable component for PPE, Weather Board, Tie-Off Anchors,
    /// LOTO controls, and RRU servicing targets, with Guided-Mode highlight pulsing.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class TowerInteractableItem : MonoBehaviour
    {
        [SerializeField] private InteractableActionType actionType;
        [SerializeField] private Transform anchorSnapPoint;
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private bool hideVisualOnComplete;
        [SerializeField] private GameObject visualToEnableOnComplete;
        [SerializeField] private Transform leverToRotateOnComplete;
        [SerializeField] private Vector3 completedLocalEuler = new Vector3(-55f, 0f, 0f);

        public Transform AnchorSnapPoint => anchorSnapPoint != null ? anchorSnapPoint : transform;

        private XRSimpleInteractable _interactable;
        private Color _baseColor = Color.white;
        private Vector3 _initialLeverEuler;
        private bool _isCompleted;
        private bool _isHovered;

        private void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<Renderer>();
            }
            if (targetRenderer != null && targetRenderer.material != null)
            {
                _baseColor = targetRenderer.material.color;
            }
            if (leverToRotateOnComplete != null)
            {
                _initialLeverEuler = leverToRotateOnComplete.localEulerAngles;
            }
        }

        private void OnEnable()
        {
            if (_interactable != null)
            {
                _interactable.selectEntered.AddListener(OnSelectEntered);
                _interactable.hoverEntered.AddListener(OnHoverEntered);
                _interactable.hoverExited.AddListener(OnHoverExited);
            }
        }

        private void OnDisable()
        {
            if (_interactable != null)
            {
                _interactable.selectEntered.RemoveListener(OnSelectEntered);
                _interactable.hoverEntered.RemoveListener(OnHoverEntered);
                _interactable.hoverExited.RemoveListener(OnHoverExited);
            }
        }

        public void Configure(
            InteractableActionType type,
            Renderer rend = null,
            Transform snapPoint = null,
            bool hideOnDone = false,
            GameObject enableOnDone = null,
            Transform lever = null)
        {
            actionType = type;
            if (rend != null) targetRenderer = rend;
            if (snapPoint != null) anchorSnapPoint = snapPoint;
            hideVisualOnComplete = hideOnDone;
            visualToEnableOnComplete = enableOnDone;
            leverToRotateOnComplete = lever;
            if (targetRenderer != null && targetRenderer.sharedMaterial != null)
            {
                _baseColor = targetRenderer.sharedMaterial.color;
            }
            if (leverToRotateOnComplete != null)
            {
                _initialLeverEuler = leverToRotateOnComplete.localEulerAngles;
            }
        }

        public void TriggerAction()
        {
            if (TrainingSessionManager.Instance != null)
            {
                TrainingSessionManager.Instance.HandleInteractableAction(actionType, this);
            }
        }

        public void MarkCompletedVisual(bool completed)
        {
            _isCompleted = completed;

            if (hideVisualOnComplete && targetRenderer != null)
            {
                targetRenderer.enabled = !completed;
            }

            if (visualToEnableOnComplete != null)
            {
                visualToEnableOnComplete.SetActive(completed);
            }

            if (leverToRotateOnComplete != null)
            {
                leverToRotateOnComplete.localEulerAngles = completed ? completedLocalEuler : _initialLeverEuler;
            }
        }

        public void ResetItemState()
        {
            MarkCompletedVisual(false);
            if (targetRenderer != null && targetRenderer.material != null)
            {
                targetRenderer.material.color = _baseColor;
                targetRenderer.material.SetColor("_EmissionColor", Color.black);
            }
        }

        private void Update()
        {
            if (targetRenderer == null || targetRenderer.material == null) return;

            var mgr = TrainingSessionManager.Instance;
            bool shouldHighlight = mgr != null
                && mgr.CurrentMode == TrainingMode.Guided
                && mgr.IsActionRecommendedNext(actionType);

            if (_isCompleted && actionType != InteractableActionType.Anchor_Lower && actionType != InteractableActionType.Anchor_Mid && actionType != InteractableActionType.Anchor_Upper)
            {
                targetRenderer.material.SetColor("_EmissionColor", new Color(0.05f, 0.35f, 0.1f));
                return;
            }

            if (_isHovered)
            {
                targetRenderer.material.SetColor("_EmissionColor", new Color(0.35f, 0.45f, 0.6f));
            }
            else if (shouldHighlight)
            {
                float pulse = 0.45f + 0.45f * Mathf.Sin(Time.time * 4.5f);
                targetRenderer.material.SetColor("_EmissionColor", new Color(0.15f, 0.65f, 0.9f) * pulse);
            }
            else
            {
                targetRenderer.material.SetColor("_EmissionColor", Color.black);
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            TriggerAction();
        }

        private void OnHoverEntered(HoverEnterEventArgs args)
        {
            _isHovered = true;
        }

        private void OnHoverExited(HoverExitEventArgs args)
        {
            _isHovered = false;
        }
    }
}
