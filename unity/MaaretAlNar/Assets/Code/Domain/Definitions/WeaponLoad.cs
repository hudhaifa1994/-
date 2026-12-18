using System;
using UnityEngine;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// إسناد سلاح لكمية: نوع السلاح + العدد + الذخيرة/الوقود.
    /// يُستخدم في UnitLoadout و في تعريف الوحدة.
    /// </summary>
    [Serializable]
    public sealed class WeaponLoad
    {
        [SerializeField, Tooltip("تعريف السلاح (ScriptableObject).")]
        private WeaponDefinition _weapon;

        [SerializeField, Tooltip("عدد النسخ (بنادق، رشاشات، منصات، مركبات).")]
        private int _count = 1;

        [SerializeField, Tooltip("الذخيرة الحالية (طلقة/قذيفة/صاروخ) لكل نسخة إجمالًا = roundsPerUnit × count.")]
        private int _rounds = 0;

        [SerializeField, Tooltip("الوقود الحالي (لتر) للمركبات — 0 لغير المركبات.")]
        private float _fuelLiters = 0f;

        [SerializeField, Tooltip("جاهزية كل نسخة (0..1). تُستخدم لحساب الفعالية.")]
        private float _serviceability = 1f;

        public WeaponDefinition Weapon => _weapon;
        public int Count => _count;
        public int Rounds => _rounds;
        public float FuelLiters => _fuelLiters;
        public float Serviceability => _serviceability;

        public WeaponLoad() { }

        public WeaponLoad(WeaponDefinition weapon, int count, int rounds, float fuelLiters = 0f, float serviceability = 1f)
        {
            _weapon = weapon;
            _count = count;
            _rounds = rounds;
            _fuelLiters = fuelLiters;
            _serviceability = serviceability;
        }

        /// <summary>الذخيرة لكل نسخة.</summary>
        public float RoundsPerUnit => _count > 0 ? (float)_rounds / _count : 0f;

        /// <summary>نسبة الذخيرة لمخزن كامل (افتراضيًا نستخدم 10 مخازن كسعة مرجعية).</summary>
        public float AmmoRatio
        {
            get
            {
                if (_weapon == null || _count <= 0) return 0f;
                int referenceCapacity = _weapon.MagazineSize * 10 * _count;
                return referenceCapacity > 0 ? Mathf.Clamp01((float)_rounds / referenceCapacity) : 0f;
            }
        }

        /// <summary>الفعالية (عدد × جاهزية).</summary>
        public float EffectiveCount => _count * Mathf.Clamp01(_serviceability);

        public bool IsValid(out string error)
        {
            if (_weapon == null)
            {
                error = "WeaponLoad: weapon فارغ.";
                return false;
            }

            if (_count < 0)
            {
                error = $"WeaponLoad: count سالب ({_count}).";
                return false;
            }

            if (_rounds < 0)
            {
                error = $"WeaponLoad: rounds سالب ({_rounds}).";
                return false;
            }

            if (_fuelLiters < 0f)
            {
                error = $"WeaponLoad: fuel سالب ({_fuelLiters}).";
                return false;
            }

            if (_serviceability < 0f || _serviceability > 1f)
            {
                error = $"WeaponLoad: serviceability خارج [0,1] ({_serviceability}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
