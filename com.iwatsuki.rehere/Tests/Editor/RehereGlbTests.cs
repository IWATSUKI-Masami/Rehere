using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Rehere.Tests
{
    public class RehereGlbTests
    {
        const string MetaJson =
            "{\"format\":\"one-image-to-3d-scene/xr\",\"version\":1,\"scene\":\"cafe-couple\",\"metersPerUnit\":0.98," +
            "\"scaleSource\":\"arrange-analysis\",\"cameraHeightM\":0.99,\"photoCamera\":{\"pitchDeg\":8,\"hfovDeg\":60}," +
            "\"objects\":[{\"node\":\"o1 table\",\"id\":\"model-1\",\"label\":\"table\",\"type\":\"object\"}," +
            "{\"node\":\"o2 woman\",\"id\":\"model-2\",\"label\":\"woman\",\"type\":\"person\"}]}";

        static byte[] Glb(string json, uint magic = 0x46546C67)
        {
            // JSON chunk padded to 4 bytes with spaces, as the glTF spec requires
            var text = Encoding.UTF8.GetBytes(json);
            var padded = (text.Length + 3) & ~3;
            var bytes = new List<byte>();
            bytes.AddRange(BitConverter.GetBytes(magic));
            bytes.AddRange(BitConverter.GetBytes(2u));
            bytes.AddRange(BitConverter.GetBytes((uint)(12 + 8 + padded)));
            bytes.AddRange(BitConverter.GetBytes((uint)padded));
            bytes.AddRange(BitConverter.GetBytes(0x4E4F534Au));
            bytes.AddRange(text);
            for (var i = text.Length; i < padded; i++) bytes.Add((byte)' ');
            return bytes.ToArray();
        }

        [Test]
        public void ReadMeta_ReturnsSceneMeta_FromRootNodeExtras()
        {
            var glb = Glb("{\"asset\":{\"version\":\"2.0\"},\"nodes\":[{\"name\":\"RehereScene\",\"scale\":[0.98,0.98,0.98]," +
                          "\"extras\":{\"rehere\":" + MetaJson + "}},{\"name\":\"objects\"}]}");

            var meta = RehereGlb.ReadMeta(glb);

            Assert.That(meta, Is.Not.Null);
            Assert.That(meta.scene, Is.EqualTo("cafe-couple"));
            Assert.That(meta.metersPerUnit, Is.EqualTo(0.98f).Within(1e-6f));
            Assert.That(meta.cameraHeightM, Is.EqualTo(0.99f).Within(1e-6f));
            Assert.That(meta.photoCamera.pitchDeg, Is.EqualTo(8f));
            Assert.That(meta.objects, Has.Length.EqualTo(2));
            Assert.That(meta.objects[1].type, Is.EqualTo("person"));
        }

        [Test]
        public void ReadMeta_FindsMeta_WhenOtherNodesHaveOtherExtras()
        {
            var glb = Glb("{\"nodes\":[{\"name\":\"o1 table\",\"extras\":{\"rehereObject\":{\"id\":\"model-1\"}}}," +
                          "{\"name\":\"RehereScene\",\"extras\":{\"rehere\":" + MetaJson + "}}]}");

            Assert.That(RehereGlb.ReadMeta(glb)?.scene, Is.EqualTo("cafe-couple"));
        }

        [Test]
        public void ReadMeta_ReturnsNull_ForGlbWithoutRehereMeta()
        {
            var glb = Glb("{\"nodes\":[{\"name\":\"Cube\"}]}");

            Assert.That(RehereGlb.ReadMeta(glb), Is.Null);
        }

        [Test]
        public void ReadMeta_ReturnsNull_ForOtherFormat()
        {
            var glb = Glb("{\"nodes\":[{\"extras\":{\"rehere\":{\"format\":\"something-else\"}}}]}");

            Assert.That(RehereGlb.ReadMeta(glb), Is.Null);
        }

        [Test]
        public void ReadMeta_ReturnsNull_ForBytesThatAreNotGlb()
        {
            Assert.That(RehereGlb.ReadMeta(Glb("{}", magic: 0x12345678)), Is.Null);
            Assert.That(RehereGlb.ReadMeta(new byte[] { 1, 2, 3 }), Is.Null);
            Assert.That(RehereGlb.ReadMeta(null), Is.Null);
        }

        [Test]
        public void ReadMeta_ReturnsNull_ForNewerVersion()
        {
            var glb = Glb("{\"nodes\":[{\"extras\":{\"rehere\":" + MetaJson.Replace("\"version\":1", "\"version\":2") + "}}]}");

            Assert.That(RehereGlb.ReadMeta(glb), Is.Null);
        }

        [Test]
        public void ReadMeta_ReturnsNull_ForInvalidJson()
        {
            Assert.That(RehereGlb.ReadMeta(Glb("{\"nodes\":[{\"name\":")), Is.Null);
        }

        [Test]
        public void ReadJsonChunk_ReturnsNull_WhenChunkLengthOverflows()
        {
            var glb = Glb("{}");
            BitConverter.GetBytes(0x7FFFFFF0u).CopyTo(glb, 12); // corrupt length: start + length overflows int

            Assert.That(RehereGlb.ReadJsonChunk(glb), Is.Null);
        }

        [Test]
        public void LocalMeshBounds_CoversChildMeshes_InRootSpace()
        {
            var root = new GameObject("root");
            try
            {
                var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = new Vector3(1f, 0.5f, 0f);
                child.transform.localScale = new Vector3(2f, 1f, 1f);
                root.transform.position = new Vector3(10f, 0f, 0f); // the root's own pose must not matter

                var bounds = RehereGrabbable.LocalMeshBounds(root.transform);

                Assert.That(bounds.center.x, Is.EqualTo(1f).Within(1e-5f));
                Assert.That(bounds.center.y, Is.EqualTo(0.5f).Within(1e-5f));
                Assert.That(bounds.size.x, Is.EqualTo(2f).Within(1e-5f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
