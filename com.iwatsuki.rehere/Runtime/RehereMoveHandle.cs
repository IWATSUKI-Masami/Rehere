using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Rehere
{
    /// <summary>
    /// A title bar that moves a world-space panel: pinch it (directly or with the ray) and the panel
    /// keeps its place relative to the grab point. Moves the transform directly; an XRGrabInteractable
    /// with a rigidbody did not move the canvas on AURA (the ray bent and the panel stayed).
    /// </summary>
    public class RehereMoveHandle : MonoBehaviour
    {
        [SerializeField] Transform panel;
        [SerializeField] XRBaseInteractable interactable;

        IXRSelectInteractor interactor;
        Vector3 grabOffset;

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
            panel.position = GrabPoint() + grabOffset;
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            interactor = args.interactorObject;
            grabOffset = panel.position - GrabPoint();
        }

        void OnReleased(SelectExitEventArgs _) => interactor = null;

        Vector3 GrabPoint() => interactor.GetAttachTransform(interactable).position;
    }
}
