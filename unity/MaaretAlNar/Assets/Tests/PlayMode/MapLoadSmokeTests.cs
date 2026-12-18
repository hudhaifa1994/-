#if UNITY_EDITOR
using System.IO;
using System.Threading.Tasks;
using MaN.Map.Dem;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.PlayMode
{
    /// <summary>
    /// اختبار تشغيل كامل: تحميل خريطة من DEM مُولَّد (أو موجود) وبناء Terrain.
    ///
    /// القبول (معايير المرحلة 1):
    ///   - Terrain يُبنى بدقة صحيحة.
    ///   - الارتفاعات تقع في نطاق معقول.
    ///   - زمن التحميل قياسي (يُسجّل، وليس صرامة على CI).
    /// </summary>
    public sealed class MapLoadSmokeTests
    {
        private GameObject _worldRoot;
        private GameObject _georeferenceGo;
        private MapAnchor _anchor;

        [SetUp]
        public void SetUp()
        {
            _worldRoot = new GameObject("WorldRoot");
            _georeferenceGo = new GameObject("Georeference");
            _anchor = ScriptableObject.CreateInstance<MapAnchor>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_worldRoot);
            Object.DestroyImmediate(_georeferenceGo);
            Object.DestroyImmediate(_anchor);
        }

        [Test]
        public async Task LoadAsync_ProceduralFallback_BuildsTerrain()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "MaN_PlayMode_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                var definition = ScriptableObject.CreateInstance<MapDefinition>();
                var serialized = new UnityEditor.SerializedObject(definition);
                serialized.FindProperty("_anchor").objectReferenceValue = _anchor;
                serialized.FindProperty("_demMetadataRelativePath").stringValue = "Dem/does-not-exist.json";
                serialized.FindProperty("_allowProceduralFallback").boolValue = true;
                serialized.FindProperty("_heightmapResolution").intValue = 129;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var service = new MapLoaderService(msg => Debug.Log(msg));
                MapLoadResult result = await service.LoadAsync(
                    definition,
                    _worldRoot.transform,
                    mapOrigin: null,
                    generatedDemOutputDirectory: tempDir);

                Assert.IsTrue(result.Success, result.ErrorMessage);
                Assert.IsTrue(result.UsedProceduralFallback);
                Assert.That(result.DemWidth, Is.EqualTo(256));
                Assert.That(result.DemHeight, Is.EqualTo(256));
                Assert.That(result.MaxElevation, Is.GreaterThan(0f));

                var terrain = _worldRoot.GetComponentInChildren<Terrain>();
                Assert.IsNotNull(terrain);
                Assert.IsNotNull(terrain.terrainData);
                Assert.That(terrain.terrainData.heightmapResolution, Is.EqualTo(129));

                Object.DestroyImmediate(definition);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public async Task LoadAsync_MissingDem_WithoutFallback_FailsGracefully()
        {
            var definition = ScriptableObject.CreateInstance<MapDefinition>();
            var serialized = new UnityEditor.SerializedObject(definition);
            serialized.FindProperty("_anchor").objectReferenceValue = _anchor;
            serialized.FindProperty("_demMetadataRelativePath").stringValue = "Dem/does-not-exist.json";
            serialized.FindProperty("_allowProceduralFallback").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var service = new MapLoaderService(msg => { });
            MapLoadResult result = await service.LoadAsync(definition, _worldRoot.transform);

            Assert.IsFalse(result.Success);
            Assert.That(result.ErrorMessage, Does.Contain("DEM"));

            Object.DestroyImmediate(definition);
        }
    }
}
#endif
