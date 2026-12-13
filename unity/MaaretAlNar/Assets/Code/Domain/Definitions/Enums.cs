namespace MaN.Domain.Definitions
{
    /// <summary>
    /// مسمّيات المستويات التنظيمية (NATO APP-6 echelon).
    /// الترتيب مقصود: كل مستوى أعلى من سابقه (للتحقق الهرمي).
    /// </summary>
    public enum EchelonType : byte
    {
        Soldier = 0,
        FireTeam = 1,   // 4 أفراد
        Squad = 2,      // 8–13
        Platoon = 3,    // 20–50
        Company = 4,    // 80–250
        Battalion = 5,  // 300–1000
        Brigade = 6,    // 2000–6000
        Division = 7,
        Corps = 8,
        Army = 9
    }

    /// <summary>وظيفة الوحدة (NATO APP-6 function code).</summary>
    public enum UnitRole : byte
    {
        Infantry = 0,
        Mechanized = 1,
        Armor = 2,
        Artillery = 3,
        Recon = 4,
        AirDefense = 5,
        Engineer = 6,
        Signals = 7,
        Supply = 8,
        Medical = 9,
        Headquarters = 10,
        SpecialForces = 11,
        Aviation = 12,
        MilitaryPolice = 13
    }

    /// <summary>الانتماء (NATO APP-6 affiliation) — يُحدد شكل الإطار ولونه.</summary>
    public enum Affiliation : byte
    {
        Friendly = 0,
        Hostile = 1,
        Neutral = 2,
        Unknown = 3
    }

    /// <summary>فئة السلاح (خفيف/ثقيل/مركبة/مدفعية/دفاع جوي/طائرة).</summary>
    public enum WeaponCategory : byte
    {
        SmallArm = 0,
        MachineGun = 1,
        SniperRifle = 2,
        AntiTankRocket = 3,
        Grenade = 4,
        Mortar = 5,
        Artillery = 6,
        TankGun = 7,
        AntiTankMissile = 8,
        AirDefense = 9,
        VehicleMounted = 10,
        Aircraft = 11
    }

    /// <summary>نوع الذخيرة للتأثيرات الباليستية.</summary>
    public enum AmmoType : byte
    {
        Ball = 0,       // FMJ
        ArmorPiercing = 1,
        Tracer = 2,
        HighExplosive = 3,
        Heat = 4,       // HEAT
        Apfsds = 5,
        Smoke = 6,
        Illumination = 7,
        Fragmentation = 8
    }

    /// <summary>حالة التجهيز.</summary>
    public enum ReadinessLevel : byte
    {
        Destroyed = 0,
        Unfit = 1,
        Low = 2,
        Medium = 3,
        High = 4
    }

    /// <summary>مستوى التدريب (يؤثر على المعنويات والدقة).</summary>
    public enum TrainingLevel : byte
    {
        Conscript = 0,
        Regular = 1,
        Veteran = 2,
        Elite = 3
    }

    /// <summary>نوع الحركة (يحدد سلوك الملاحة).</summary>
    public enum MovementType : byte
    {
        Foot = 0,
        Wheeled = 1,
        Tracked = 2,
        Air = 3,
        Static = 4
    }

    /// <summary>الاستراتيجيات الثمانية (GDD §5).</summary>
    public enum StrategyType : byte
    {
        FullAssault = 0,
        DefenseInDepth = 1,
        Envelopment = 2,
        Pincer = 3,
        Attrition = 4,
        Ambush = 5,
        CenterBreakthrough = 6,
        ElasticDefense = 7
    }

    /// <summary>حالة الأمر (للتحقق من صحة نموذج الأوامر).</summary>
    public enum OrderType : byte
    {
        None = 0,
        Move = 1,
        Attack = 2,
        Defend = 3,
        Retreat = 4,
        Reinforce = 5,
        Recon = 6,
        Bombard = 7,
        Hold = 8,
        Support = 9
    }

    /// <summary>تشكيلات الانتشار (GDD §4.6).</summary>
    public enum FormationType : byte
    {
        Column = 0,
        Line = 1,
        Wedge = 2,
        Echelon = 3,
        Diamond = 4
    }
}
