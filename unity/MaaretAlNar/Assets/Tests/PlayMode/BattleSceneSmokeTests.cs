using System.Collections;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Gameplay.Battle;
using MaN.Gameplay.CameraRig;
using MaN.Gameplay.Navigation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MaN.Tests.PlayMode
{
    /// <summary>
    /// اختبارات تشغيل للمرحلة 4: النشر، حلقة المحاكاة، وتبديل الكاميرا تحت PlayMode.
    ///
    /// لماذا PlayMode وليس EditMode؟
    ///   - الكاميرات تحتاج دورة حياة MonoBehaviour (Awake/OnEnable).
    ///   - خلق Terrain + NavMesh عبر عدة إطارات لا يعمل في EditMode.
    ///
    /// هذه الاختبارات **لا تعتمد على DEM حقيقي**: تبني أرضًا مسطّحة بسيطة،
    /// فهي تعمل في CI بلا StreamingAssets.
    /// </summary>
    public sealed class BattleSceneSmokeTests
    {
        private GameObject _root;
        private readonly List<Object> _cleanup = new();

        [SetUp]
        public void SetUp() => _root = new GameObject("BattleTestRoot");

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _cleanup)
                if (asset != null) Object.DestroyImmediate(asset);

            _cleanup.Clear();

            if (_root != null) Object.DestroyImmediate(_root);
        }

        private T Track<T>(T asset) where T : Object
        {
            _cleanup.Add(asset);
            return asset;
        }

        // ── تشكيلات على مشهد حقيقي ──

        [UnityTest]
        public IEnumerator CombatGroupView_FollowsSimulatedGroup()
        {
            var node = new ArmyNode("plt", "فصيل", EchelonType.Platoon, UnitRole.Infantry, Affiliation.Friendly);
            var group = new CombatGroup("g", node, Vector3.zero, MovementType.Foot, 1f);
            group.FormationSlot = new Vector3(0f, 0f, 100f);

            var go = new GameObject("Marker");
            go.transform.SetParent(_root.transform, false);
            var view = go.AddComponent<CombatGroupView>();
            view.Bind(group);

            var simulation = new MovementSimulation(new List<CombatGroup> { group });

            for (int i = 0; i < 200; i++)
            {
                simulation.Tick();
                yield return null;
            }

            Assert.That(group.Body.Position.z, Is.GreaterThan(0.5f), "المجموعة تحركت فعليًا.");
            Assert.That(Vector3.Distance(go.transform.localPosition, group.Body.Position),
                Is.LessThan(5f), "العرض يجب أن يتبع المحاكاة.");
        }

        // ── الكاميرا تحت PlayMode ──

        [UnityTest]
        public IEnumerator CameraMode_SwitchesWithinBudget()
        {
            var camerasRoot = new GameObject("Cameras");
            camerasRoot.transform.SetParent(_root.transform, false);

            var rtsGo = new GameObject("RTS");
            rtsGo.transform.SetParent(camerasRoot.transform, false);
            rtsGo.AddComponent<Camera>();
            var rts = rtsGo.AddComponent<RtsCameraRig>();

            var fieldGo = new GameObject("Field");
            fieldGo.transform.SetParent(camerasRoot.transform, false);
            fieldGo.AddComponent<Camera>();
            var field = fieldGo.AddComponent<FieldCameraRig>();

            var controllerGo = new GameObject("Mode");
            controllerGo.transform.SetParent(camerasRoot.transform, false);
            var controller = controllerGo.AddComponent<CameraModeController>();

            Bind(controller, "_rtsRig", rts);
            Bind(controller, "_fieldRig", field);

            yield return null; // يتيح Start

            float ms = controller.SwitchTo(CameraModeController.Mode.Field);
            Assert.That(ms, Is.LessThan(100f), $"التبديل {ms:F2}ms يجب أن يكون تحت 100ms.");

            yield return null;

            Assert.That(controller.CurrentMode, Is.EqualTo(CameraModeController.Mode.Field));
            Assert.IsTrue(field.isActiveAndEnabled);
            Assert.IsFalse(rts.isActiveAndEnabled);
        }

        // ── NavMesh ──

        [UnityTest]
        public IEnumerator NavMeshBuilder_BuildsOverFlatTerrain()
        {
            var terrainRoot = new GameObject("TerrainRoot");
            terrainRoot.transform.SetParent(_root.transform, false);

            var data = new TerrainData
            {
                heightmapResolution = 65,
                size = new Vector3(500f, 20f, 500f)
            };

            var heights = new float[65, 65];
            data.SetHeights(0, 0, heights);

            var terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.transform.SetParent(terrainRoot.transform, false);
            terrainGo.name = "FlatTerrain";

            yield return null;

            var builderGo = new GameObject("NavBuilder");
            builderGo.transform.SetParent(_root.transform, false);
            var builder = builderGo.AddComponent<RuntimeNavMeshBuilder>();
            builder.SetBuildRoot(terrainRoot.transform);

            bool built = builder.BuildNow(out string error);

            Assert.IsTrue(built, $"فشل بناء NavMesh: {error}");
            Assert.That(builder.PolygonCount, Is.GreaterThan(0));

            // مسار بين نقطتين على الأرض المسطحة
            var path = RuntimeNavMeshBuilder.SamplePath(
                new Vector3(-100f, 0f, -100f),
                new Vector3(100f, 0f, 100f));

            Assert.That(path.Count, Is.GreaterThanOrEqualTo(2), "المسار يجب أن يحتوي نقاطًا.");

            Object.DestroyImmediate(data);
        }

        // ── أداة مساعدة ──

        private static void Bind(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public);

            Assert.IsNotNull(field, $"الحقل {fieldName} غير موجود في {target.GetType().Name}.");
            field.SetValue(target, value);
        }
    }
}
