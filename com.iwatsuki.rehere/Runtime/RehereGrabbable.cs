using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace Rehere
{
    /// <summary>
    /// Makes a reconstructed object grabbable with hands or a controller ray: a box collider
    /// around its meshes, a kinematic rigidbody (it stays where it is released, no gravity),
    /// and two-handed scaling.
    /// </summary>
    public static class RehereGrabbable
    {
        const float MinColliderSizeM = 0.05f;

        public static XRGrabInteractable Make(GameObject go)
        {
            var bounds = LocalMeshBounds(go.transform);
            var box = go.AddComponent<BoxCollider>();
            box.center = bounds.center;
            // An object without meshes still gets a small box, so it can be grabbed and removed from view
            box.size = Vector3.Max(bounds.size, Vector3.one * MinColliderSizeM);

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            // Added before the interactable, so it uses this transformer instead of a default one
            var transformer = go.AddComponent<XRGeneralGrabTransformer>();
            transformer.allowTwoHandedScaling = true;

            var grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true; // keep the grab point: a table is held where the hand touched it
            grab.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Multiple;
            LogInteractions(grab);
            return grab;
        }

        // Device testing: logcat shows whether a hand or the controller reaches an object (tag Unity, "[Rehere]")
        static void LogInteractions(XRGrabInteractable grab)
        {
            var name = grab.name;
            grab.hoverEntered.AddListener(e => Debug.Log($"[Rehere] hover {name} by {e.interactorObject.transform.name}"));
            grab.selectEntered.AddListener(e => Debug.Log($"[Rehere] grab {name} by {e.interactorObject.transform.name}"));
            grab.selectExited.AddListener(e => Debug.Log($"[Rehere] release {name}"));
        }

        /// <summary>Bounds of all meshes under the transform, in its local space.</summary>
        public static Bounds LocalMeshBounds(Transform root)
        {
            var hasBounds = false;
            var result = new Bounds();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                var toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var b = filter.sharedMesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = toRoot.MultiplyPoint3x4(corner);
                    if (!hasBounds) { result = new Bounds(p, Vector3.zero); hasBounds = true; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }
    }
}
