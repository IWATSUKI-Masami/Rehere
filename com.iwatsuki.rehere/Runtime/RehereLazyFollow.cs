using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Rehere
{
    /// <summary>
    /// Keeps a panel within view: it stays still while the user looks around a little, and
    /// glides back in front of the user when the user turns away or walks off. While one of its
    /// handles is held (title bar: move, corner: resize) it stays where the hand puts it, and after
    /// that it stays there like a window until <see cref="Snap"/> brings it back in front.
    /// </summary>
    public class RehereLazyFollow : MonoBehaviour
    {
        const float TrackingWaitS = 3f;
        const float SettledM = 0.01f;

        [SerializeField] Transform head;
        [Tooltip("Place relative to the head, turned with the head's heading: x right, y up, z forward (m)")]
        [SerializeField] Vector3 offset = new Vector3(-0.15f, -0.25f, 0.8f);
        [Tooltip("Follow when the panel is this far off the heading (degrees)")]
        [SerializeField] float maxAngleDeg = 35f;
        [Tooltip("Follow when the panel is this much farther or closer than its place (m)")]
        [SerializeField] float maxDriftM = 0.3f;
        [SerializeField] float followSpeed = 4f;
        [Tooltip("The panel's handles (move, resize): the panel does not follow while one is held")]
        [SerializeField] XRBaseInteractable[] handles = System.Array.Empty<XRBaseInteractable>();

        bool placed;
        bool following;
        bool pinned; // moved or resized by hand: stays there like a window until Snap (the "In front" button)
        float startTime;

        public Transform Head { get => head; set => head = value; }

        void Start() => startTime = Time.unscaledTime;

        void OnEnable()
        {
            foreach (var h in handles) if (h != null) h.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            foreach (var h in handles) if (h != null) h.selectExited.RemoveListener(OnReleased);
        }

        bool IsHeld()
        {
            foreach (var h in handles) if (h != null && h.isSelected) return true;
            return false;
        }

        /// <summary>Puts the panel at its place in front of the head at once.</summary>
        public void Snap()
        {
            if (head == null) return;
            transform.position = TargetPosition();
            FaceHead();
            placed = true;
            following = false;
            pinned = false;
        }

        void LateUpdate()
        {
            if (head == null) return;
            if (!placed)
            {
                // The head sits at the origin until tracking starts: wait for a pose (or give up waiting)
                if (head.localPosition.sqrMagnitude < 1e-6f && Time.unscaledTime - startTime < TrackingWaitS) return;
                Snap();
                return;
            }
            if (IsHeld() || pinned) { FaceHead(); return; }

            var target = TargetPosition();
            if (!following && IsOutOfView()) following = true;
            if (following)
            {
                transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
                if ((transform.position - target).sqrMagnitude < SettledM * SettledM) following = false;
            }
            FaceHead();
        }

        bool IsOutOfView()
        {
            var toPanel = transform.position - head.position;
            var flat = Vector3.ProjectOnPlane(toPanel, Vector3.up);
            var angle = Vector3.Angle(Heading(), flat.sqrMagnitude > 1e-6f ? flat : Heading());
            var distance = flat.magnitude;
            var wanted = new Vector2(offset.x, offset.z).magnitude;
            return angle > maxAngleDeg || Mathf.Abs(distance - wanted) > maxDriftM;
        }

        Vector3 TargetPosition() => head.position + Quaternion.LookRotation(Heading()) * offset;

        Vector3 Heading()
        {
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            return forward.normalized;
        }

        void FaceHead()
        {
            var away = transform.position - head.position;
            if (away.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        void OnReleased(UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs _)
        {
            // Keep the panel where the user put it: its offset in the head's heading frame
            offset = Quaternion.Inverse(Quaternion.LookRotation(Heading())) * (transform.position - head.position);
            following = false;
            pinned = true;
            Debug.Log($"[Rehere] panel moved, offset {offset}");
        }
    }
}
