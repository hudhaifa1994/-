using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Gameplay.Formations;
using MaN.Gameplay.Movement;
using UnityEngine;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// حلقة حركة المجموعات (MovementSystem المبسّط للمرحلة 4).
    ///
    /// لماذا ليست ECS بعد؟
    ///   - المرحلة 4 هدفها **إثبات المسار**: تشكيلات + NavMesh + كاميرات + 2000 فرد.
    ///   - عدد المجموعات في هذه المرحلة ≈ 100–200 (فصائل)، وهو رقم تستوعبه Update عادية.
    ///   - تحويلها لاحقًا إلى ECS (المرحلة 5) يعني إعادة كتابة نفس المعادلات في Job — 
    ///     لذلك **كل المنطق في KinematicBody/FormationOffsets نقي رياضي** (قابل للنقل حرفيًا).
    ///
    /// التصميم:
    ///   - Tick ثابت 20 هرتز (مطابق ADR-007: محاكاة حتمية).
    ///   - كل tick: تحديث التشكيلات (كل 0.5s)، ثم خطوة حركة لكل مجموعة.
    ///   - عرض (Interpolation) في Update منفصل → الحركة سلسة بلا ربطها بمعدل الرسم.
    ///
    /// هذا الفصل (Tick 20Hz / Render كل إطار) هو نفسه المطلوب في المرحلة 5،
    /// فلا إعادة هيكلة لاحقًا.
    /// </summary>
    public sealed class MovementSimulation
    {
        public const float TickRateHz = 20f;
        public const float TickDeltaTime = 1f / TickRateHz;

        private readonly List<CombatGroup> _groups;
        private readonly FormationPlanner _planner = new FormationPlanner();

        private float _accumulator;
        private float _formationRefreshTimer;

        public MovementSimulation(IReadOnlyList<CombatGroup> groups)
        {
            _groups = new List<CombatGroup>(groups ?? Array.Empty<CombatGroup>());
        }

        public IReadOnlyList<CombatGroup> Groups => _groups;
        public long TickCount { get; private set; }
        public bool IsRunning { get; set; } = true;

        /// <summary>مصدر ارتفاع الأرض (x,z)→y. يُترك فارغًا في الاختبارات.</summary>
        public Func<float, float, float> GroundSampler { get; set; }

        /// <summary>مضاعف سرعة الزمن (1 = عادي، 4 = تسريع للعرض).</summary>
        public float TimeScale { get; set; } = 1f;

        /// <summary>يُرفَع كل tick (بعد تحديث الحركة) — للـ HUD.</summary>
        public event Action<long> Ticked;

        /// <summary>يُرفَع عند وصول مجموعة لموقعها.</summary>
        public event Action<CombatGroup> GroupArrived;

        private readonly HashSet<string> _arrived = new();

        /// <summary>
        /// يُستدعى من Update. يُنفّذ 0..N ticks بحسب الزمن المنقضي.
        /// </summary>
        public void Advance(float deltaTime)
        {
            if (!IsRunning) return;

            _accumulator += deltaTime * Mathf.Max(0.01f, TimeScale);

            int steps = 0;
            while (_accumulator >= TickDeltaTime && steps < 5) // سقف 5 ticks/إطار (تفادي دوامة)
            {
                Tick();
                _accumulator -= TickDeltaTime;
                steps++;
            }
        }

        /// <summary>tick واحد حتمي.</summary>
        public void Tick()
        {
            TickCount++;

            // 1. تحديث التشكيلات كل 0.5 ثانية (أرخص من كل tick)
            _formationRefreshTimer -= TickDeltaTime;
            if (_formationRefreshTimer <= 0f)
            {
                _formationRefreshTimer = 0.5f;
                RefreshFormations();
            }

            // 2. حركة كل مجموعة
            foreach (var group in _groups)
            {
                if (group == null) continue;

                bool arrived = group.Step(TickDeltaTime);

                if (arrived && _arrived.Add(group.Id))
                    GroupArrived?.Invoke(group);
                else if (!arrived)
                    _arrived.Remove(group.Id);

                // 3. تثبيت الارتفاع على الأرض (بلا قفزات)
                if (GroundSampler != null)
                {
                    float groundY = GroundSampler(group.Body.Position.x, group.Body.Position.z);
                    Vector3 p = group.Body.Position;
                    p.y = Mathf.MoveTowards(p.y, groundY, group.Profile.ClimbRateMps * TickDeltaTime);
                    group.Body.Position = p;
                }
            }

            Ticked?.Invoke(TickCount);
        }

        /// <summary>
        /// يعيد توزيع الفتحات: كل أب يوزّع أبناءه حول مركزه.
        /// </summary>
        private void RefreshFormations()
        {
            // المستوى الأول: مجموعات بلا أب → تُدار مباشرة بأمر الحركة
            foreach (var group in _groups)
            {
                if (group.Parent != null) continue;
                if (group.Children.Count == 0) continue;

                float spacing = FormationPlanner.SpacingFor(group.Children);
                _planner.SpacingMeters = spacing;

                var formation = FormationOffsets.Recommend(group.Role, group.IsMoving, false);

                _planner.AssignSlots(
                    group,
                    group.Children,
                    group.OrderDestination,
                    group.Body.HeadingDegrees,
                    formation);
            }
        }

        /// <summary>يوقف كل الحركة فورًا (أمر Hold).</summary>
        public void HaltAll()
        {
            foreach (var group in _groups)
                group?.Body.Halt();
        }

        /// <summary>إحصاءات للعرض في الـ HUD.</summary>
        public string Describe()
        {
            int moving = 0, total = 0;

            foreach (var group in _groups)
            {
                if (group == null) continue;
                total++;
                if (group.IsMoving) moving++;
            }

            return $"مجموعات: {total} · متحركة: {moving} · ticks: {TickCount}";
        }
    }
}
