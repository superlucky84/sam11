using NUnit.Framework;
using UnityEngine;

namespace Sam11.View.Tests
{
    /// <summary>수묵 화풍 (RQ-39, DC-49)</summary>
    public sealed class BrushworkTests
    {
        [Test]
        public void 수묵_셰이더를_쓸_수_있다()
        {
            Material ink = Art.Load("Ink");
            Assert.IsTrue(ink.shader.isSupported);
            foreach (string name in new[] { "_Chroma", "_Wide", "_Reach" }) Assert.IsTrue(ink.HasProperty(name), name);
            Object.DestroyImmediate(ink);
        }

        /// <summary>윤곽은 깊이와 면 방향의 그림에서 찾으므로, 그 그림에 그려지지 않는 것은 선이 생기지 않는다.</summary>
        [Test]
        public void 윤곽을_그릴_것은_모두_면_방향을_그린다()
        {
            foreach (string name in new[] { "Ground", "Building", "Foliage", "Grass", "Soldier", "Banner", "Mark" })
            {
                Material material = Art.Load(name);
                Assert.GreaterOrEqual(material.FindPass("DepthNormals"), 0, name);
                Object.DestroyImmediate(material);
            }
        }
    }
}
