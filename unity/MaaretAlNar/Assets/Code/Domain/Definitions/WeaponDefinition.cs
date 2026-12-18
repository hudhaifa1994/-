using MaN.Foundation.Core;
using UnityEngine;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// تعريف سلاح/منصة نارية — بيانات ثابتة تُستهلك في المحاكاة (المرحلة 5).
    ///
    /// ⚠️ كل قيم هذا الملف تقديرية للعب/التوازن، وليست بيانات فنية رسمية.
    /// المصادر: IISS Military Balance، Jane's، أرقام منشورة — القيم مقرّبة.
    ///
    /// لا منطق هنا: التعريف بيانات فقط. الحسابات في أنظمة المحاكاة.
    /// </summary>
    [CreateAssetMenu(fileName = "Weapon", menuName = "MaN/Domain/Weapon Definition", order = 10)]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("الهوية")]
        [SerializeField, Tooltip("معرّف فريد بصيغة kebab-case (مثال: ak-47).")]
        private string _id = "new-weapon";

        [SerializeField] private string _displayName = "سلاح جديد";

        [SerializeField] private string _displayNameEn = "New Weapon";

        [SerializeField] private WeaponCategory _category = WeaponCategory.SmallArm;

        [SerializeField] private AmmoType _ammoType = AmmoType.Ball;

        [SerializeField, TextArea(2, 4)] private string _description = "";

        [SerializeField, Tooltip("بلد المنشأ (للتوثيق فقط).")]
        private string _originCountry = "";

        [SerializeField, Tooltip("سنة الإدخال للخدمة (تقريبي — يحدد توفر السلاح في السيناريوهات).")]
        private int _serviceYear = 1947;

        [Header("الباليستيات (تقديري)")]
        [SerializeField, Tooltip("المدى الفعّال (متر).")]
        private float _effectiveRangeMeters = 300f;

        [SerializeField, Tooltip("المدى الأقصى (متر) — سقف مسار المقذوف.")]
        private float _maximumRangeMeters = 1200f;

        [SerializeField, Tooltip("سرعة الفوهة (م/ث).")]
        private float _muzzleVelocityMps = 715f;

        [SerializeField, Tooltip("ضرر أساسي (0–100) لكل إصابة — تُعدّل بمنطقة الإصابة.")]
        private float _baseDamage = 30f;

        [SerializeField, Range(0f, 1f), Tooltip("الاحتمال الأساسي للإصابة على 100م بهدف ثابت.")]
        private float _baseHitProbability = 0.82f;

        [SerializeField, Tooltip("معدل الإطلاق (طلقة/دقيقة).")]
        private float _roundsPerMinute = 600f;

        [SerializeField, Tooltip("سعة المخزن/المنصة (طلقة قبل إعادة التلقيم).")]
        private int _magazineSize = 30;

        [SerializeField, Tooltip("زمن إعادة التلقيم (ثانية).")]
        private float _reloadSeconds = 2.5f;

        [SerializeField, Tooltip("اختراق مدرعات (مم RHAe) — 0 لغير المضادة للدروع.")]
        private float _armorPenetrationMm = 0f;

        [SerializeField, Range(0f, 1f), Tooltip("كفاءة الاختراق عبر المواد (0..1).")]
        private float _penetrationEfficiency = 0.6f;

        [SerializeField, Tooltip("الحد الأقصى لتأثير الشظايا (متر). 0 = لا شظايا.")]
        private float _fragmentationRadiusMeters = 0f;

        [SerializeField, Tooltip("قوة التثبيت/الإخماد (0..100) — يؤثر على معنويات العدو.")]
        private float _suppressionPower = 20f;

        [Header("الأداء والحركة")]
        [SerializeField, Tooltip("الوزن (كغ) — يؤثر على سرعة المشاة والتحميل.")]
        private float _weightKg = 3.5f;

        [SerializeField, Tooltip("عامل الدمغنة: يبطئ حامل السلاح بنسبة (0..1). 0.05 = 5% أبطأ.")]
        private float _mobilityPenalty = 0.05f;

        [Header("الاقتصاد/الميزانية")]
        [SerializeField, Tooltip("تكلفة النقاط لنسخة واحدة (Budget Points).")]
        private int _budgetCost = 0;

        [SerializeField, Tooltip("تكلفة الذخيرة للنقطة الواحدة (طلقة/نقطة). 0 = مجانية.")]
        private int _roundsPerBudgetPoint = 0;

        [SerializeField, Tooltip("هل السلاح 'خفيف' (فردي) أم 'ثقيل' (منصة/مركبة)؟")]
        private bool _isLightWeapon = true;

        [Header("التوفر (للسيناريوهات)")]
        [SerializeField, Tooltip("متاح للجيش الودّي (أزرق)?")]
        private bool _availableToFriendly = true;

        [SerializeField, Tooltip("متاح للجيش المعادي (أحمر)?")]
        private bool _availableToHostile = true;

        [SerializeField, Tooltip("وسوم حرة (desert-tested, urban, ...) لتصفية السيناريوهات.")]
        private string[] _tags = new string[0];

        // ─────────────────────────────────────────────────────────────
        // خصائص للقراءة
        // ─────────────────────────────────────────────────────────────
        public string Id => _id;
        public string DisplayName => _displayName;
        public string DisplayNameEn => _displayNameEn;
        public WeaponCategory Category => _category;
        public AmmoType AmmoType => _ammoType;
        public string Description => _description;
        public string OriginCountry => _originCountry;
        public int ServiceYear => _serviceYear;
        public float EffectiveRangeMeters => _effectiveRangeMeters;
        public float MaximumRangeMeters => _maximumRangeMeters;
        public float MuzzleVelocityMps => _muzzleVelocityMps;
        public float BaseDamage => _baseDamage;
        public float BaseHitProbability => _baseHitProbability;
        public float RoundsPerMinute => _roundsPerMinute;
        public int MagazineSize => _magazineSize;
        public float ReloadSeconds => _reloadSeconds;
        public float ArmorPenetrationMm => _armorPenetrationMm;
        public float PenetrationEfficiency => _penetrationEfficiency;
        public float FragmentationRadiusMeters => _fragmentationRadiusMeters;
        public float SuppressionPower => _suppressionPower;
        public float WeightKg => _weightKg;
        public float MobilityPenalty => _mobilityPenalty;
        public int BudgetCost => _budgetCost;
        public int RoundsPerBudgetPoint => _roundsPerBudgetPoint;
        public bool IsLightWeapon => _isLightWeapon;
        public bool AvailableToFriendly => _availableToFriendly;
        public bool AvailableToHostile => _availableToHostile;
        public string[] Tags => _tags;

        // ─────────────────────────────────────────────────────────────
        // قيم مشتقة (تُستخدم في المحاكاة والتحقق)
        // ─────────────────────────────────────────────────────────────

        /// <summary>المدى الأدنى للتأثير الفعّال (سقف) — 10% من المدى الأقصى.</summary>
        public float MinimumRangeMeters => _maximumRangeMeters * 0.1f;

        /// <summary>زمن إطلاق الطلقة الواحدة (ثانية).</summary>
        public float SecondsPerRound => _roundsPerMinute > 0f ? 60f / _roundsPerMinute : float.PositiveInfinity;

        /// <summary>الوقت اللازم لاستهلاك المخزن.</summary>
        public float TimeToEmptyMagazine => SecondsPerRound * _magazineSize;

        /// <summary>الضرر المتوقع لكل دقيقة (نظريًا، بدون إعاقة).</summary>
        public float TheoreticalDamagePerMinute => _baseDamage * _roundsPerMinute * _baseHitProbability;

        /// <summary>هل السلاح مضاد للدروع؟</summary>
        public bool IsAntiArmor => _armorPenetrationMm > 0f && !_isLightWeapon;

        /// <summary>هل تأثير السلاح انفجاري (مدفعية/هاون/قنابل)؟</summary>
        public bool IsExplosive => _ammoType is AmmoType.HighExplosive or AmmoType.Heat
            or AmmoType.Fragmentation or AmmoType.Smoke or AmmoType.Illumination;

        /// <summary>التحقق من صحة القيم.</summary>
        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(_id))
            {
                error = "WeaponDefinition.id فارغ.";
                return false;
            }

            if (!_id.Contains('-') && _id != _id.ToLowerInvariant())
            {
                error = $"id '{_id}' يجب أن يكون kebab-case صغيرًا.";
                return false;
            }

            if (_effectiveRangeMeters < 1f || _maximumRangeMeters < _effectiveRangeMeters)
            {
                error = $"المدى غير منطقي: effective={_effectiveRangeMeters}, max={_maximumRangeMeters}";
                return false;
            }

            if (_baseDamage <= 0f || _baseDamage > 1000f)
            {
                error = $"الضرر يجب أن يكون (0, 1000]: {_baseDamage}";
                return false;
            }

            if (_baseHitProbability < 0f || _baseHitProbability > 1f)
            {
                error = $"احتمال الإصابة خارج [0,1]: {_baseHitProbability}";
                return false;
            }

            if (_roundsPerMinute <= 0f || _roundsPerMinute > 20000f)
            {
                error = $"معدل الإطلاق يجب أن يكون (0, 20000]: {_roundsPerMinute}";
                return false;
            }

            if (_magazineSize <= 0 || _reloadSeconds < 0f)
            {
                error = "سعة المخزن/زمن التلقيم غير صالحين.";
                return false;
            }

            if (_budgetCost < 0)
            {
                error = $"تكلفة الميزانية سالبة: {_budgetCost}";
                return false;
            }

            if (_armorPenetrationMm < 0f || _fragmentationRadiusMeters < 0f)
            {
                error = "قيم اختراق/شظايا سالبة.";
                return false;
            }

            error = null;
            return true;
        }

#if UNITY_EDITOR
        /// <summary>مستخدمة من أدوات المحرر/المُولِّدات.</summary>
        /// <param name="fragmentationRadiusMeters">
        /// نصف قطر الشظايا (متر) — <b>اختياري</b> لإبقاء كل النداءات القائمة تعمل.
        ///
        /// **لماذا أُضيف؟** لأنه كان **غائبًا تمامًا** من هذه الدالة، فكل الأسلحة
        /// الـ18 تُنشأ بنصف قطر صفر — بما فيها 5 أسلحة انفجارية (3 هاون + 2
        /// مدفعية). والنتيجة أن <see cref="MaN.Simulation.Combat.Engagement.ArtilleryCasualties"/>
        /// و<see cref="MaN.Simulation.Combat.ExplosionSystem"/> و<see
        /// cref="MaN.Simulation.Combat.Ballistics.FragmentationDamageFactor"/>
        /// كانت تُعيد صفرًا دائمًا لهذه الأسلحة — أي **لا قصف ولا شظايا في اللعبة**.
        ///
        /// الافتراضي 0 يحفظ السلوك القائم للأسلحة غير الانفجارية (بندقية بلا شظايا).
        /// </param>
        public void EditorConfigure(
            string id, string name, string nameEn, WeaponCategory category, AmmoType ammo,
            float effectiveRange, float maxRange, float muzzleVelocity,
            float damage, float hitProb, float rpm, int magazine, float reload,
            float penetration, float weight, int budgetCost, bool isLight,
            int serviceYear, string origin,
            float fragmentationRadiusMeters = 0f)
        {
            _id = id; _displayName = name; _displayNameEn = nameEn;
            _fragmentationRadiusMeters = System.Math.Max(0f, fragmentationRadiusMeters);
            _category = category; _ammoType = ammo;
            _effectiveRangeMeters = effectiveRange; _maximumRangeMeters = maxRange;
            _muzzleVelocityMps = muzzleVelocity;
            _baseDamage = damage; _baseHitProbability = hitProb;
            _roundsPerMinute = rpm; _magazineSize = magazine; _reloadSeconds = reload;
            _armorPenetrationMm = penetration;
            _weightKg = weight;
            _budgetCost = budgetCost; _isLightWeapon = isLight;
            _serviceYear = serviceYear; _originCountry = origin;
        }
#endif
    }
}
