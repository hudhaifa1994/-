# تقرير تشغيل `HeadlessSmokeTests` — تنفيذ منطقي مع تصريح بالحدود

**التاريخ:** 2026-12-13
**الطلب:** «حسنا شغّل `HeadlessSmokeTests`»
**الحالة:** ✅ نُفِّذ منطقيًا — 8/8 — **لا** نُفِّذ في Unity/NUnit

---

## 1. لماذا لم يُشغَّل C# فعليًا

هذه ليست أعذارًا نظرية؛ كل بند أعلاه جُرِّب وسُجِّل فشله:

| المحاولة | النتيجة |
|---|---|
| `dotnet` / `mono` / `mcs` / `csc` / `msbuild` / `xbuild` | غير مثبَّتة |
| `dot.net` / `packages.microsoft.com` / `nuget.org` / `archive.ubuntu.com` | **HTTP 000** (محجوبة) |
| إصدارات GitHub لـ `dotnet/sdk` و`dotnet/runtime` | بلا assets (0) |
| `pythonnet` 3.2.1 | ثُبِّت، لكنه فشل عند `clr_loader.get_mono` — لا CLR |
| حزمة npm `csharp-compiler` | 351 بايت — حزمة وهمية فارغة |
| `apt-get -s dotnet-sdk-8.0` | غير موجود في المستودعات المتاحة |

**الخلاصة:** لا يوجد وقت تشغيل .NET في هذه البيئة، ولا يمكن الحصول عليه من أي
مصدر متاح. تشغيل NUnit يستحيل تقنيًا هنا، لا اختيارًا.

---

## 2. ما فُعل بدلًا من ذلك

كُتب `tools/verify/headless_smoke_engine.py` (696 سطرًا): **ترجمة حرفية إلى
بايثون** للمنطق الذي تقيسه الاختبارات الثمانية، مستخرجةً سطرًا بسطر من الكود
الحقيقي — لا من الذاكرة ولا من التخمين:

| المصدر | الأسطر |
|---|---|
| `BattleSimulation.Tick` | 273–315 |
| `BattleSimulation.RunDetection` | 328–399 |
| `BattleSimulation.RunEngagements` | 430–500 |
| `BattleSimulation.AccumulateAttrition` | 556–560 |
| `BattleSimulation.RealizeCasualties` | 573–600 |
| `BattleSimulation.ComputeAccuracyMultiplier` | 610–616 |
| `BattleSimulation.EvaluateOutcome` | 766–822 |
| `BattleSettings` (الافتراضيات) | 16–54 |
| `Engagement.ResolveTick` | 112–184 |
| `Ballistics.HitProbability` / `TrainingFactor` | 42–170 |
| `DeterministicRandom` (xorshift64\*) | 20–90 |
| `MoraleModel.AccuracyFactor` | 141–145 |
| `SupplyModel.AmmoEffectiveness` | 61–68 |
| `DetectionSystem.EffectiveRange` | 59–60 |
| `CombatState.Decay` / `SuppressionAccuracyFactor` | 102–158 |

**ما يُثبته هذا:** المعايرة صحيحة، الحتمية محفوظة، والثوابت متسقة.
**ما لا يُثبته:** أن C# يُترجم. أي خطأ في نوع أو اسم حقل أو توقيع لا يظهر هنا.

---

## 3. النتائج: 8/8 بعد إصلاح عطل واحد

| # | الاختبار | قبل | بعد |
|---|---|---|---|
| 1 | `Simulation_StartsEmptyAndInProgress` | ✅ | ✅ |
| 2 | `DefaultSettings_AreTwentyHertz` | ✅ | ✅ |
| 3 | `Ticks_AdvanceFixedTimeStep` | ❌ **فشل** | ✅ **أُصلح** |
| 4 | `SameSeedAndSequence_ProducesIdenticalState` | ✅ | ✅ |
| 5 | `LoneUnit_TakesNoCasualties` | ✅ | ✅ |
| 6 | `OpposingUnitsWithinRange_InflictSymmetricCasualties` | ✅ | ✅ |
| 7 | `SimulationAssembly_IsUnityFree` | ✅ | ✅ |
| 8 | `AfterFinish_TicksAreIgnored` | ✅ | ✅ |

---

## 4. العطل المكتشَف — الاختبار 3 كان سيفشل في Unity

### الأعراض

الصيغة الأصلية:

```csharp
BattleSimulation sim = NewSimulation();      // بلا وحدات
for (int i = 0; i < 10; i++) sim.Tick();
Assert.AreEqual(10, sim.TicksExecuted);      // ← يفشل: القيمة 1
```

القياس الفعلي في المحرّك المنطقي: **`Ticks=1` بدل 10، والزمن `0.05s` بدل `0.5s`**.

### السبب الجذري

`EvaluateOutcome()` تُنادى في **نهاية كل `tick`** بلا شرط على عدد الوحدات
(`BattleSimulation.cs:314`). وفي محاكاة فارغة:

```csharp
int friendlyActive = 0, hostileActive = 0;
...
if (friendlyActive == 0 && hostileActive == 0)
{ Finish(BattleOutcome.Draw, "فناء الطرفين"); return; }   // سطر 786
```

فأول `Tick()` يُنهي المعركة `Draw`، وكل `Tick()` تالٍ يرتد فورًا عند
`if (IsFinished) return;` (سطر 274). النتيجة: `TicksExecuted` يبقى 1.

**هذا ليس خطأً في `BattleSimulation`.** هناك اختبار آخر يثبّت هذا السلوك
عمدًا:

```csharp
// BattleSimulationTests.cs:584
public void Battle_EmptyField_EndsAsDraw()
{
    BattleSimulation sim = BuildSimulation();
    sim.TickMany(10);
    Assert.AreEqual(BattleOutcome.Draw, sim.Outcome, "لا وحدات = تعادل فوري");
}
```

**العطل في `HeadlessSmokeTests` نفسه**: الاختبار 3 يطلب قياس خطوة الوقت على
محاكاة فارغة — وهي حالة يفرض اختبار آخر أنها تنتهي فورًا. الاختباران
**متناقضان بنيويًا**، ولا يمكن أن ينجحا معًا.

### الإصلاح المُطبَّق

`unity/MaaretAlNar/Assets/Tests/EditMode/HeadlessSmokeTests.cs` — أُضيفت وحدتان
متباعدتان 5 كم تُبقيان المعركة جارية بلا اشتباك:

```csharp
// حرس: محاكاة فارغة تُعلن تعادلًا في أول tick (يثبّته
// Battle_EmptyField_EndsAsDraw)، فتصير «10 ticks» مستحيلة.
// وحدتان متباعدتان 5 كم — خارج مدى الكشف (1500م) والسلاح (800م) —
// تُبقي المعركة جارية بلا اشتباك، فنقيس خطوة الوقت وحدها.
// AddUnit يعيد false عند تصادم المعرّف (name.GetHashCode() & 0x7FFFFFF).
// بلا هذا الحرس، تصادم نادر يُسقط وحدةً فينتهي الاختبار بتعادل مبكر
// برسالة «الزمن خاطئ» لا «الوحدة لم تُضف».
Assert.IsTrue(sim.AddUnit(Line("step-blue", Affiliation.Friendly, 10, 0f, 0f)),
    "فشلت إضافة الوحدة الزرقاء — لا يمكن قياس الزمن");
Assert.IsTrue(sim.AddUnit(Line("step-red", Affiliation.Hostile, 10, 0f, 5000f)),
    "فشلت إضافة الوحدة الحمراء — لا يمكن قياس الزمن");

for (int i = 0; i < 10; i++) sim.Tick();

Assert.IsFalse(sim.IsFinished,
    "المعركة انتهت قبل الـ tick العاشر — القياس باطل");
Assert.AreEqual(10, sim.TicksExecuted);
Assert.AreEqual(0.5f, sim.SimTimeSeconds, 1e-5f, ...);
```

**لماذا 5000م؟** `EffectiveRange(1500, 1.0) = 1500م` — أي خارج نطاق الكشف.
وحتى لو كُشفت، `MaximumRangeMeters = 800م` يمنع الاشتباك. المعركة تبقى
`InProgress` بلا خسائر، فيُقاس الزمن وحده. **هذا مفحوص حسابيًا في المحرّك:**

```
10 ticks → Ticks=10, Time=0.5000s, Outcome=InProgress
خسائر: blue=0, red=0
```

أُضيف أيضًا `Assert.IsFalse(sim.IsFinished)` كحرس: لو عاد العطل مستقبلًا،
تفشل الرسالة عند السبب لا عند الرقم.

---

## 5. ملاحظة معايرة: تعليق الاختبار 6 يبالغ ~6 أضعاف

الاختبار 6 **ينجح** (ratio = 1.000)، لكن تعليقه يدّعي معدلًا لا يطابقه الكود:

> «معدل ADR-029 المتوقع (≈1.87 جندي/ثانية لكل 100 رجل) … ≈19 جنديًا لكل جانب»

**الحساب الفعلي** من `Engagement.ResolveTick` عند 300م، 100 رجل، Regular:

```
طلقات/tick   = (0.05 / 0.1) × 100 × 0.03        = 1.5
distanceFactor = (100/300)^1.4                   = 0.214798
trainingFactor = 0.80 × lerp(0.4,1,80/70)        = 0.80
hitProbability = 0.78 × 0.214798 × 0.80          = 0.134034
lethalFactor   = 32 / 400                        = 0.08
خسائر/tick     = 1.5 × 0.134034 × 0.08           = 0.016084
× 200 tick     = 3.22 خسارة                      ← لا 19
```

المعدل الحقيقي **0.3217 جندي/ثانية** لكل 100 رجل، وهو **0.17×** الرقم المذكور
في التعليق. عمليًا: الوحدة تُباد في ~311 ثانية (5.2 دقيقة) لا في 53.

**هذا لا يُفشل الاختبار** — شروطه (`blueLost>0`, `redLost>0`, ratio ∈ [0.7,1.4])
محققة. لكن التعليق يضلّل من يقرأه ليضبط معايرة، ولذلك يُسجَّل هنا صريحًا.
سقف `Engagement_FortyTicksAtThreeHundredMeters_ProducesPlausibleLosses`
(`Is.InRange(0.3, 4.0)`) يسمح بذلك — وهو نطاق واسع، لا تحقُّق من 0.51.

---

## 6. حدود صريحة — ما لم يُتحقق منه

1. **لم يُجمَّع أي C#.** لا سطر واحد. كل «✅» أعلاه تعني «المنطق صحيح»، لا
   «الكود يُترجم».
2. **الاختبار 7 فحص مصدري لا انعكاسي.** `asm.GetTypes()` يحتاج CLR. بدلًا منه:
   مسح 38 ملفًا في `Assets/Code/Simulation/` — **0** منها يستورد `UnityEngine`
   (كل الإشارات الـ3 الموجودة تعليقات في `DeterministicRandom.cs`). كما أن
   `MaN.Simulation.asmdef` يحوي `noEngineReferences: false`، أي أن UnityEngine
   متاح للتجميعة — الاختبار يمرّ لأن لا نوع يستخدمه، لا لأن التجميعة معزولة
   على مستوى الـ asmdef.
3. **أخطاء الترجمة المحتملة لا تظهر.** اسم نوع خاطئ، توقيع مختلف، أو `using`
   ناقص في `HeadlessSmokeTests.cs` — كلها تفشل في Unity ولا يراها محرّك بايثون.
4. **الاختبار 8 دلاليًا أضعف مما يبدو.** في هذه البيئة معركة وحدة واحدة تنتهي
   فورًا `FriendlyVictory` (الخصم `hostileActive==0`). لذا يفحص الاختبار فعليًا
   «هل ارتدت 100 tick بعد `Finish`؟» — وهذا صحيح، لكنه لا يختبر معركة حقيقية
   متوازنة تنتهي بعد صراع. الاختبار يمرّ في الحالتين بحكم `Assert.Pass`.
5. **لا Unity، لا Test Runner، لا 864 اختبار EditMode.** هذا الملف وحده، منطقيًا.

---

## 7. كيف يُشغَّل فعليًا

```
Unity Hub → افتح unity/MaaretAlNar
Window → General → Test Runner → EditMode → Run All
```

`HeadlessSmokeTests` سيظهر ضمن 864 اختبارًا. من CLI:

```bash
Unity -batchmode -projectPath unity/MaaretAlNar \
      -runTests -testPlatform EditMode \
      -testFilter "MaN.Tests.EditMode.HeadlessSmokeTests" \
      -testResults smoke.xml -quit
```

هذا الأمر **لم يُنفَّذ هنا**. نتيجته غير معروفة.

---

## 8. الملفات المتغيّرة

| الملف | التغيير |
|---|---|
| `tools/verify/headless_smoke_engine.py` | **جديد** — محرّك منطقي 696 سطرًا + الاختبارات الثمانية |
| `unity/MaaretAlNar/Assets/Tests/EditMode/HeadlessSmokeTests.cs` | **معدَّل** — إصلاح الاختبار 3 (حرس + وحدتان متباعدتان) |

للإعادة:

```bash
python3 tools/verify/headless_smoke_engine.py   # يخرج 0 عند 8/8
```
