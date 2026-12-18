using System;
using System.Collections.Generic;
using UnityEngine;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// قالب وحدة (ScriptableObject): يصف فصيل/سرية/كتيبة نموذجية بكل مكوناتها.
    /// يستخدمه ArmyBuilder لتوليد شجرة الجيش تلقائيًا مع التوسيع العشوائي المضبوط.
    ///
    /// المركزية: القوالب لا تحمل حالة وقت التشغيل — كل تخصيص يعيد نسخًا في RuntimeModel.
    /// </summary>
    [CreateAssetMenu(fileName = "UnitTemplate", menuName = "MaN/Domain/Unit Template", order = 11)]
    public sealed class UnitTemplate : ScriptableObject
    {
        [Header("الهوية التنظيمية")]
        [SerializeField] private string _id = "inf-platoon";
        [SerializeField] private string _displayName = "فصيل مشاة";
        [SerializeField] private string _displayNameEn = "Infantry Platoon";
        [SerializeField] private EchelonType _echelon = EchelonType.Platoon;
        [SerializeField] private UnitRole _role = UnitRole.Infantry;

        [Header("التكوين البشري")]
        [SerializeField, Tooltip("العدد النموذجي للأفراد (وسطي).")]
        private int _nominalStrength = 36;

        [SerializeField, Tooltip("مدى التباين في القوة عند التوليد (±).")]
        private int _strengthVariance = 4;

        [SerializeField] private TrainingLevel _training = TrainingLevel.Regular;

        [Header("التكوين الفتاك")]
        [SerializeField] private List<WeaponLoad> _weapons = new List<WeaponLoad>();

        [Header("الأداء الأساسي")]
        [SerializeField, Tooltip("معنويات البداية (0..100).")]
        private float _baseMorale = 70f;

        [SerializeField, Tooltip("تماسك البداية (0..1).")]
        private float _baseCohesion = 0.85f;

        [SerializeField, Tooltip("سرعة الحركة (م/ث) — مشاة عادية ~1.4.")]
        private float _movementSpeedMps = 1.4f;

        [SerializeField] private MovementType _movementType = MovementType.Foot;

        [SerializeField, Tooltip("نطاق الرؤية الأساسي (متر) — يُعدّل بالطقس/الليل.")]
        private float _visualRangeMeters = 1000f;

        [SerializeField, Tooltip("قيمة نقاط الميزانية الأساسية (بشري) — تُضاف لتكلفة الأسلحة.")]
        private int _baseBudgetCost = 0;

        [Header("القدرات التكتيكية")]
        [SerializeField, Tooltip("هل يمكنه التموضع/التمركز (Hold/Defend)؟")]
        private bool _canFortify = true;

        [SerializeField, Tooltip("هل يمكنه استدعاء نيران غير مباشرة؟")]
        private bool _canCallFireSupport = false;

        [SerializeField, Tooltip("مدى استدعاء النيران (متر).")]
        private float _fireSupportRangeMeters = 0f;

        [Header("التمثيل البصري (المرحلة 7+)")]
        [SerializeField, Tooltip("معرّف النموذج/الـ prefab المستخدم لعرض الوحدة.")]
        private string _prefabId = "";

        [SerializeField, Tooltip("معرّف مجموعة الأنيمايشن.")]
        private string _animationSetId = "";

        // خصائص
        public string Id => _id;
        public string DisplayName => _displayName;
        public string DisplayNameEn => _displayNameEn;
        public EchelonType Echelon => _echelon;
        public UnitRole Role => _role;
        public int NominalStrength => _nominalStrength;
        public int StrengthVariance => _strengthVariance;
        public TrainingLevel Training => _training;
        public IReadOnlyList<WeaponLoad> Weapons => _weapons;
        public float BaseMorale => _baseMorale;
        public float BaseCohesion => _baseCohesion;
        public float MovementSpeedMps => _movementSpeedMps;
        public MovementType MovementType => _movementType;
        public float VisualRangeMeters => _visualRangeMeters;
        public int BaseBudgetCost => _baseBudgetCost;
        public bool CanFortify => _canFortify;
        public bool CanCallFireSupport => _canCallFireSupport;
        public float FireSupportRangeMeters => _fireSupportRangeMeters;
        public string PrefabId => _prefabId;
        public string AnimationSetId => _animationSetId;

        /// <summary>تكلفة الأسلحة في الميزانية.</summary>
        public long WeaponsBudgetCost
        {
            get
            {
                long sum = 0;
                foreach (var load in _weapons)
                {
                    if (load?.Weapon == null) continue;
                    sum += (long)load.Weapon.BudgetCost * load.Count;
                    if (load.Weapon.RoundsPerBudgetPoint > 0 && load.Rounds > 0)
                        sum += load.Rounds / load.Weapon.RoundsPerBudgetPoint;
                }
                return sum;
            }
        }

        /// <summary>التكلفة الكلية للقالب أن يُبنى افتراضيًا.</summary>
        public long TotalBudgetCost => _baseBudgetCost + WeaponsBudgetCost;

#if UNITY_EDITOR
        /// <summary>
        /// يملأ القالب من أدوات المحرر (مُتحقَّق وقت الترجمة) ثم يضيف الأسلحة.
        /// </summary>
        public void EditorConfigure(
            string id, string displayName, string displayNameEn,
            EchelonType echelon, UnitRole role, int nominalStrength, int strengthVariance,
            TrainingLevel training, float baseMorale, float baseCohesion,
            float movementSpeedMps, MovementType movementType, float visualRangeMeters,
            int baseBudgetCost, bool canFortify, bool canCallFireSupport, float fireSupportRangeMeters)
        {
            _id = id;
            _displayName = displayName;
            _displayNameEn = displayNameEn;
            _echelon = echelon;
            _role = role;
            _nominalStrength = nominalStrength;
            _strengthVariance = strengthVariance;
            _training = training;
            _baseMorale = baseMorale;
            _baseCohesion = baseCohesion;
            _movementSpeedMps = movementSpeedMps;
            _movementType = movementType;
            _visualRangeMeters = visualRangeMeters;
            _baseBudgetCost = baseBudgetCost;
            _canFortify = canFortify;
            _canCallFireSupport = canCallFireSupport;
            _fireSupportRangeMeters = fireSupportRangeMeters;
        }

        /// <summary>يستبدل قائمة الأسلحة بالكامل (يُستخدم من مكتبة القوالب).</summary>
        public void EditorSetWeapons(List<WeaponLoad> loads)
        {
            _weapons = loads ?? new List<WeaponLoad>();
        }
#endif

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(_id))
            {
                error = "UnitTemplate.id فارغ.";
                return false;
            }

            if (!Enum.IsDefined(typeof(EchelonType), _echelon))
            {
                error = "Echelon غير معرّف.";
                return false;
            }

            if (_nominalStrength <= 0)
            {
                error = "nominalStrength يجب أن يكون > 0.";
                return false;
            }

            if (_baseMorale < 0f || _baseMorale > 100f)
            {
                error = $"baseMorale خارج [0,100]: {_baseMorale}";
                return false;
            }

            if (_baseCohesion < 0f || _baseCohesion > 1f)
            {
                error = $"baseCohesion خارج [0,1]: {_baseCohesion}";
                return false;
            }

            if (_movementSpeedMps < 0f || _visualRangeMeters < 0f)
            {
                error = "قيم سرعة/رؤية سالبة.";
                return false;
            }

            foreach (var load in _weapons)
            {
                if (load == null) continue;

                if (!load.IsValid(out var loadError))
                {
                    error = $"سلاح في القالب غير صالح: {loadError}";
                    return false;
                }

                if (load.Weapon != null && !load.Weapon.IsValid(out var weaponError))
                {
                    error = $"تعريف السلاح '{load.Weapon.name}' غير صالح: {weaponError}";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
