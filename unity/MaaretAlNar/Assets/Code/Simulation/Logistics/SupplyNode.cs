using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Combat;
using MaN.Simulation.Core;

namespace MaN.Simulation.Logistics
{
    /// <summary>نقطة إمداد (مستودع/ميناء) أو نقطة استهلاك (فصيل).</summary>
    public enum SupplyNodeKind
    {
        /// <summary>مصدر (ميناء، مستودع لواء).</summary>
        Source = 0,

        /// <summary>محطة وسيطة (سرية، نقطة تجميع).</summary>
        Relay = 1,

        /// <summary>مستهلك (فصيل).</summary>
        Consumer = 2
    }

    /// <summary>
    /// عقدة شبكة الإمداد.
    ///
    /// الفكرة العسكرية: الإمداد ليس رقمًا عالميًا، بل **شبكة**:
    ///
    ///     مصدر (ميناء) ──► محطة ──► فصيل
    ///                     │
    ///                  يُقطع (تدمير/حصار)
    ///
    /// عند قطع أي وصلة، ينقطع الإمداد عن كل ما بعدها. اختبار P5-AC-4 يتحقق من هذا.
    ///
    /// التمثيل خطي (قائمة) لا رسم بياني كامل: لكل فصيل **مسار** إلى مصدره.
    /// السبب: الوحدات في فضاء الجيش، وأقرب مصدر متاح محدد بمسافة + حالة.
    /// </summary>
    public sealed class SupplyNode
    {
        public string Id { get; }
        public SupplyNodeKind Kind { get; }
        /// <summary>الجانب الذي تنتمي له العقدة.</summary>
        public Affiliation Side { get; }

        /// <summary>الموقع المحلي (شرق، شمال) بالمتر.</summary>
        public float EastMeters { get; }
        public float NorthMeters { get; }

        /// <summary>هل المصدر يعمل؟ (تدمير مستودع = false).</summary>
        public bool IsOperational { get; set; } = true;

        /// <summary>ما بعد العقدة (الإمداد يمر منها).</summary>
        public SupplyNode Parent { get; set; }

        /// <summary>أبناء العقدة.</summary>
        public List<SupplyNode> Children { get; } = new();

        /// <summary>مخزون المصدر (وحدات إمداد). 0 للمستهلكين.</summary>
        public float Stock { get; set; }

        /// <summary>سعة النقل اليومية (وحدات إمداد/يوم).</summary>
        public float CapacityPerDay { get; }

        public SupplyNode(
            string id, SupplyNodeKind kind, Affiliation side,
            float eastMeters, float northMeters,
            float capacityPerDay = 100f, float stock = 1000f)
        {
            Id = string.IsNullOrWhiteSpace(id) ? throw new ArgumentException("Id مطلوب", nameof(id)) : id;
            Kind = kind;
            Side = side;
            EastMeters = eastMeters;
            NorthMeters = northMeters;
            CapacityPerDay = Math.Max(0f, capacityPerDay);
            Stock = Math.Max(0f, stock);
        }

        /// <summary>يربط فرعًا بهذه العقدة.</summary>
        public SupplyNode AddChild(SupplyNode child)
        {
            if (child == null) throw new ArgumentNullException(nameof(child));

            if (child.Parent != null)
                child.Parent.Children.Remove(child);

            child.Parent = this;
            Children.Add(child);
            return child;
        }

        /// <summary>
        /// هل تصل الإمداد إلى هذه العقدة؟ (كل عقدة في السلسلة حتى المصدر تعمل)
        /// </summary>
        public bool IsResupplied
        {
            get
            {
                SupplyNode current = this;

                while (current != null)
                {
                    if (!current.IsOperational) return false;
                    current = current.Parent;
                }

                return true;
            }
        }

        /// <summary>عدد الوصلات إلى المصدر (1 = مصدر مباشر).</summary>
        public int ChainLength
        {
            get
            {
                int count = 0;
                SupplyNode current = this;

                while (current != null) { count++; current = current.Parent; }

                return count;
            }
        }

        /// <summary>
        /// يُقلّد تدفّق الإمداد من الأعلى للأسفل (يُستدعى مرة يوميًا أو كل دقيقة لعب).
        /// </summary>
        public float DrawFromStock(float requested)
        {
            if (!IsResupplied || requested <= 0f) return 0f;

            // نأخذ من أول مصدر يعمل في السلسلة
            SupplyNode source = this;
            while (source.Parent != null) source = source.Parent;

            if (!source.IsOperational) return 0f;

            float available = Math.Min(requested, source.Stock);
            source.Stock -= available;

            return available;
        }

        public override string ToString() =>
            $"{Id} [{Kind}] {Side} ({EastMeters:F0}E,{NorthMeters:F0}N) → {(IsResupplied ? "مُمدَّد" : "منقطع")}";
    }
}
