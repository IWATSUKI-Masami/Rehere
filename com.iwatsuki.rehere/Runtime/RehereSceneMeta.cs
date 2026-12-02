using System;
using System.Text;
using UnityEngine;

namespace Rehere
{
    /// <summary>
    /// Metadata of a scene exported with "XR" in one-image-to-3d-scene (the root node's extras.rehere).
    /// The GLB is in meters with the floor at y = 0; the photo's camera is above the origin.
    /// </summary>
    [Serializable]
    public class RehereSceneMeta
    {
        public string format;
        public int version;
        public string scene;
        public float metersPerUnit;
        /// <summary>"arrange-analysis" (real sizes estimated by the VLM) or "user-height"</summary>
        public string scaleSource;
        public float cameraHeightM;
        public RehereCameraMeta photoCamera;
        public RehereObjectMeta[] objects;
    }

    [Serializable]
    public class RehereCameraMeta
    {
        public float pitchDeg;
        public float hfovDeg;
    }

    [Serializable]
    public class RehereObjectMeta
    {
        public string node;
        public string id;
        public string label;
        /// <summary>"person" or "object"</summary>
        public string type;
    }

    /// <summary>Reads the Rehere metadata from the JSON chunk of a GLB.</summary>
    public static class RehereGlb
    {
        public const string Format = "one-image-to-3d-scene/xr";
        /// <summary>Newest version of the format this viewer understands</summary>
        public const int SupportedVersion = 1;
        public const string RootNodeName = "RehereScene";
        public const string ObjectsNodeName = "objects";

        const uint GlbMagic = 0x46546C67;     // "glTF"
        const uint JsonChunkType = 0x4E4F534A; // "JSON"
        const int HeaderSize = 12;
        const int ChunkHeaderSize = 8;

        /// <summary>The scene's metadata, or null for a GLB that was not exported for Rehere.</summary>
        public static RehereSceneMeta ReadMeta(byte[] glb)
        {
            var json = ReadJsonChunk(glb);
            if (json == null) return null;
            GltfJson gltf;
            try { gltf = JsonUtility.FromJson<GltfJson>(json); }
            catch (ArgumentException) { return null; } // invalid JSON
            if (gltf?.nodes == null) return null;
            foreach (var node in gltf.nodes)
            {
                var meta = node?.extras?.rehere;
                if (meta != null && meta.format == Format && meta.version >= 1 && meta.version <= SupportedVersion) return meta;
            }
            return null;
        }

        /// <summary>The JSON chunk as text, or null if the bytes are not a GLB.</summary>
        public static string ReadJsonChunk(byte[] glb)
        {
            if (glb == null || glb.Length < HeaderSize + ChunkHeaderSize) return null;
            if (BitConverter.ToUInt32(glb, 0) != GlbMagic) return null;
            var length = (int)BitConverter.ToUInt32(glb, HeaderSize);
            var type = BitConverter.ToUInt32(glb, HeaderSize + 4);
            var start = HeaderSize + ChunkHeaderSize;
            // Compared by subtraction: start + length can overflow for a corrupt length
            if (type != JsonChunkType || length <= 0 || length > glb.Length - start) return null;
            return Encoding.UTF8.GetString(glb, start, length);
        }

        // Only the fields Rehere needs; JsonUtility skips the rest of the glTF JSON
        [Serializable] class GltfJson { public GltfNode[] nodes; }
        [Serializable] class GltfNode { public string name; public GltfNodeExtras extras; }
        [Serializable] class GltfNodeExtras { public RehereSceneMeta rehere; }
    }
}
