using System;
using System.Collections.Generic;
using System.Linq;
using MaN.Domain.Definitions;

namespace MaN.Domain.Model
{
    /// <summary>
    /// عقدة في شجرة الجيش (Army → Brigade → Battalion → Company → Platoon).
    ///
    /// تُستخدم وقت التشغيل وفي شاشة الإعداد. قابلة للتعديل (Status mutable)
    /// لكن البنية (الأبناء/الأب/المعرّف) شبه ثابتة بعد البناء.
    ///
    /// كل عقدة تحمل:
    ///   - هوية تنظيمية (id/name/echelon/role).
    ///   - حالة (State) من Personnel/Weapons/Morale/Supply/Readiness.
    ///   - مرجع للقالب الأصلي (UnitTemplate) إن وُجد.
    ///   - قائمة أبناء مرتبة.
    /// </summary>
    public sealed class ArmyNode
    {
        // ── هوية ──
        public string Id { get; }
        public string Name { get; private set; }
        public string DisplayName => $"{Name}"; // placeholder للتوسعة
        public EchelonType Echelon { get; }
        public UnitRole Role { get; }
        public Affiliation Affiliation { get; }
        public ArmyNode Parent { get; private set; }
        public UnitTemplate SourceTemplate { get; }

        private readonly List<ArmyNode> _children = new();
        public IReadOnlyList<ArmyNode> Children => _children;

        // ── حالة ──
        public PersonnelConfig Personnel { get; private set; }
        public List<WeaponLoad> Weapons { get; }
        public float Morale { get; private set; }
        public float Cohesion { get; private set; }
        public float Supply { get; private set; }
        public float Readiness { get; private set; }
        public float CommsQuality { get; private set; }
        public TrainingLevel Training { get; private set; }

        // ── إحداثيات (جغرافية) ──
        public double LatitudeDeg { get; set; }
        public double LongitudeDeg { get; set; }
        public float HeadingDegrees { get; set; }

        // ── أوامر ──
        public MaN.Domain.Definitions.OrderType CurrentOrder { get; set; } = MaN.Domain.Definitions.OrderType.None;
        public DateTime? OrderIssuedUtc { get; set; }
        public DateTime? OrderEffectiveUtc { get; set; }

        // ── مساعدات ──

        public ArmyNode(
            string id,
            string name,
            EchelonType echelon,
            UnitRole role,
            Affiliation affiliation,
            UnitTemplate sourceTemplate = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("ArmyNode.id مطلوب.", nameof(id));

            Id = id;
            Name = name ?? id;
            Echelon = echelon;
            Role = role;
            Affiliation = affiliation;
            SourceTemplate = sourceTemplate;

            Personnel = new PersonnelConfig(1, 1);
            Weapons = new List<WeaponLoad>();
            Morale = 70f;
            Cohesion = 0.85f;
            Supply = 100f;
            Readiness = 100f;
            CommsQuality = 1f;
            Training = TrainingLevel.Regular;
        }

        /// <summary>يضيف ابنًا ويضبط الأب/الانتماء.</summary>
        public void AddChild(ArmyNode child)
        {
            if (child == null) throw new ArgumentNullException(nameof(child));
            if (child.Parent != null)
                throw new InvalidOperationException($"العقدة {child.Id} لها أب بالفعل.");
            if (child == this || IsDescendantOf(child))
                throw new InvalidOperationException("لا يمكن أن يكون الأب ابنًا لنفسه.");

            _children.Add(child);
            child.Parent = this;
        }

        public bool RemoveChild(ArmyNode child)
        {
            if (child == null) return false;
            bool removed = _children.Remove(child);
            if (removed) child.Parent = null;
            return removed;
        }

        /// <summary>هل هذه العقدة سليل لـ other؟</summary>
        public bool IsDescendantOf(ArmyNode other)
        {
            ArmyNode current = Parent;
            while (current != null)
            {
                if (current == other) return true;
                current = current.Parent;
            }
            return false;
        }

        /// <summary>المسافة الهرمية للجذر (0 = جذر).</summary>
        public int Depth
        {
            get
            {
                int depth = 0;
                ArmyNode current = Parent;
                while (current != null) { depth++; current = current.Parent; }
                return depth;
            }
        }

        /// <summary>
        /// عدد الأفراد القتاليين في هذه الشجرة = مجموع أوراقها (الفصائل/الجماعات).
        ///
        /// لماذا الأوراق فقط؟ عقدة القيادة (سرية/كتيبة/لواء) لا تملك أفرادًا مستقلين —
        /// أفرادها هم أفراد الفصائل التابعة. جمع الاثنين يعني عدّ الفرد مرتين (نفسLogic
        /// المطبَّق في ComputeBudgetCost وWeightedMorale).
        /// الأفراد في مقر مستقل (عقدة بلا أبناء) يُحتسبون طبيعيًا لأنهم أوراق.
        /// </summary>
        public int TotalPersonnelInTree
        {
            get
            {
                if (_children.Count == 0) return Personnel.Total;

                int total = 0;
                foreach (var child in _children) total += child.TotalPersonnelInTree;
                return total;
            }
        }

        /// <summary>عدد كل العقد في الشجرة.</summary>
        public int NodeCountInTree
        {
            get
            {
                int count = 1;
                foreach (var child in _children) count += child.NodeCountInTree;
                return count;
            }
        }

        /// <summary>تكرار كل العقد (DFS).</summary>
        public IEnumerable<ArmyNode> TraverseDepthFirst()
        {
            yield return this;
            foreach (var child in _children)
                foreach (var descendant in child.TraverseDepthFirst())
                    yield return descendant;
        }

        /// <summary>تكرار العقد في مستوى معين.</summary>
        public IEnumerable<ArmyNode> NodesAtEchelon(EchelonType echelon) =>
            TraverseDepthFirst().Where(n => n.Echelon == echelon);

        /// <summary>يُطبّق حالة Personnel جديدة.</summary>
        public void SetPersonnel(PersonnelConfig personnel)
        {
            if (personnel == null) throw new ArgumentNullException(nameof(personnel));
            if (!personnel.IsValid(out string error))
                throw new ArgumentException(error, nameof(personnel));
            Personnel = personnel;
        }

        /// <summary>يضيف سلاحًا/كمية. إذا وُجد نفس السلاح، يجمع العدد والذخيرة.</summary>
        public void AddWeapon(WeaponLoad load)
        {
            if (load == null) throw new ArgumentNullException(nameof(load));
            if (!load.IsValid(out string error))
                throw new ArgumentException(error, nameof(load));

            var existing = Weapons.FirstOrDefault(w => w.Weapon == load.Weapon);
            if (existing != null)
            {
                // نستبدل بالقيم المجمّعة (WeaponLoad غير قابل للتعديل)
                int index = Weapons.IndexOf(existing);
                Weapons[index] = new WeaponLoad(
                    existing.Weapon,
                    existing.Count + load.Count,
                    existing.Rounds + load.Rounds,
                    existing.FuelLiters + load.FuelLiters,
                    Math.Min(existing.Serviceability, load.Serviceability));
            }
            else
            {
                Weapons.Add(load);
            }
        }

        /// <summary>يضبط قيم الحالة الأساسية.</summary>
        public void SetState(float morale, float cohesion, float supply, float readiness, float commsQuality)
        {
            Morale = Clamp(morale, 0f, 100f);
            Cohesion = Clamp(cohesion, 0f, 1f);
            Supply = Clamp(supply, 0f, 100f);
            Readiness = Clamp(readiness, 0f, 100f);
            CommsQuality = Clamp(commsQuality, 0f, 1f);
        }

        public void SetTraining(TrainingLevel training) => Training = training;

        /// <summary>
        /// إجمالي قيمة الميزانية للعقدة وشجرتها.
        ///
        /// قاعدة مهمة: **العقد القيادية (التي لها أبناء) لا تُحتسب** — قيمتها هي مجموع أبنائها،
        /// واحتسابها معهم يعني عدّ الأفراد والأسلحة مرتين. نحتسب الأوراق (فصائل/جماعات) فقط،
        /// إضافة إلى أي عقدة بلا أبناء ولا قالب (مثل مقر مستقل).
        /// </summary>
        public long ComputeBudgetCost()
        {
            long total = 0;
            foreach (var node in TraverseDepthFirst())
            {
                if (node.Children.Count > 0) continue; // عقدة قيادية — تُحتسب عبر أبنائها

                if (node.SourceTemplate != null)
                {
                    total += node.SourceTemplate.TotalBudgetCost;
                }
                else
                {
                    total += node.Personnel.Total;
                    foreach (var w in node.Weapons)
                        if (w.Weapon != null) total += (long)w.Weapon.BudgetCost * w.Count;
                }
            }
            return total;
        }

        public bool IsValid(out string error)
        {
            if (!Personnel.IsValid(out string pError))
            {
                error = $"Personnel غير صالح في {Id}: {pError}";
                return false;
            }

            foreach (var weapon in Weapons)
            {
                if (!weapon.IsValid(out string wError))
                {
                    error = $"Weapon غير صالح في {Id}: {wError}";
                    return false;
                }
            }

            foreach (var child in _children)
            {
                if (!child.IsValid(out string cError))
                {
                    error = cError;
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static float Clamp(float value, float min, float max) =>
            value < min ? min : value > max ? max : value;

        public override string ToString() =>
            $"{Echelon}({Id}) {Name} [{Personnel.Total}] Morale={Morale:F0} Supply={Supply:F0}";
    }
}
