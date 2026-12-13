# دليل إعداد المرحلة 5 — محرك القتال

> **المرحلة:** 5 من 10 — من «ميدان يتحرك» إلى «ميدان يقتل ويتراجع»
> **الفرع:** `arena/b228445a-repo`
> **الهدف:** نموذج قتال كامل قابل للاختبار بلا مشهد: رؤية وخط نظر،
> بالستيات واختراق، انفجارات، خسائر، معنويات وتماسك، إمداد وإخلاء، ضباب حرب.

---

## 1. ما سيُنجَز

| # | المخرج | المسار |
|---|--------|--------|
| 1 | تجميعة المحاكاة المستقلة (بلا UnityEngine) | `Assets/Code/Simulation/` |
| 2 | رياضيات + مولّد عشوائي حتمي | `Simulation/Core/` |
| 3 | خط نظر (LoS) + حقل ارتفاعات + ضباب الحرب | `Simulation/Vision/` |
| 4 | بالستيات + اشتباك + انفجارات | `Simulation/Combat/` |
| 5 | إمداد بالعقد + إخلاء طبي | `Simulation/Logistics/` |
| 6 | اتصالات وقيادة (C2) | `Simulation/Command/` |
| 7 | محرك المعركة 20 هرتز + تجميع التشكيلات | `Simulation/Battle/` |
| 8 | الجسر إلى اللعبة (CombatDirector) | `Gameplay/Battle/` |
| 9 | **198 حالة EditMode جديدة** | `Tests/EditMode/` |

**القرار المعماري المركزي:** كل معادلات القتال في **تجميعة لا تعرف Unity**.

```
MaN.Simulation  (لا UnityEngine · لا MonoBehaviour · لا Vector3)
   ↑
   │ يشير إليه فقط
   │
MaN.Gameplay  ──► CombatDirector  ──►  MovementSimulation  ──►  المشهد
                       (جسر: Vector3 ↔ Position3، حالة ↔ لون/حجم)
```

السبب: اختبار المعادلات في EditMode بلا تشغيل مشهد = تكرار سريع وحتمية مضمونة.
البديل (منطق القتال داخل `MonoBehaviour`) كان يعني أن كل تعديل توازن يحتاج Play Mode،
وأن الحتمية تصبح رهينة ترتيب `Update`.

---

## 2. المتطلبات المسبقة

1. **المرحلة 1**: `MaN → Phase 1 → Create Yemen Map Assets` ثم `Build Map Preview Scene`.
2. **المرحلة 2**: `Create Weapon Database` + `Create Unit Templates` + `Create Domain Assets`.
   - **مهم للمرحلة 5:** إن لم تُشغّل `Create Weapon Database`، يعمل القتال ببندقية احتياطية
     في الذاكرة (لا انهيار)، لكن الأرقام لن تعكس مخزون الأسلحة الحقيقي.
3. **المرحلة 3**: `MaN → Phase 3 → Build Setup Scene`.
4. **المرحلة 4**: `MaN → Phase 4 → Build Battle Scene`.

---

## 3. خطوات التركيب

### 3.1 الملفات الجديدة

```
Assets/Code/Simulation/
├── MaN.Simulation.asmdef            (جديد — يشير إلى MaN.Foundation + MaN.Domain فقط)
├── Core/
│   ├── SimMath.cs                   قصّ/استيفاء/نعومة — بلا Unity
│   └── DeterministicRandom.cs       xorshift64* ببذرة + Save/Restore
├── Vision/
│   ├── TerrainHeightField.cs        حقل ارتفاعات + استيفاء ثنائي
│   ├── LineOfSight.cs               DDA نصف خلية + Position3
│   ├── DetectionSystem.cs           نطاق/ثقة/أثر صوتي/ضباب
│   └── FogOfWarGrid.cs              طبقتان: مُستكشَف + مرئي الآن (bitfield)
├── Combat/
│   ├── Ballistics.cs                احتمال الإصابة + اختراق + شظايا + زمن طيران
│   ├── CombatState.cs               قوة/تثبيت/ذخيرة/معنويات/تماسك (struct)
│   ├── MoraleModel.cs               معادلات الانهيار و التعافي
│   ├── Engagement.cs                اشتباك tick واحد + معاملات المعايرة
│   └── ExplosionSystem.cs           توزيع الشظايا على الأهداف
├── Logistics/
│   ├── SupplyNode.cs                شجرة إمداد (مصدر → محطة → مستهلك)
│   ├── SupplyModel.cs               استهلاك/تعبئة/تجميد/وقود
│   └── MedicalSystem.cs             قتلى مقابل جرحى + الساعة الذهبية
├── Command/
│   └── CommsSystem.cs               قيادة مباشرة/راديو/منقطع/بلا قيادة
└── Battle/
    ├── BattleUnit.cs               بيانات ثابتة + حالة متغيرة (لا MonoBehaviour)
    ├── BattleSimulation.cs         الحلقة 20 هرتز + الأنظمة الستة
    └── TeamStateAggregator.cs      فصيل ← سرية ← كتيبة

Assets/Code/Gameplay/Battle/
├── CombatDirector.cs               (جديد) جسر المحاكاة ↔ المشهد
└── WeaponLibrary.cs                (جديد) بحث الأسلحة وقت التشغيل

Assets/Tests/EditMode/
├── SimCoreTests.cs                 (29 حالة)
├── VisionTests.cs                  (36 حالة)
├── CombatModelTests.cs             (41 حالة)
├── MoraleAndSupplyTests.cs         (63 حالة)
└── BattleSimulationTests.cs        (36 حالة)
```

### 3.2 التحقق من الـ Assembly Definitions

| asmdef | يجب أن يشير إلى |
|--------|------------------|
| `MaN.Simulation` | `MaN.Foundation`, `MaN.Domain` — **فقط** |
| `MaN.Gameplay` | … + `MaN.Simulation` (جديد) |
| `MaN.Tests.EditMode` | … + `MaN.Simulation` (جديد) |

> **تحذير:** لا تُضف `MaN.Gameplay` إلى `MaN.Simulation`. الاتجاه يجب أن يبقى واحدًا
> (`Gameplay → Simulation`) وإلا صار من المستحيل اختبار المحاكاة بلا مشهد، وانكسرت
> إمكانية نقلها إلى Burst/Jobs في المرحلة 9.

### 3.3 التحقق من الترجمة

`Console → Clear` ← انتظر ← **0 أخطاء**.

إن ظهر `The type or namespace name 'Simulation' does not exist in the namespace 'MaN'`:
- `MaN.Gameplay.asmdef` أو `MaN.Tests.EditMode.asmdef` تفتقد المرجع.
- أو `MaN.Simulation.asmdef` لم تُستورد (تحقق من وجود `.meta` لها بعد الاستيراد).

---

## 4. التشغيل

### 4.1 المسار الكامل

1. `MaN → Phase 3 → Build Setup Scene` → **Play**.
2. ساحة **الحديدة** → الميزانية **8,000** → «توليد الجيشين».
3. الاستراتيجيات → البيئة → **⚔ بدء المعركة**.
4. مشهد `Battle` يُحمَّل، والقتال يبدأ تلقائيًا.

### 4.2 التحقق البصري السريع

| ما تراه | ما يعنيه |
|---------|----------|
| HUD يعرض **القوة** و**الخسائر** و**المعنويات** لكل جانب | محرك القتال يعمل |
| أرقام الخسائر **تتزايد ببطء** (وليست دفعة واحدة) | معايرة ADR-029 صحيحة |
| بعد دقائق: وحدات تتحول لـ «منسحبة» في HUD | قاعدة 40% / معنويات 20 تعمل |
| رسالة `انتهت المعركة: …` في الـ Console | النتيجة محسوبة |

> **لو بقيت الخسائر صفرًا:** تحقق أن المجموعات على مسافة ≤ المدى الأقصى (800م لـ AK-47).
> في السيناريو الافتراضي المسافة أكبر — حرّك مجموعة نحو العدو بمفتاح **M** أولًا.

### 4.3 ضبط المعركة من المحرر

في `Battle` (مشهد المعركة) → `BattleSceneController`:

| الخاصية | المعنى | الافتراضي |
|---------|--------|-----------|
| `_enableCombat` | تشغيل/إيقاف محرك القتال كليًا | ✅ |
| `_combatSeed` | بذرة الحتمية — نفس البذرة = نفس المعركة | `202512` |
| `_losResolution` | دقة شبكة الارتفاعات لحجب الرؤية | `129` |

---

## 5. الأنظمة الستة وحلقة الـ tick

```
كل 50ms (20 هرتز):
  ┌─ 1. الكشف        (كل 0.5 ث)  LoS + نطاق + ثقة + أثر صوتي
  ├─ 2. الاشتباك     (كل tick)   ثلاث مراحل: حساب ← تراكم ← تطبيق
  ├─ 3. الخسائر      (كل tick)   تحويل المتراكم ≥ 1 إلى إصابات
  ├─ 4. الإمداد      (كل 10 ث)   تعبئة بطيئة + تجميد عند النفاد
  ├─ 5. المعنويات    (كل 0.5 ث)  خسائر + تثبيت + قيادة + تعافٍ
  └─ 6. النتيجة      (كل tick)   سيادة / انهيار معنوي / سقوط قيادة
```

**لماذا هذا الترتيب؟** الكشف أولًا (من يرى من)، ثم الاشتباك (يستخدم مخرجات الكشف)،
ثم الخسائر (تُحدّث القوة)، ثم الإمداد، ثم المعنويات (تقرأ كل ما سبق). عكس الترتيب
يخلق «تعليقًا» حيث تقاتل وحدة ميتة.

---

## 6. تشغيل الاختبارات

`Window → General → Test Runner` → **EditMode**

### المتوقع: **636 حالة** (438 سابقة + 198 جديدة)

| الملف | الحالات | يختبر |
|-------|---------|-------|
| `SimCoreTests` | 29 | القصّ/الاستيفاء، حتمية العشوائي، قواعد الحالة القتالية |
| `VisionTests` | 36 | حقل الارتفاعات، LoS عبر جدار/فوق جبل، الكشف، ضباب الحرب |
| `CombatModelTests` | 34 | تدهور الدقة، الاختراق، الشظايا، الاشتباك، الانفجارات |
| `MoraleAndSupplyTests` | 63 | الانهيار عند 40%، التثبيت، القيادة، قطع الإمداد، الطب |
| `BattleSimulationTests` | 36 | الحتمية، الكشف، الخسائر الواقعية، **500 جندي**، **تكافؤ L0/L2** |

> **ملاحظة على 500 جندي:** الاختبار يُشغّل 30 دقيقة محاكاة كحد أقصى (36,000 tick).
> على جهاز متوسط يُتوقع أن يستغرق **1–3 ثوانٍ** لانتهائه.
> إن تجاوز الاختبار 30 ثانية، فهذا مؤشر أداء لا خطأ منطقي.

### معايير القبول — أين تُختبر

| المعيار | الاختبار |
|---------|----------|
| P5-AC-1: معركة 500 جندي تنتهي منطقيًا | `Battle_FiveHundredSoldiers_EndsLogically` |
| P5-AC-2: LoS يمنع الرؤية عبر الجبال | `LineOfSight_TallWall_BlocksVision` + `Battle_LoSBlocked_UnitsDoNotEngage` |
| P5-AC-3: معنويات تنهار بعد خسائر > 40% | `CombatState_EvaluateState_BreaksAtFortyPercentCasualties` + `Morale_Apply_BreaksUnitWhenCasualtiesExceedFortyPercent` + `Battle_HeavyCasualties_CauseRout` |
| P5-AC-4: إمداد ينقطع عند قطع الخط | `SupplyNode_SeveredSource_CutsEverythingDownstream` + `SupplyNode_SeveredMiddleLink_CutsOnlyDownstream` + `Battle_SetOutOfSupply_CutsResupply` |
| P5-AC-5: تكافؤ L0 ≈ L2 ± 15% | `Battle_L2StepDetailed_StaysWithinFifteenPercentOf_L0` |

---

## 7. استكشاف الأعطال

| العَرَض | السبب المحتمل | الحل |
|---------|----------------|------|
| `CS0246: MaN.Simulation not found` | asmdef ناقص المرجع | أضف `MaN.Simulation` إلى `MaN.Gameplay` و`MaN.Tests.EditMode` |
| الخسائر صفر دائمًا | الوحدات خارج المدى، أو `PrimaryWeapon == null` | نفّذ `Create Weapon Database`؛ حرّك الوحدات أقرب |
| المعركة تنتهي في ثوانٍ | بذرة قديمة + تعديل معاملات | تحقق أن `FireFraction = 0.03` و`CasualtyDamageScale = 400` |
| المعركة لا تنتهي أبدًا | طرف بلا أسلحة / مسافة > المدى | تحقق من `WeaponLibrary.LoadedCount` في الـ Console |
| `ما لا نهاية` في زمن الطيران | `MuzzleVelocityMps = 0` | صُحّح في `Ballistics` (حد أدنى 30 م/ث) — أبلغنا لو ظهر |
| HUD لا يعرض لوحة القتال | `_enableCombat = false` أو `AllGroups` فارغة | فعّل الخاصية وتحقّق من بناء المشهد |

---

## 8. الخطوة التالية

بعد نجاح الاختبارات: **«ابدأ المرحلة 6»** — الذكاء الاصطناعي (Behavior Trees + Utility AI
للوحدات، وقائد معادٍ ينفّذ الاستراتيجية). محرك القتال جاهز ليُغذّى بقرارات AI.
