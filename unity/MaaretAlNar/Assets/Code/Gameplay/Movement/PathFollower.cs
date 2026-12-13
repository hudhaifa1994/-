using System;
using System.Collections.Generic;
using UnityEngine;

namespace MaN.Gameplay.Movement
{
    /// <summary>
    /// متتبّع مسار بولي-لاين (Polyline follower) — حتمي وبلا Unity API ثقيل.
    ///
    /// لماذا لا نستخدم NavMeshAgent.Move؟ لأنه:
    ///   - يضيف avoidance إطاريًا غير حتمي.
    ///   - لا يسمح بمسار مُخزّن مسبقًا (Replay).
    ///
    /// هذا المتتبّع يقبل مسارًا جاهزًا (من NavMesh.CalculatePath أو من خط مستقيم)
    /// ويستهلكه نقطة بنقطة. إعادة حساب المسار تتم في طبقة أعلى كل X ثانية
    /// (path repath interval) فقط عند تغيّر الهدف أكثر من عتبة.
    /// </summary>
    public sealed class PathFollower
    {
        private readonly List<Vector3> _path = new();
        private int _index;

        /// <summary>عتبة القبول لكل نقطة وسيطة (متر).</summary>
        public float WaypointRadius { get; set; } = 8f;

        /// <summary>هل يوجد مسار نشط؟</summary>
        public bool HasPath => _path.Count > 0 && _index < _path.Count;

        /// <summary>الهدف النهائي (آخر نقطة في المسار).</summary>
        public Vector3 FinalDestination => _path.Count > 0 ? _path[_path.Count - 1] : Vector3.zero;

        /// <summary>النقطة الحالية المستهدفة.</summary>
        public Vector3 CurrentWaypoint => HasPath ? _path[_index] : Vector3.zero;

        public int RemainingWaypoints => Math.Max(0, _path.Count - _index);

        public IReadOnlyList<Vector3> Path => _path;

        /// <summary>يستبدل المسار (ينسخ القائمة لتفادي الأخطاء الخارجية).</summary>
        public void SetPath(IReadOnlyList<Vector3> path)
        {
            _path.Clear();
            _index = 0;

            if (path == null) return;

            foreach (var point in path)
            {
                if (_path.Count > 0 && (point - _path[_path.Count - 1]).sqrMagnitude < 0.0001f)
                    continue; // تجاهل النقاط المكررة

                _path.Add(point);
            }
        }

        /// <summary>مسار مستقيم (عند غياب NavMesh).</summary>
        public void SetStraightPath(Vector3 from, Vector3 to)
        {
            _path.Clear();
            _index = 0;
            _path.Add(from);
            _path.Add(to);
            _index = 1;
        }

        /// <summary>يلغي المسار.</summary>
        public void Clear()
        {
            _path.Clear();
            _index = 0;
        }

        /// <summary>
        /// يتقدّم على المسار: إننا قريبون من النقطة الحالية ننتقل للتالية.
        /// يُرجع النقطة التي يجب التحرك نحوها الآن (أو موقع الوحدة إن انتهى المسار).
        /// </summary>
        public Vector3 Advance(Vector3 currentPosition, float radiusOverride = -1f)
        {
            if (!HasPath) return currentPosition;

            float radius = radiusOverride > 0f ? radiusOverride : WaypointRadius;

            // نتقدّم أكثر من نقطة في خطوة واحدة (إن كان المسار كثيفًا)
            while (_index < _path.Count - 1)
            {
                Vector3 wp = _path[_index];
                float dx = wp.x - currentPosition.x;
                float dz = wp.z - currentPosition.z;

                if (dx * dx + dz * dz > radius * radius)
                    break;

                _index++;
            }

            return _path[_index];
        }

        /// <summary>هل وصلنا لنهاية المسار فعليًا؟</summary>
        public bool IsArrived(Vector3 currentPosition, float radius = 12f)
        {
            if (!HasPath) return true;

            Vector3 last = _path[_path.Count - 1];
            float dx = last.x - currentPosition.x;
            float dz = last.z - currentPosition.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>
        /// هل يستحق إعادة الحساب؟ (الهدف تغيّر بشكل جوهري)
        /// </summary>
        public bool ShouldRepath(Vector3 newDestination, float thresholdMeters = 25f)
        {
            if (!HasPath) return true;
            Vector3 last = _path[_path.Count - 1];
            float dx = last.x - newDestination.x;
            float dz = last.z - newDestination.z;
            return dx * dx + dz * dz > thresholdMeters * thresholdMeters;
        }

        /// <summary>طول المسار المتبقي (متر) — للتقدير والتقارير.</summary>
        public float RemainingDistance(Vector3 currentPosition)
        {
            if (!HasPath) return 0f;

            float total = 0f;
            Vector3 previous = currentPosition;

            for (int i = _index; i < _path.Count; i++)
            {
                Vector3 point = _path[i];
                total += new Vector2(point.x - previous.x, point.z - previous.z).magnitude;
                previous = point;
            }

            return total;
        }
    }
}
