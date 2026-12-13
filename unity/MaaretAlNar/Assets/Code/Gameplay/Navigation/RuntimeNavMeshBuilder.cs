using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace MaN.Gameplay.Navigation
{
    /// <summary>
    /// يبني NavMesh وقت التشغيل فوق التضاريس المولَّدة (GDD §10.5).
    ///
    /// لماذا وقت التشغيل؟
    ///   - التضاريس تُبنى من DEM أثناء التحميل (المرحلة 1) — لا يوجد NavMesh مسبق.
    ///   - كل ساحة لها DEM مختلف (الحديدة/تعز/مأرب).
    ///   - بناء مسبق يستلزم 3 مشاهد ثقيلة؛ البناء الآلي أبسط.
    ///
    /// التكلفة: ~200-600 مللي على 8×8 كم بدقة 513 — مقبولة في شاشة التحميل.
    ///
    /// التحديد: طبقة AgentType واحدة للمشاة (radius 0.5)، وأخرى للمركبات (radius 2.5)
    /// عند توفر AgentTypes إضافية في إعدادات المشروع. الافتراضي: agent المشاة فقط
    /// (تفاديًا لفشل البناء إذا لم تُعرَّف أنواع إضافية في ProjectSettings/NavMeshAreas.asset).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RuntimeNavMeshBuilder : MonoBehaviour
    {
        [Header("المصادر")]
        [SerializeField, Tooltip("الجذر الذي يحتوي التضاريس (والمباني لاحقًا). يُبنى منه NavMesh.")]
        private Transform _buildRoot;

        [SerializeField, Tooltip("نوع الوكيل (0 = Humanoid الافتراضي).")]
        private int _agentTypeId = 0;

        [Header("معاملات البناء")]
        [SerializeField, Tooltip("دقة أخذ العينات (أصغر = أدق وأبطأ). 0.3 جيد لـ 8 كم.")]
        private float _voxelSize = 0.3f;

        [SerializeField, Tooltip("أقصى ارتفاع انحدار قابل للمشي (درجة).")]
        private float _maxSlopeDegrees = 40f;

        [Header("الحالة")]
        [SerializeField, ReadOnly] private bool _hasBuilt;
        [SerializeField, ReadOnly] private float _lastBuildMs;
        [SerializeField, ReadOnly] private int _polys;

        private NavMeshSurface _surface;

        public bool HasBuilt => _hasBuilt;
        public float LastBuildMilliseconds => _lastBuildMs;
        public int PolygonCount => _polys;
        public NavMeshSurface Surface => _surface;

        /// <summary>يُرفَع بعد البناء (أو الفشل) مع النتيجة.</summary>
        public event Action<bool, string> BuildCompleted;

        /// <summary>
        /// ينشئ NavMeshSurface ويبني. يمكن استدعاؤها بعد تحميل Terrain.
        /// تحفظ الدالة الأخطاء بدل رميها (المشهد يجب ألا ينهار).
        /// </summary>
        public IEnumerator BuildAsync(Action<bool, string> onDone = null)
        {
            if (_buildRoot == null)
                _buildRoot = transform;

            string error = null;
            bool success = false;

            yield return null; // نمنح Terrain فرصة للتهيئة

            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                _surface = GetComponent<NavMeshSurface>();
                if (_surface == null) _surface = gameObject.AddComponent<NavMeshSurface>();

                _surface.collectObjects = CollectObjects.Children;
                _surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                _surface.agentTypeID = _agentTypeId;
                _surface.voxelSize = _voxelSize;

                _surface.BuildNavMesh();

                sw.Stop();
                _lastBuildMs = (float)sw.Elapsed.TotalMilliseconds;

                var triangulation = NavMesh.CalculateTriangulation();
                _polys = triangulation.indices != null ? triangulation.indices.Length / 3 : 0;
                _hasBuilt = _polys > 0;

                if (!_hasBuilt)
                    error = "بُني NavMesh فارغ — تحقّق من TerrainCollider ووجود التضاريس تحت الجذر.";
                else
                    success = true;
            }
            catch (Exception ex)
            {
                sw.Stop();
                _lastBuildMs = (float)sw.Elapsed.TotalMilliseconds;
                error = $"فشل بناء NavMesh: {ex.Message}";
                Debug.LogException(ex);
            }

            if (success)
                Debug.Log($"[NavMesh] بناء ناجح: {_polys} مثلث في {_lastBuildMs:F0}ms.");
            else
                Debug.LogWarning($"[NavMesh] {error}");

            BuildCompleted?.Invoke(success, error);
            onDone?.Invoke(success, error);
        }

        /// <summary>نسخة بلا Coroutine للاختبارات/السيناريوهات المتزامنة.</summary>
        public bool BuildNow(out string error)
        {
            if (_buildRoot == null) _buildRoot = transform;

            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                _surface = GetComponent<NavMeshSurface>();
                if (_surface == null) _surface = gameObject.AddComponent<NavMeshSurface>();

                _surface.collectObjects = CollectObjects.Children;
                _surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                _surface.agentTypeID = _agentTypeId;
                _surface.voxelSize = _voxelSize;

                _surface.BuildNavMesh();

                sw.Stop();
                _lastBuildMs = (float)sw.Elapsed.TotalMilliseconds;

                var triangulation = NavMesh.CalculateTriangulation();
                _polys = triangulation.indices != null ? triangulation.indices.Length / 3 : 0;
                _hasBuilt = _polys > 0;

                error = _hasBuilt ? null : "بُني NavMesh فارغ.";
                return _hasBuilt;
            }
            catch (Exception ex)
            {
                sw.Stop();
                _lastBuildMs = (float)sw.Elapsed.TotalMilliseconds;
                error = $"فشل بناء NavMesh: {ex.Message}";
                return false;
            }
        }

        public void SetBuildRoot(Transform root) => _buildRoot = root;

        /// <summary>يبني مسارًا بين نقطتين عبر NavMesh، أو خطًا مستقيمًا إن فشل.</summary>
        public static List<Vector3> SamplePath(Vector3 from, Vector3 to, float sampleRadius = 30f)
        {
            var result = new List<Vector3>();

            if (NavMesh.SamplePosition(from, out NavMeshHit fromHit, sampleRadius, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(to, out NavMeshHit toHit, sampleRadius, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                {
                    result.AddRange(path.corners);
                    return result;
                }
            }

            // فلاي باك: خط مستقيم (الوحدة ستصل تقريبًا — أفضل من التوقف)
            result.Add(from);
            result.Add(to);
            return result;
        }

        /// <summary>يُسقِط نقطة على التضاريس (لاحتساب y).</summary>
        public static Vector3 SnapToGround(Vector3 position, float rayStartHeight = 500f, float rayLength = 2000f)
        {
            if (Physics.Raycast(
                    new Vector3(position.x, position.y + rayStartHeight, position.z),
                    Vector3.down,
                    out RaycastHit hit,
                    rayLength,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }

            if (NavMesh.SamplePosition(position, out NavMeshHit navHit, 50f, NavMesh.AllAreas))
                return navHit.position;

            return position;
        }
    }
}
