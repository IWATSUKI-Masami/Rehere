using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Rehere.Editor
{
    /// <summary>
    /// Builds the device-independent part of a Rehere scene: the viewer, the floor, and a
    /// world-space control panel (scene, placement and floor buttons, status). Each device
    /// project calls it from its own scene builder after creating its rig.
    /// </summary>
    public static class RehereSceneSetup
    {
        static readonly Vector2 PanelSize = new Vector2(560f, 300f);
        const float PanelScale = 0.001f;
        static readonly Color PanelColor = new Color(0.08f, 0.12f, 0.25f, 0.85f);
        static readonly Color ButtonColor = new Color(0.35f, 0.75f, 1f);
        static readonly Color HandleColor = new Color(1f, 1f, 1f, 0.9f);
        const float HandleHeight = 40f;
        const float HandleDepth = 30f;

        /// <param name="head">The rig's camera</param>
        /// <param name="planes">The rig's plane manager, or null on devices without plane detection</param>
        /// <param name="panelPosition">Where the panel is shown in the Editor; at runtime it follows the head (RehereLazyFollow)</param>
        public static RehereSceneViewer Create(Camera head, ARPlaneManager planes, Vector3 panelPosition, TextAsset[] bundledScenes)
        {
            var go = new GameObject("Rehere");
            var floor = go.AddComponent<RehereFloor>();
            SetFields(floor, ("head", head.transform), ("planeManager", planes));

            var viewer = go.AddComponent<RehereSceneViewer>();
            var (status, panel) = CreatePanel(head, panelPosition, viewer);
            var so = new SerializedObject(viewer);
            so.FindProperty("floor").objectReferenceValue = floor;
            so.FindProperty("status").objectReferenceValue = status;
            so.FindProperty("panel").objectReferenceValue = panel;
            var scenes = so.FindProperty("bundledScenes");
            scenes.arraySize = bundledScenes.Length;
            for (var i = 0; i < bundledScenes.Length; i++) scenes.GetArrayElementAtIndex(i).objectReferenceValue = bundledScenes[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return viewer;
        }

        static (Text status, RehereLazyFollow panel) CreatePanel(Camera head, Vector3 position, RehereSceneViewer viewer)
        {
            var canvasGo = new GameObject("Rehere Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head;
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = PanelSize;
            rt.position = position;
            // Face the user standing at the origin
            rt.rotation = Quaternion.LookRotation(position - new Vector3(0f, position.y, 0f));
            rt.localScale = Vector3.one * PanelScale;

            var grab = CreateHandle(rt);
            var follow = canvasGo.AddComponent<RehereLazyFollow>();
            SetFields(follow, ("head", head.transform), ("grab", grab));

            var panel = CreateUiChild<Image>("Background", rt, Vector2.zero, Vector2.one);
            panel.color = PanelColor;

            var status = CreateUiChild<Text>("Status", rt, new Vector2(0f, 0.45f), Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, -12f));
            status.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            status.fontSize = 24;
            status.color = Color.white;
            status.supportRichText = true;
            status.text = "Rehere";

            var buttons = new (string label, UnityAction action)[]
            {
                ("◀ Scene", viewer.Previous), ("Scene ▶", viewer.Next), ("In front", viewer.PlaceInFront),
                ("Floor ▲", viewer.FloorUp), ("Floor ▼", viewer.FloorDown), ("Reset", viewer.Reload),
            };
            const int columns = 3;
            for (var i = 0; i < buttons.Length; i++)
            {
                var col = i % columns;
                var row = i / columns;
                var min = new Vector2(col / (float)columns, 0.22f - row * 0.2f + 0.02f);
                var max = new Vector2((col + 1) / (float)columns, 0.42f - row * 0.2f);
                CreateButton(rt, buttons[i].label, buttons[i].action, min, max);
            }
            return (status, follow);
        }

        /// <summary>A bar under the panel: pinch it (or point the ray at it and press) to move the panel.</summary>
        static XRGrabInteractable CreateHandle(RectTransform panel)
        {
            var bar = CreateUiChild<Image>("Handle", panel, new Vector2(0.3f, 0f), new Vector2(0.7f, 0f), new Vector2(0f, -HandleHeight - 10f), new Vector2(0f, -10f));
            bar.color = HandleColor;
            var box = bar.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(PanelSize.x * 0.4f, HandleHeight, HandleDepth);

            var body = panel.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var grab = panel.gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = false;
            grab.trackRotation = false; // the panel always turns to face the user
            grab.trackScale = false;
            grab.useDynamicAttach = true;
            return grab;
        }

        static void CreateButton(RectTransform parent, string label, UnityAction action, Vector2 anchorMin, Vector2 anchorMax)
        {
            var image = CreateUiChild<Image>($"{label} Button", parent, anchorMin, anchorMax, new Vector2(8f, 4f), new Vector2(-8f, -4f));
            image.color = ButtonColor;
            var button = image.gameObject.AddComponent<RehereButton>();
            UnityEventTools.AddPersistentListener(button.onClick, action);

            var text = CreateUiChild<Text>("Label", (RectTransform)image.transform, Vector2.zero, Vector2.one);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 26;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.black;
            text.text = label;
        }

        static T CreateUiChild<T>(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin = default, Vector2 offsetMax = default) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return go.AddComponent<T>();
        }

        static void SetFields(Object target, params (string name, Object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields) so.FindProperty(name).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
