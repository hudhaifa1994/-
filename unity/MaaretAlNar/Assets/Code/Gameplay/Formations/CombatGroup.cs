using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Gameplay.Movement;
using UnityEngine;

namespace MaN.Gameplay.Formations
{
    /// <summary>
    /// مجموعة قتالية = الوحدة الذرّية التي تتحرك وتُقاتل في المحاكاة.
    ///
    /// لماذا «مجموعة» وليس «فردًا»؟
    ///   - 2000 فردًا × تفاعلات = أداء ينهار في المراحل 5-6.
    ///   - عقيدتًا: الفصيل (20-50 فردًا) هو أصغر وحدة تتلقى أمرًا وتناور.
    ///   - 2000 جندي يُختزلون إلى ~200 مجموعة (فصائل) → أداء وحتمية وتشكيلات منطقية.
    ///
    /// كل مجموعة تحمل مرجعًا لـ <see cref="Domain.Model.ArmyNode"/> الأصلي
    /// (شجرة الجيش من المرحلة 2) — فلا نفقد الهرمية ولا المعنويات.
    /// </summary>
    public sealed class CombatGroup
    {
        public string Id { get; }
        public string DisplayName { get; }

        /// <summary>العقدة التنظيمية المصدر (فصيل عادةً).</summary>
        public Domain.Model.ArmyNode Source { get; }

        public Affiliation Side { get; }
        public UnitRole Role { get; }
        public MovementType Movement { get; }
        public EchelonType Echelon => Source?.Echelon ?? EchelonType.Platoon;

        /// <summary>عدد الأفراد (من العقدة المصدر).</summary>
        public int Strength { get; }

        public KinematicBody Body;
        public MoveProfile Profile { get; private set; }

        /// <summary>الوحدة الأب (السرية) — للتجميع في التشكيلات والإحصاءات.</summary>
        public CombatGroup Parent { get; set; }
        public List<CombatGroup> Children { get; } = new();

        /// <summary>هل هذه المجموعة في تشكيل مُدار بواسطة الأب؟</summary>
        public bool InParentFormation = true;

        /// <summary>الموقع المطلوب (أمر الحركة الحالي) في فضاء WorldRoot المحلي.</summary>
        public Vector3 OrderDestination;
        public Vector3 FormationSlot;

        public CombatGroup(
            string id,
            Domain.Model.ArmyNode source,
            Vector3 position,
            MovementType movement,
            float environmentMovementMultiplier)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));

            Source = source;
            DisplayName = source?.Name ?? id;
            Side = source?.Affiliation ?? Affiliation.Friendly;
            Role = source?.Role ?? UnitRole.Infantry;
            Movement = movement;
            Strength = source?.TotalPersonnelInTree ?? 0;

            Body = new KinematicBody(position, source?.HeadingDegrees ?? 0f);
            Profile = MoveProfile.For(movement, environmentMovementMultiplier);
        }

        public bool IsMoving => Body.Speed > 0.05f;

        /// <summary>يُحدّث الملف الحركي عند تغيّر الطقس (بلا إعادة إنشاء).</summary>
        public void RefreshProfile(float environmentMovementMultiplier) =>
            Profile = MoveProfile.For(Movement, environmentMovementMultiplier);

        /// <summary>خطوة حركة واحدة نحو الموقع المطلوب.</summary>
        public bool Step(float deltaTime, float arrivalRadius = 2f) =>
            Body.StepTowards(FormationSlot, Profile, deltaTime, arrivalRadius);

        public override string ToString() =>
            $"{DisplayName} [{Side}] {Strength} فردًا @ {Body.Position}";
    }
}
