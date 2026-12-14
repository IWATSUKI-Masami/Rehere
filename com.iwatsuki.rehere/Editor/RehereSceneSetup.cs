using System.Linq;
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
        static readonly Vector2 PanelSize = new Vector2(560f, 300f); // with two rows of buttons
        const float ButtonRowHeight = 60f;
        const float ButtonMargin = 6f;
        // 0.6 mm per pixel: the panel is about 34 cm wide (AURA's view is narrow); the corner grip resizes it
        const float PanelScale = 0.0006f;
        static readonly Color PanelColor = new Color(0.08f, 0.12f, 0.25f, 0.85f);
        static readonly Color ButtonColor = new Color(0.35f, 0.75f, 1f);
        static readonly Color HandleColor = new Color(1f, 1f, 1f, 0.9f);
        const float TitleHeight = 64f;
        const float GripSize = 84f;
        const float HandleDepth = 40f;

        /// <param name="head">The rig's camera</param>
        /// <param name="planes">The rig's plane manager, or null on devices without plane detection</param>
        /// <param name="panelPosition">Where the panel is shown in the Editor; at runtime it follows the head (RehereLazyFollow)</param>
        /// <param name="extraButtons">Device-specific buttons added after the standard ones (e.g. recording on XREAL)</param>
        public static RehereSceneViewer Create(Camera head, ARPlaneManager planes, Vector3 panelPosition, TextAsset[] bundledScenes,
            (string label, UnityAction action)[] extraButtons = null)
        {
            var go = new GameObject("Rehere");
            var floor = go.AddComponent<RehereFloor>();
            SetFields(floor, ("head", head.transform), ("planeManager", planes));

            var viewer = go.AddComponent<RehereSceneViewer>();
            var (status, panel) = CreatePanel(head, panelPosition, viewer, extraButtons ?? new (string, UnityAction)[0]);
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

        static (Text status, RehereLazyFollow panel) CreatePanel(Camera head, Vector3 position, RehereSceneViewer viewer, (string label, UnityAction action)[] extraButtons)
        {
            var buttons = new (string label, UnityAction action)[]
            {
                ("◀ Scene", viewer.Previous), ("Scene ▶", viewer.Next), ("In front", viewer.PlaceInFront),
                ("Floor ▲", viewer.FloorUp), ("Floor ▼", viewer.FloorDown), ("Reset", viewer.Reload),
            }.Concat(extraButtons).ToArray();
            const int columns = 3;
            var rows = (buttons.Length + columns - 1) / columns;
            // The status text on top, the buttons in rows below; extra rows make the panel taller
            var height = PanelSize.y + Mathf.Max(0, rows - 2) * ButtonRowHeight;

            var canvasGo = new GameObject("Rehere Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head;
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = new Vector2(PanelSize.x, height);
            rt.position = position;
            // Face the user standing at the origin
            rt.rotation = Quaternion.LookRotation(position - new Vector3(0f, position.y, 0f));
            rt.localScale = Vector3.one * PanelScale;

            var move = CreateTitleBar(rt);
            var resize = CreateResizeGrip(rt);
            var follow = canvasGo.AddComponent<RehereLazyFollow>();
            var followSo = new SerializedObject(follow);
            followSo.FindProperty("head").objectReferenceValue = head.transform;
            var handles = followSo.FindProperty("handles");
            handles.arraySize = 2;
            handles.GetArrayElementAtIndex(0).objectReferenceValue = move;
            handles.GetArrayElementAtIndex(1).objectReferenceValue = resize;
            followSo.ApplyModifiedPropertiesWithoutUndo();

            var panel = CreateUiChild<Image>("Background", rt, Vector2.zero, Vector2.one);
            panel.color = PanelColor;
            panel.transform.SetAsFirstSibling(); // behind the handles made above

            var status = CreateUiChild<Text>("Status", rt, new Vector2(0f, (rows * ButtonRowHeight + 15f) / height), Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, -12f));
            status.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            status.fontSize = 24;
            status.color = Color.white;
            status.supportRichText = true;
            status.text = "Rehere";

            for (var i = 0; i < buttons.Length; i++)
            {
                var col = i % columns;
                var bottom = ButtonMargin + (rows - 1 - i / columns) * ButtonRowHeight;
                var min = new Vector2(col / (float)columns, bottom / height);
                var max = new Vector2((col + 1) / (float)columns, (bottom + ButtonRowHeight) / height);
                CreateButton(rt, buttons[i].label, buttons[i].action, min, max);
            }
            resize.transform.SetAsLastSibling(); // the grip overlaps the corner: draw it on top
            return (status, follow);
        }

        /// <summary>A title bar above the panel: pinch it (directly or with the ray) to move the panel.</summary>
        static XRSimpleInteractable CreateTitleBar(RectTransform panel)
        {
            var bar = CreateUiChild<Image>("Title Bar", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 6f), new Vector2(0f, 6f + TitleHeight));
            bar.color = HandleColor;
            bar.raycastTarget = false; // the hand ray must hit the collider (grab), not the canvas (UI press)
            var label = CreateLabel((RectTransform)bar.transform, "Rehere   ✥ move", 24);
            label.alignment = TextAnchor.MiddleLeft;
            ((RectTransform)label.transform).offsetMin = new Vector2(16f, 0f);
            var box = bar.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(PanelSize.x, TitleHeight, HandleDepth);

            var interactable = bar.gameObject.AddComponent<XRSimpleInteractable>();
            SetColliders(interactable, box);
            var move = bar.gameObject.AddComponent<RehereMoveHandle>();
            SetFields(move, ("panel", panel), ("interactable", interactable));
            return interactable;
        }

        /// <summary>A grip at the bottom-right corner: pinch it and pull outward to enlarge, inward to shrink.</summary>
        static XRSimpleInteractable CreateResizeGrip(RectTransform panel)
        {
            var grip = CreateUiChild<Image>("Resize Grip", panel, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(6f, -GripSize - 6f), new Vector2(GripSize + 6f, -6f));
            grip.color = HandleColor;
            grip.raycastTarget = false; // outside the panel's corner; the ray hits the collider, not the canvas
            CreateLabel((RectTransform)grip.transform, "⤡", 48);
            var box = grip.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(GripSize, GripSize, HandleDepth);

            var interactable = grip.gameObject.AddComponent<XRSimpleInteractable>();
            SetColliders(interactable, box);
            var resize = grip.gameObject.AddComponent<RehereResizeHandle>();
            SetFields(resize, ("panel", panel), ("interactable", interactable));
            return interactable;
        }

        static void SetColliders(XRBaseInteractable interactable, Collider collider)
        {
            var so = new SerializedObject(interactable);
            var list = so.FindProperty("m_Colliders");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = collider;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Text CreateLabel(RectTransform parent, string text, int fontSize)
        {
            var label = CreateUiChild<Text>("Label", parent, Vector2.zero, Vector2.one);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.black;
            label.raycastTarget = false;
            label.text = text;
            return label;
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
