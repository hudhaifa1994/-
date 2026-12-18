using System;
using UnityEngine;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// تكوين القوة البشرية لوحدة — عدد الأفراد موزعًا على الحالات.
    ///
    /// القاعدة: Total = Ready + Wounded + Kia + Mia + Deserted.
    /// إذا <see cref="EnforceConsistency"/> = false، يُصحّح Total تلقائيًا.
    /// </summary>
    [Serializable]
    public sealed class PersonnelConfig
    {
        [SerializeField, Tooltip("العدد الكلي (المُخصص للوحدة).")]
        private int _total = 100;

        [SerializeField, Tooltip("الجاهزون للقتال الآن.")]
        private int _ready = 100;

        [SerializeField, Tooltip("الجرحى (يحتاجون إخلاء).")]
        private int _wounded = 0;

        [SerializeField, Tooltip("القتلى (خسارة دائمة).")]
        private int _kia = 0;

        [SerializeField, Tooltip("المفقودون (احتمال عودة).")]
        private int _mia = 0;

        [SerializeField, Tooltip("الهاربون/المنشقون.")]
        private int _deserted = 0;

        [SerializeField, Tooltip("تطبيق تصحيح تلقائي على Total ليطابق المجموع.")]
        private bool _enforceConsistency = true;

        public int Total => _total;
        public int Ready => _ready;
        public int Wounded => _wounded;
        public int Kia => _kia;
        public int Mia => _mia;
        public int Deserted => _deserted;
        public bool EnforceConsistency => _enforceConsistency;

        public PersonnelConfig() { }

        public PersonnelConfig(int total, int ready, int wounded = 0, int kia = 0, int mia = 0, int deserted = 0)
        {
            _total = total;
            _ready = ready;
            _wounded = wounded;
            _kia = kia;
            _mia = mia;
            _deserted = deserted;
            _total = ready + wounded + kia + mia + deserted;
        }

        /// <summary>مجموع الحالات الحيّة (بدون KIA وMIA وDeserted).</summary>
        public int PresentForDuty => _ready + _wounded;

        /// <summary>مجموع الأفراد محسوبًا من الحالات.</summary>
        public int ComputedTotal => _ready + _wounded + _kia + _mia + _deserted;

        /// <summary>نسبة الجاهزية (0..1).</summary>
        public float ReadyRatio => _total > 0 ? (float)_ready / _total : 0f;

        /// <summary>نسبة الفقدان الكلي (0..1).</summary>
        public float LossRatio => _total > 0 ? (float)(_kia + _mia + _deserted) / _total : 0f;

        /// <summary>التحقق من الاتساق.</summary>
        public bool IsValid(out string error)
        {
            if (_total <= 0)
            {
                error = "Total يجب أن يكون > 0.";
                return false;
            }

            if (_ready < 0 || _wounded < 0 || _kia < 0 || _mia < 0 || _deserted < 0)
            {
                error = "لا يمكن أن تكون أي حالة سالبة.";
                return false;
            }

            if (_ready > _total)
            {
                error = $"Ready ({_ready}) أكبر من Total ({_total}).";
                return false;
            }

            int computed = ComputedTotal;
            if (_enforceConsistency && computed != _total)
            {
                error = $"مجموع الحالات ({computed}) لا يساوي Total ({_total}). صحّح القيم أو فعّل التصحيح.";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>يُعيد نسخة معدّلة بجرحى/قتلى جدد (للاختبار والمحاكاة).</summary>
        public PersonnelConfig WithCasualties(int woundedDelta, int kiaDelta)
        {
            int newWounded = _wounded + woundedDelta;
            int readyLoss = woundedDelta + kiaDelta;
            int newReady = Math.Max(0, _ready - readyLoss);
            // إذا لم يكفِ الجاهز، نحوّل الفرق إلى KIA
            int shortfall = readyLoss - (_ready - newReady);
            int newKia = _kia + kiaDelta + Math.Max(0, shortfall);

            return new PersonnelConfig(_total, newReady, newWounded, newKia, _mia, _deserted);
        }

        public override string ToString() =>
            $"Total={_total} Ready={_ready} Wounded={_wounded} KIA={_kia} MIA={_mia}";
    }
}
