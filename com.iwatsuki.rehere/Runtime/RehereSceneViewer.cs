using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.UI;

namespace Rehere
{
    /// <summary>
    /// Loads the scenes exported with "XR" in one-image-to-3d-scene and shows them at real scale:
    /// the floor of the scene on the real floor, and the photo's camera where the user stands,
    /// so the scene appears in front of the user as it was seen in the photo. Every object can be
    /// grabbed and moved, turned or scaled.
    ///
    /// Scenes come from the GLB files in <see cref="SceneFolder"/> (copied with adb push) and
    /// from the bundled TextAssets (a GLB renamed to .bytes).
    /// </summary>
    public class RehereSceneViewer : MonoBehaviour
    {
        public const string SceneFolderName = "Rehere";
        const float FloorStepM = 0.05f;
        const float FloorRefreshIntervalS = 1f;
        const float FloorFollowThresholdM = 0.01f;

        [SerializeField] RehereFloor floor;
        [Tooltip("GLB files exported with XR, renamed to .bytes")]
        [SerializeField] TextAsset[] bundledScenes = Array.Empty<TextAsset>();
        [SerializeField] Text status;
        [Tooltip("The control panel; \"In front\" also brings it back in front of the user")]
        [SerializeField] RehereLazyFollow panel;
        [SerializeField] bool loadOnStart = true;

        readonly List<SceneSource> sources = new List<SceneSource>();
        int index = -1;
        Transform anchor;
        GltfImport gltf;
        RehereSceneMeta meta;
        int objectCount;
        bool loading;
        string message = "";
        float nextFloorRefresh;
        float floorBaseY;
        bool floorFromPlane;
        bool destroyed;

        /// <summary>Folder on the device for scene files (Android: /sdcard/Android/data/&lt;package&gt;/files/Rehere).</summary>
        public static string SceneFolder => Path.Combine(Application.persistentDataPath, SceneFolderName);

        public RehereSceneMeta CurrentMeta => meta;
        public Transform CurrentAnchor => anchor;

        sealed class SceneSource
        {
            public string Name;
            public string Path;      // a file in SceneFolder, or null
            public TextAsset Asset;  // a bundled scene, or null
        }

        async void Start()
        {
            LogInteractors();
            RefreshSources();
            if (loadOnStart && sources.Count > 0) await LoadAsync(0);
            else UpdateStatus();
        }

        void Update()
        {
            // Plane detection may find the floor after the scene was placed: follow the plane. Without a
            // plane the floor stays where it was set (following the head would move the scene when the user crouches)
            if (anchor == null || loading || Time.unscaledTime < nextFloorRefresh) return;
            nextFloorRefresh = Time.unscaledTime + FloorRefreshIntervalS;
            var reading = floor.Measure();
            if (!reading.FromPlane || (floorFromPlane && Mathf.Abs(reading.Y - floorBaseY) < FloorFollowThresholdM)) return;
            floorBaseY = reading.Y;
            floorFromPlane = true;
            ApplyFloor();
            UpdateStatus();
        }

        void OnDestroy()
        {
            destroyed = true;
            Unload();
        }

        public void RefreshSources()
        {
            sources.Clear();
            try
            {
                Directory.CreateDirectory(SceneFolder);
                var files = Directory.GetFiles(SceneFolder, "*.glb");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var file in files)
                    sources.Add(new SceneSource { Name = System.IO.Path.GetFileNameWithoutExtension(file), Path = file });
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Rehere] Cannot read {SceneFolder}: {e.Message}");
                message = $"Cannot read the scene folder: {e.Message}";
            }
            foreach (var asset in bundledScenes)
                if (asset != null) sources.Add(new SceneSource { Name = asset.name, Asset = asset });
        }

        public async void Next() { Debug.Log("[Rehere] button Next"); await LoadAsync(index + 1); }

        public async void Previous() { Debug.Log("[Rehere] button Previous"); await LoadAsync(index - 1); }

        /// <summary>Loads the current scene again: objects go back to their places in the photo.</summary>
        public async void Reload()
        {
            Debug.Log("[Rehere] button Reset");
            if (loading) return;
            RefreshSources();
            await LoadAsync(Math.Max(index, 0));
        }

        public void FloorUp() { Debug.Log("[Rehere] button Floor up"); floor.Nudge(FloorStepM); ApplyFloor(); UpdateStatus(); }

        public void FloorDown() { Debug.Log("[Rehere] button Floor down"); floor.Nudge(-FloorStepM); ApplyFloor(); UpdateStatus(); }

        /// <summary>Device testing: the rig's interactors in logcat (which ones exist and are active)</summary>
        static void LogInteractors()
        {
            foreach (var i in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Debug.Log($"[Rehere] interactor {i.GetType().Name} '{i.name}' active={i.isActiveAndEnabled} layers={i.interactionLayers.value}");
        }

        /// <summary>
        /// Puts the photo's camera where the user stands and turns the scene so that it lies
        /// in the direction the user looks; the scene's floor goes on the real floor.
        /// Objects keep the places the user gave them.
        /// </summary>
        public void PlaceInFront()
        {
            if (panel != null) panel.Snap();
            if (anchor == null) return;
            var head = floor.Head;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);

            // The content's center relative to the photo's camera (at the anchor's origin)
            var center = RehereGrabbable.LocalMeshBounds(anchor).center;
            var yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            if (center.x * center.x + center.z * center.z > 1e-4f) yaw -= Mathf.Atan2(center.x, center.z) * Mathf.Rad2Deg;

            var reading = floor.Measure();
            floorBaseY = reading.Y;
            floorFromPlane = reading.FromPlane;
            anchor.SetPositionAndRotation(new Vector3(head.position.x, floorBaseY + floor.OffsetM, head.position.z), Quaternion.Euler(0f, yaw, 0f));
            UpdateStatus();
        }

        async Task LoadAsync(int i)
        {
            if (loading) return;
            if (sources.Count == 0)
            {
                message = $"No scenes. Copy GLB files exported with XR to {SceneFolder}";
                UpdateStatus();
                return;
            }
            loading = true;
            var source = sources[((i % sources.Count) + sources.Count) % sources.Count];
            message = $"Loading {source.Name}...";
            UpdateStatus();
            try
            {
                Unload();
                var bytes = source.Asset != null ? source.Asset.bytes : await ReadFileAsync(source.Path);
                if (!await ShowAsync(bytes)) return; // the viewer was destroyed while loading
                index = sources.IndexOf(source);
                message = "";
                PlaceInFront();
            }
            catch (Exception e)
            {
                // Callers are async void: every failure is shown here instead of escaping
                Debug.LogWarning($"[Rehere] Could not load {source.Name}: {e.Message}");
                message = $"Could not load {source.Name}: {e.Message}";
                Unload();
            }
            finally
            {
                loading = false;
                if (!destroyed) UpdateStatus();
            }
        }

        static async Task<byte[]> ReadFileAsync(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true);
            var bytes = new byte[stream.Length];
            var read = 0;
            while (read < bytes.Length)
            {
                var n = await stream.ReadAsync(bytes, read, bytes.Length - read);
                if (n == 0) throw new IOException("The file ended early.");
                read += n;
            }
            return bytes;
        }

        /// <summary>Creates the scene; false if the viewer was destroyed meanwhile (nothing is kept).</summary>
        async Task<bool> ShowAsync(byte[] bytes)
        {
            var sceneMeta = RehereGlb.ReadMeta(bytes)
                ?? throw new InvalidDataException("not a scene exported with XR in one-image-to-3d-scene (or a newer version)");
            var import = new GltfImport();
            Transform root = null;
            try
            {
                if (!await import.LoadGltfBinary(bytes)) throw new InvalidDataException("the GLB could not be read");
                if (destroyed) throw new OperationCanceledException();
                root = new GameObject($"Rehere: {sceneMeta.scene}").transform;
                if (!await import.InstantiateMainSceneAsync(root)) throw new InvalidDataException("the scene could not be created");
                if (destroyed) throw new OperationCanceledException();
            }
            catch (Exception e)
            {
                // The import owns the meshes, materials and textures: release them with the objects
                if (root != null) Destroy(root.gameObject);
                import.Dispose();
                if (e is OperationCanceledException) return false;
                throw;
            }
            gltf = import;
            anchor = root;
            meta = sceneMeta;
            objectCount = MakeObjectsGrabbable(root);
            return true;
        }

        static int MakeObjectsGrabbable(Transform root)
        {
            var objects = FindDeep(root, RehereGlb.ObjectsNodeName);
            if (objects == null) return 0;
            for (var i = 0; i < objects.childCount; i++) RehereGrabbable.Make(objects.GetChild(i).gameObject);
            return objects.childCount;
        }

        static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (var i = 0; i < parent.childCount; i++)
            {
                var found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        void ApplyFloor()
        {
            if (anchor == null) return;
            var p = anchor.position;
            var y = floorBaseY + floor.OffsetM;
            if (Mathf.Abs(p.y - y) > 1e-4f) anchor.position = new Vector3(p.x, y, p.z);
        }

        void Unload()
        {
            if (anchor != null) Destroy(anchor.gameObject);
            anchor = null;
            gltf?.Dispose();
            gltf = null;
            meta = null;
            objectCount = 0;
        }

        void UpdateStatus()
        {
            if (status == null) return;
            var lines = new List<string>();
            if (meta != null)
            {
                lines.Add($"<b>{EscapeRichText(meta.scene)}</b>  ({index + 1}/{sources.Count})");
                lines.Add($"{objectCount} objects, scale: {(meta.scaleSource == "arrange-analysis" ? "AI analysis" : "entered height")}");
            }
            lines.Add($"Floor: {(floorFromPlane ? "detected plane" : "eye height")}{(Mathf.Abs(floor.OffsetM) > 1e-4f ? $" {floor.OffsetM * 100f:+0;-0} cm" : "")}");
            if (!string.IsNullOrEmpty(message)) lines.Add(message);
            status.text = string.Join("\n", lines);
        }

        /// <summary>Breaks rich-text tags in a name, so a scene name cannot change the panel's formatting</summary>
        static string EscapeRichText(string text) => (text ?? "").Replace("<", "<\u200B");
    }
}
