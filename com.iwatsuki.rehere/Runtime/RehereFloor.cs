using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Rehere
{
    /// <summary>One measurement of the floor height.</summary>
    public readonly struct FloorReading
    {
        public readonly float Y;
        public readonly bool FromPlane;

        public FloorReading(float y, bool fromPlane)
        {
            Y = y;
            FromPlane = fromPlane;
        }
    }

    /// <summary>
    /// Height of the real floor. Uses the lowest horizontal plane when plane detection is
    /// available (Air 2 Ultra, AURA); otherwise (XREAL One Pro + Eye) the head height minus
    /// an assumed eye height. A manual correction (<see cref="Nudge"/>) is added by the viewer.
    /// </summary>
    public class RehereFloor : MonoBehaviour
    {
        [SerializeField] Transform head;
        [Tooltip("Optional. Without it, or when the device has no plane detection, the eye height is used.")]
        [SerializeField] ARPlaneManager planeManager;
        [Tooltip("Assumed height of the eyes above the floor when there is no plane (standing adult).")]
        [SerializeField] float eyeHeightM = 1.55f;
        [Tooltip("A plane counts as the floor only if it is at least this far below the head.")]
        [SerializeField] float minDropBelowHeadM = 0.6f;
        [SerializeField] float minFloorAreaM2 = 0.3f;

        public Transform Head => head;

        /// <summary>Manual correction of the floor height (meters), set with the panel buttons.</summary>
        public float OffsetM { get; private set; }

        public void Nudge(float deltaM) => OffsetM += deltaM;

        public void ResetOffset() => OffsetM = 0f;

        /// <summary>The floor height now, without the manual correction.</summary>
        public FloorReading Measure() =>
            TryGetPlaneFloor(out var y) ? new FloorReading(y, true) : new FloorReading(head.position.y - eyeHeightM, false);

        bool TryGetPlaneFloor(out float floorY)
        {
            floorY = float.MaxValue;
            if (planeManager == null || !planeManager.enabled || planeManager.subsystem == null) return false;
            var maxY = head.position.y - minDropBelowHeadM;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.alignment != PlaneAlignment.HorizontalUp) continue;
                if (plane.size.x * plane.size.y < minFloorAreaM2) continue;
                var y = plane.transform.position.y;
                if (y < maxY && y < floorY) floorY = y;
            }
            return floorY != float.MaxValue;
        }
    }
}
