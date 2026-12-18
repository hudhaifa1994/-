using System;

namespace MaN.Simulation.Core
{
    /// <summary>
    /// مولّد أرقام عشوائية حتمي (xorshift64*) — بديل عن UnityEngine.Random.
    ///
    /// لماذا لا UnityEngine.Random؟
    ///   - حالة عامة مشتركة: أي كود آخر (مؤثرات، ذكاء اصطناعي) يستهلكها فيغيّر النتائج.
    ///   - تغيّر تنفيذه بين إصدارات Unity — يكسر إعادة التشغيل.
    ///
    /// التصميم:
    ///   - قيمة داخلية uint64 فقط → نسخ/حفظ الحالة بلا تخصيص.
    ///   - دالة <see cref="NextUInt"/> كارهة للتصفير (xorshift لا يعمل عند 0).
    ///   - توزيع [0,1) بدقة 2^-53 عبر 53 بتة من الخرج — أدق من UnityEngine.Random
    ///     (2^-24)، فلا يعاني تكرارًا دوريًا في ألعاب المحاكاة الطويلة.
    ///
    /// القاعدة الذهبية: **كل مصدر عشوائية في المحاكاة يمر من هنا**، وله بذرة معلنة.
    /// </summary>
    public struct DeterministicRandom
    {
        private ulong _state;

        /// <summary>البذرة الأصلية (للحفظ/إعادة التشغيل — لا تتغيّر بعد البناء).</summary>
        public int Seed { get; private set; }

        public DeterministicRandom(int seed)
        {
            // نمنع الصفر: xorshift يتوقف عنده
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : (ulong)(uint)seed * 0x2545F4914F6CDD1DUL;
            Seed = seed;

            // خلط أولي لتفادي بذور متقاربة تنتج سلاسل متقاربة
            for (int i = 0; i < 4; i++) NextUInt();
        }

        /// <summary>يُعيد الحالة الداخلية (للحفظ في Replay).</summary>
        public ulong State => _state;

        /// <summary>يستعيد الحالة (لإعادة التشغيل).</summary>
        public void Restore(ulong state, int seed)
        {
            _state = state == 0 ? 0x9E3779B97F4A7C15UL : state;
            Seed = seed;
        }

        /// <summary>xorshift64* — الفترة 2^64−1.</summary>
        public ulong NextUInt()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>[0, 2^32).</summary>
        public uint NextUInt32() => (uint)(NextUInt() >> 32);

        /// <summary>[0, 1) بدقة 2^-32.</summary>
        public double NextDouble() => (NextUInt() >> 11) * (1.0 / 9007199254740992.0);

        /// <summary>[0, 1).</summary>
        public float NextFloat() => (float)NextDouble();

        /// <summary>[min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>[min, max) لأعداد صحيحة.</summary>
        public int RangeInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;

            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt32() % span);
        }

        /// <summary>احتمال (0..1).</summary>
        public bool Chance(float probability)
        {
            if (probability <= 0f) return false;
            if (probability >= 1f) return true;
            return NextFloat() < probability;
        }

        /// <summary>عنصر عشوائي من قائمة غير فارغة (أو default).</summary>
        public T Pick<T>(System.Collections.Generic.IReadOnlyList<T> items)
        {
            if (items == null || items.Count == 0) return default;
            return items[RangeInt(0, items.Count)];
        }

        /// <summary>
        /// توزيع طبيعي تقريبي (مجموع 4 عينات موحّدة — مقصود وسريع، لا Box-Muller).
        ///
        /// الحساب: مجموع 4 متغيرات U(0,1) له متوسط 2 وتباين 4/12 = 1/3،
        /// أي انحراف معياري 0.577. لذا نُعيد (sum − 2) × 1.732 لنحصل على انحراف
        /// معياري **1.0** — وهو التطبيع المعتاد في نماذج الضجيج (الهدف: 68% من
        /// القيم داخل ±1). الحدود الطبيعية للناتج: ±3.46 (4 انحرافات) وهو مقبول
        /// للتشتيت التكتيكي، ونقصّ إلى ±3 لتفادي القيم الشاذة في معادلات الرماية.
        /// </summary>
        public float NextGaussianApprox()
        {
            float sum = NextFloat() + NextFloat() + NextFloat() + NextFloat();
            float z = (sum - 2f) * 1.7320508f;
            return z > 3f ? 3f : (z < -3f ? -3f : z);
        }
    }
}
