using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Rehere
{
    /// <summary>
    /// A corner grip that resizes a world-space panel: pinch it (directly or with the ray) and pull
    /// away from the panel's center to enlarge, toward it to shrink. The center stays in place.
    /// </summary>
    public class RehereResizeHandle : MonoBehaviour
    {
        const float MinDistanceM = 0.01f;

        [SerializeField] Transform panel;
        [SerializeField] XRBaseInteractable interactable;
        [SerializeField] float minScale = 0.0003f;
        [SerializeField] float maxScale = 0.0016f;

        IXRSelectInteractor interactor;
        float startScale;
        float startDistance;

        void OnEnable()
        {
            if (interactable == null) return;
            interactable.selectEntered.AddListener(OnGrabbed);
            interactable.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            if (interactable == null) return;
            interactable.selectEntered.RemoveListener(OnGrabbed);
            interactable.selectExited.RemoveListener(OnReleased);
            interactor = null;
        }

        void Update()
        {
            if (interactor == null || panel == null) return;
            var scale = Mathf.Clamp(startScale * DistanceFromCenter() / startDistance, minScale, maxScale);
            panel.localScale = Vector3.one * scale;
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            interactor = args.interactorObject;
            startScale = panel.localScale.x;
            startDistance = Mathf.Max(DistanceFromCenter(), MinDistanceM);
        }

        void OnReleased(SelectExitEventArgs _)
        {
            interactor = null;
            Debug.Log($"[Rehere] panel resized, scale {panel.localScale.x:0.0000}");
        }

        /// <summary>How far the hand's grab point is from the panel's center, in the panel's plane.</summary>
        float DistanceFromCenter()
        {
            var point = interactor.GetAttachTransform(interactable).position;
            return Vector3.ProjectOnPlane(point - panel.position, panel.forward).magnitude;
        }
    }
}
