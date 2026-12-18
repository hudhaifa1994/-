# دليل إعداد المرحلة 2 — نموذج بيانات التشكيلات وأسلحة SO

> **المرحلة:** 2 من 10 — هيكل الجيش والأسلحة (Domain Layer)
> **الفرع:** `arena/b228445a-repo`
> **الهدف:** بناء طبقة دومين نقية (بدون MonoBehaviour) تصف الجيش اليمني الحديث بكل مستوياته،
> مع أسلحة وقوالب وميزانية وتحقق واختبارات — كل شيء بيانات + منطق قابل للاختبار.

---

## 1. ما سيُنجَز في هذه المرحلة

| # | المخرج | الملف/المسار |
|---|--------|--------------|
| 1 | طبقة دومين كاملة | `Assets/Code/Domain/` (+ `MaN.Domain.asmdef`) |
| 2 | 11 تعدادًا (Enums) | `Definitions/Enums.cs` |
| 3 | تعريف سلاح SO + 18 سلاحًا | `Definitions/WeaponDefinition.cs` + `Data/Definitions/Weapons/` |
| 4 | تكوين بشري | `Definitions/PersonnelConfig.cs` |
| 5 | حِمل سلاح | `Definitions/WeaponLoad.cs` |
| 6 | قالب وحدة SO + 10 قوالب | `Definitions/UnitTemplate.cs` + `Data/Definitions/UnitTemplates/` |
| 7 | إعداد الهيكل والميزانية | `Definitions/ArmyStructureConfig.cs` |
| 8 | هيكل DOM: عقدة الشجرة | `Model/ArmyNode.cs` |
| 9 | هيكل DOM: الجيش | `Model/ArmyModel.cs` |
| 10 | رمز NATO APP-6 | `Model/NatoSymbol.cs` |
| 11 | فاليديتور الميزانية/التوازن | `Services/BudgetValidator.cs` |
| 12 | مُولِّد الجيش الحتمي | `Services/ArmyGenerator.cs` |
| 13 | سيناريو + DTO + JSON | `Definitions/ScenarioDefinition.cs` |
| 14 | أدوات محرر (6) | `Assets/Code/Editor/Domain/` |
| 15 | 3 سيناريوهات يمنية | `Data/Scenarios/` |
| 16 | اختبارات EditMode (142 حالة) | `Assets/Tests/EditMode/` |

**أهم قرار معماري:** لا `MonoBehaviour` ولا `Update()` في هذه الطبقة — كلها بيانات (SO) وكائنات C# نقية.
هذا يجعلها: (أ) قابلة للاختبار بدون مشهد، (ب) قابلة للنقل إلى ECS في المرحلة 9، (ج) قابلة للتسلسل JSON.

---

## 2. المتطلبات المسبقة

1. المرحلة 1 مكتملة (المشروع يفتح بدون أخطاء ترجمة، ومشهد `Battle` موجود).
2. `Packages/manifest.json` يحتوي `com.unity.nuget.newtonsoft-json` (موجود من المرحلة 1).
3. مشروع مفتوح على Unity **6000.7.0f1** أو أحدث.

> ⚠️ **مهم جدًا:** المرحلة 1 تركت خطأ ترجمة محتملًا لأن `MaN.Map` غير مُشار إليه من `Assembly-CSharp`.
> المرحلة 2 تُصلحه بإنشاء `Assets/Code/Gameplay/MaN.Gameplay.asmdef` — **افتح المشروع بعد نسخ الملفات
> وتأكد من اختفاء الأخطاء قبل تنفيذ أي خطوة تالية.**

---

## 3. خطوات النسخ والتحقق من الترجمة

### 3.1 نسخ الملفات

انسخ إلى مشروع Unity (بنفس البنية):

```
Assets/Code/Domain/
├── MaN.Domain.asmdef
├── Definitions/
│   ├── Enums.cs
│   ├── WeaponDefinition.cs
│   ├── PersonnelConfig.cs
│   ├── WeaponLoad.cs
│   ├── UnitTemplate.cs
│   ├── ArmyStructureConfig.cs
│   └── ScenarioDefinition.cs
├── Model/
│   ├── NatoSymbol.cs
│   ├── ArmyNode.cs
│   └── ArmyModel.cs
└── Services/
    ├── BudgetValidator.cs
    └── ArmyGenerator.cs

Assets/Code/Gameplay/MaN.Gameplay.asmdef          ← إصلاح المرحلة 1
Assets/Code/Editor/Domain/
├── WeaponDatabase.cs
├── UnitTemplateLibrary.cs
├── DomainSetup.cs
├── ScenarioLibrary.cs
└── NatoSymbolDrawer.cs

Assets/Tests/EditMode/
├── DomainTestFactory.cs
├── WeaponDefinitionTests.cs
├── WeaponLoadTests.cs
├── PersonnelConfigTests.cs
├── UnitTemplateTests.cs
├── NatoSymbolTests.cs
├── ArmyNodeTests.cs
├── ArmyModelTests.cs
├── BudgetValidatorTests.cs
├── ArmyGeneratorTests.cs
└── ScenarioDefinitionTests.cs
```

### 3.2 التحقق من الـ Assembly Definitions

افتح كل ملف `.asmdef` في المحرر (Inspector) وتأكد:

| asmdef | References المطلوبة |
|--------|---------------------|
| `MaN.Domain` | `MaN.Foundation`, `MaN.Map`, `Unity.Newtonsoft.Json` |
| `MaN.Gameplay` | `MaN.Foundation`, `MaN.Map` |
| `MaN.Editor` | `MaN.Foundation`, `MaN.Domain`, `MaN.Map`, `MaN.Gameplay`, `Unity.AI.Navigation`, `Unity.AI.Navigation.Editor`, `Unity.Newtonsoft.Json` |
| `MaN.Tests.EditMode` | `MaN.Foundation`, `MaN.Domain`, `MaN.Map`, `Unity.AI.Navigation`, `Unity.Newtonsoft.Json`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner` |

كلها `Auto Referenced = false` عدا `MaN.Foundation` (يبقى `true` كما في المرحلة 1).

> **لماذا `MaN.Domain` يشير إلى `MaN.Map`؟**
> لأن `ScenarioDefinition` يحمل `MapAnchor` (مرجع SO للساحة). بديل ذلك كان فصل السيناريو عن الخريطة
> عبر `string anchorId` فقط، لكنه يفقد التحقق المباشر من صلاحية الإحداثيات. اخترنا المرجع المباشر
> لأن الاعتماد أحادي الاتجاه (Domain → Map) ولا يُنشئ دورة.

### 3.3 التحقق من عدم وجود أخطاء

1. `Window → General → Console`.
2. اضغط `Clear`.
3. انتظر انتهاء الـ recompile (`Progress` أعلى اليمين).
4. يجب أن يكون عدد الأخطاء = **0**.
5. تحذيرات مسموحة (unused using، إلخ) — لا أخطاء.

**إن ظهر `CS0246: MapOrigin could not be found`:** لم يُقرأ `MaN.Gameplay.asmdef`. تأكد من اسمه
بالحرف الصحيح ومن أنه في مجلد `Assets/Code/Gameplay/` مباشرة (لا في `Debug/`).

---

## 4. إنشاء البيانات (Data Assets)

نفّذ القوائم **بالترتيب** (كل عنصر يعتمد على السابق).

### 4.1 قاعدة الأسلحة

`MaN → Phase 2 → Create Weapon Database`

يُنشئ 18 سلاحًا في `Assets/_Project/Data/Definitions/Weapons/`:

| المجموعة | الأسلحة |
|----------|---------|
| بنادق | AK-47, AK-74, M4A1, G3A3 |
| رشاشات | RPK, PKM, M2HB, DShK |
| قناصة | SVD, M24 |
| مضادة للدروع | RPG-7, Kornet, TOW |
| هاونات | 60mm, 82mm, 120mm |
| مدفعية | D-30, M777 |
| دفاع جوي | ZU-23, Stinger |
| مدفع دبابة | 100mm, 125mm |

**افحص سريعًا:** اختر `ak-47` في المشروع → يجب أن ترى في الـ Inspector:
- `Effective Range Meters = 300`
- `Budget Cost = 0` (سلاح أساسي مجاني؛ يُحتسب البشر فقط)
- `Is Light Weapon = true`

> **تنبيه قانوني/دقة:** كل الأرقام **تقديرية للتوازن** ولا تمثّل بيانات فنية رسمية.
> حقل `Origin Country` للتوثيق التاريخي فقط. راجع ADR-017.

### 4.2 قوالب الوحدات

`MaN → Phase 2 → Create Unit Templates`

يُنشئ 10 قوالب في `Assets/_Project/Data/Definitions/UnitTemplates/`:

| المعرّف | الاسم | المستوى | الأفراد | التكلفة المتوقعة |
|---------|-------|---------|---------|------------------|
| `inf-platoon` | فصيل مشاة | Platoon | 36 | ~36 + أسلحة |
| `mec-platoon` | فصيل ميكا | Platoon | 30 | ~30 + ميكا |
| `armor-platoon` | فصيل مدرع | Platoon | 16 | ~16 + مدرعات |
| `recon-section` | جماعة استطلاع | Squad | 10 | ~10 |
| `artillery-battery` | بطارية مدفعية | Company | 60 | ~60 + مدفعية |
| `mortar-section` | قسم هاونات | Squad | 12 | ~12 |
| `airdef-section` | قسم دفاع جوي | Squad | 14 | ~14 |
| `supply-convoy` | قافلة إمداد | Squad | 12 | ~12 |
| `medical-team` | فريق طبي | Squad | 8 | ~8 |
| `sof-team` | قوات خاصة | Squad | 8 | ~8 |

**افحص:** `inf-platoon` → `Weapons` يجب أن تحتوي 4 عناصر (ak-47 ×30، rpk ×3، rpg-7 ×3، svd ×1)،
و`Total Budget Cost` (المعروض في أعلى الـ Inspector عبر خاصية محسوبة) ≈ 36 + تكاليف الأسلحة.

> **ملاحظة:** إذا ظهر `[MaN] سلاح مفقود` في Console، فقد نفّذت 4.2 قبل 4.1. أعد تنفيذ 4.1 ثم 4.2.

### 4.3 إعداد الهيكل والميزانية

`MaN → Phase 2 → Create Domain Assets`

يُنشئ `Assets/_Project/Data/Domain/ArmyStructureConfig.asset` بالقيم الافتراضية:

| الإعداد | القيمة | المعنى |
|---------|--------|--------|
| Min/Max Brigades | 2 / 6 | ألوية لكل جيش |
| Min/Max Battalions per Brigade | 3 / 5 | كتائب لكل لواء |
| Min/Max Companies per Battalion | 3 / 5 | سرايا لكل كتيبة |
| Min/Max Platoons per Company | 2 / 4 | فصائل لكل سرية |
| Default Budget Points | 10000 | ميزانية كل جيش |
| Max Imbalance | 15% | أقصى اختلال مسموح بين الجيشين |
| Warning Imbalance | 5% | عتبة التحذير |
| Min Readiness / Supply / Morale | 30 / 20 / 25 | حدود البدء |

### 4.4 السيناريوهات اليمنية

`MaN → Phase 2 → Build Yemen Scenarios`

يُنشئ في `Assets/_Project/Data/Scenarios/`:

| السيناريو | الساحة | الزرقاء | الحمراء |
|-----------|--------|---------|---------|
| `al-hudaydah-2022` | الحديدة (ساحلي/حضري) | هجوم شامل — ميكا + مدرعات | دفاع متعمق — مشاة + مدفعية |
| `taiz-2022` | تعز (جبلي) | كمائن — مشاة خفيفة + قوات خاصة | دفاع مرن — استطلاع + هاونات |
| `marib-2022` | مأرب (صحراوي) | التفاف — مدرعات + مدفعية | دفاع متعمق — مشاة + دفاع جوي |

كل سيناريو يُنتج **ملف تحقق** بجانبه: `al-hudaydah-2022.validation.md` يحتوي:
- عدد الألوية/العقد/الأفراد لكل جيش.
- التكلفة الفعلية مقابل الميزانية.
- المعنويات والإمداد المرجّحة.
- كل نتائج `BudgetValidator` (errors/warnings/info).

> **لماذا لا تُخزَّن الشجرة الكاملة في الـ asset؟**
> لأن 3 ألوية × 4 كتائب × 4 سرايا × 3 فصائل = ~144 عقدة/جيش، وتخزينها في YAML يجعل الملف غير قابل للقراءة
> وغير قابل للتعديل يدويًا. بدلًا من ذلك نخزّن **المدخلات الحتمية** (Seed + القوالب + الميزانية) ونعيد
> بناء الشجرة عند التحميل — نفس الشجرة بالضبط (اختبار `Generate_IsDeterministicForSameSeed`).
> راجع ADR-018.

---

## 5. تشغيل الاختبارات

### 5.1 من المحرر

1. `Window → General → Test Runner`.
2. تبويب **EditMode**.
3. `Run All`.

**النتيجة المتوقعة:** **142 حالة اختبار** جديدة كلها ناجحة (0 failed، 0 skipped).
مع اختبارات المرحلة 1 (33) يصبح إجمالي EditMode في المشروع **175 حالة**.

| الملف | العدد | يختبر |
|-------|-------|-------|
| `WeaponDefinitionTests` | 9 | الصلاحية، القيم المشتقة، الانفجارية |
| `WeaponLoadTests` | 11 | الصلاحية، نسبة الذخيرة، الفعالية |
| `PersonnelConfigTests` | 8 | الاتساق، الخسائر، نسب الفقدان |
| `UnitTemplateTests` | 8 | الصلاحية، تكلفة الميزانية، الذخيرة |
| `NatoSymbolTests` | 26 | **ذهاب-وعودة 560 تركيبة**، أخطاء التحليل (16 دالة، منها 10 حالات TestCase) |
| `ArmyNodeTests` | 19 | الشجرة، الحماية من الدوران، التجميع |
| `ArmyModelTests` | 14 | البنية الهرمية، الميزانية، المتوسطات |
| `BudgetValidatorTests` | 16 | الحدود، الميزانية، التوازن |
| `ArmyGeneratorTests` | 17 | الحتمية، احترام الميزانية، الاستثناءات |
| `ScenarioDefinitionTests` | 14 | الصلاحية، JSON ذهابًا وعودة |

### 5.2 من سطر الأوامر (CI)

```bash
Unity -batchmode -projectPath . -runTests -testPlatform EditMode \
      -testResults TestResults-editmode.xml -logFile test.log
```

---

## 6. اختبار النجاح اليدوي (ID: P2-AC-1)

**الهدف:** إثبات أن النظام يُنتج جيشًا ضمن الميزانية بهيكل صحيح ويُصدّر JSON سليمًا.

### الخطوات

1. `MaN → Phase 2 → NATO Symbol Preview`.
2. اختر: Affiliation = `Hostile`، Role = `Armor`، Echelon = `Battalion`.
   - **المتوقع:** الرمز = `SHG5CA---------`.
   - في حقل التحليل، أدخل `SHG5CA` واضغط «تحليل» → ✅ والنتيجة `Role=Armor, Echelon=Battalion`.
   - جرّب رمزًا خاطئًا `SHGZCA` → ❌ رسالة «خانة المستوى يجب أن تكون رقمًا».
3. افحص `Assets/_Project/Data/Scenarios/al-hudaydah-2022.asset` في الـ Inspector:
   - `Map Anchor` = `al-hudaydah`.
   - `Friendly Army/BudgetPoints` = 10000، `GeneratorSeed` = 1001.
   - `Hostile Army/Strategy` = `DefenseInDepth`.
4. افتح ملف `al-hudaydah-2022.validation.md`:
   - عدد الألوية الزرقاء بين 2 و6.
   - عدد الألوية الحمراء بين 2 و6.
   - `Validation: N issues (errors=False, ...)` — **لا أخطاء**.
   - اختلال التوازن ≤ 15%.

### معيار القبول

- [ ] لا أخطاء ترجمة.
- [ ] 142 حالة اختبار (المرحلة 2) ناجحة.
- [ ] `NatoSymbol` يُعيد `SHG5CA---------` ويفكّه صحيحًا.
- [ ] السيناريوهات الثلاثة تُبنى بدون أخطاء في Console.
- [ ] كل `BudgetValidator` على السيناريوهات: `errors=False`.
- [ ] تكلفة كل جيش ≤ 10000.

### اختبار سريع من الكود (اختياري)

أنشئ ملفًا مؤقتًا في `Assets/Temp/SmokePhase2.cs` واحذفه بعد التنفيذ:

```csharp
using MaN.Domain.Definitions;
using MaN.Domain.Services;
using UnityEditor;
using UnityEngine;

public static class SmokePhase2
{
    [MenuItem("MaN/Temp/Smoke Phase 2")]
    public static void Run()
    {
        var structure = AssetDatabase.LoadAssetAtPath<ArmyStructureConfig>(
            "Assets/_Project/Data/Domain/ArmyStructureConfig.asset");
        var platoon = AssetDatabase.LoadAssetAtPath<UnitTemplate>(
            "Assets/_Project/Data/Definitions/UnitTemplates/inf-platoon.asset");

        var generator = new ArmyGenerator(structure);
        var army = generator.Generate(new ArmyGenerator.Options
        {
            Seed = 12345,
            BudgetPoints = structure.DefaultBudgetPoints,
            PrimaryPlatoonTemplate = platoon,
            ArmyName = "فحص"
        });

        Debug.Log($"cost={army.ComputedCost}/{army.BudgetPoints} " +
                  $"platoons={army.NodesAt(EchelonType.Platoon).Count()} " +
                  $"men={army.TotalPersonnel}");

        army.RecomputeCost();
        var report = new BudgetValidator(structure).ValidateArmy(army);
        Debug.Log(report.ToSummaryString());
    }
}
```

---

## 7. الأخطاء المتوقعة وحلولها

| # | الخطأ | السبب | الحل |
|---|-------|-------|------|
| 1 | `CS0246: MapOrigin could not be found` | `MaN.Gameplay.asmdef` مفقود أو `autoReferenced` خطأ | تأكد من وجود الملف في `Assets/Code/Gameplay/` وأن References تحتوي `MaN.Map` |
| 2 | `CS0246: MapAnchor` في `ScenarioDefinition.cs` | `MaN.Domain.asmdef` لا يشير إلى `MaN.Map` | أضف `MaN.Map` إلى References |
| 3 | `InvalidOperationException: العقدة X لها أب بالفعل` | محاولة إضافة نفس العقدة لاثنين | خطأ استخدام — استخدم `RemoveChild` قبل الإضافة |
| 4 | `InsufficientBudgetException` عند التوليد | الميزانية < (MinBrigades × MinBattalions × MinCompanies × MinPlatoons × سعر الفصيل) | زِد `BudgetPoints` أو قلّل الحدود الدنيا، أو استخدم `EnforceBudget = false` |
| 5 | تكلفة الجيش > الميزانية رغم التوليد | `EnforceBudget = false` أو قالب سلاح بـ `BudgetCost` سالب | تحقق من `EnforceBudget`، وشغّل `WeaponDefinition.IsValid` |
| 6 | `[MaN] سلاح مفقود` | تشغيل 4.2 قبل 4.1 | أعد تنفيذ 4.1 ثم 4.2 |
| 7 | `[MaN] MapAnchor مفقود` | تشغيل 4.4 قبل `MaN → Phase 1 → Create Yemen Map Assets` | نفّذ أداة المرحلة 1 أولًا |
| 8 | اختلال توازن > 15% في التقرير | القوالب الداعمة مختلفة التكلفة، أو `MaxBrigades` مختلف | اضبط `SupportTemplateChance` أو وحّد الميزانيات؛ أو اقبل التحذير إن كان مقصودًا |
| 9 | `NatoSymbol.TryParse` يفشل على رموز قديمة | الصيغة القديمة كانت `SFGPUCI` (بلا رقم مستوى) | الصيغة الجديدة تتطلب رقم المستوى (`SFG4CI`) — راجع ADR-016 |
| 10 | JSON لا يطابق الأصل | إضافة حقل عام جديد للـ SO بدون إضافته للـ DTO | كل حقل SO يحتاج مقابلًا في `ScenarioDto` — راجع §8 |

---

## 8. إضافة سلاح أو قالب جديد (توثيق العملية)

### سلاح جديد

1. `Assets/_Project/Data/Definitions/Weapons/` → `Right Click → Create → MaN/Domain/Weapon Definition`.
2. املأ الحقول:
   - `Id` بصيغة kebab-case (`my-weapon`) — لا underscores أو مسافات.
   - `Effective Range ≤ Maximum Range`.
   - `Budget Cost ≥ 0`.
   - `Rounds Per Budget Point`: كم طلقة تكلف نقطة واحدة (0 = الذخيرة مجانية).
3. أضف المعرّف إلى `WeaponDatabase.Specs` إن أردت أن تُنشئه الأدوات تلقائيًا.

### قالب جديد

1. `Right Click → Create → MaN/Domain/Unit Template`.
2. `Base Budget Cost` = عدد الأفراد (1 نقطة/فرد) — **لا تُضِف تكلفة الأسلحة هنا**، تُحسب تلقائيًا.
3. أضف `WeaponLoad` لكل سلاح: السلاح + العدد + الذخيرة.
4. الذخيرة المنطقية = `MagazineSize × 10 × Count` (10 مخازن/نسخة).

### إضافة حقل للسيناريو

يجب إضافته في **مكانين**:
1. حقل `[SerializeField]` في `ScenarioDefinition`.
2. حقل عام في `ScenarioDto`.
3. نسخه في `ToDto()` و`FromJson()`.

اختبار `JsonRoundTrip_TwiceIsStable` سيكشف أي نسيان.

---

## 9. ما بعد المرحلة 2 (تمهيد للمرحلة 3)

الطبقة جاهزة لشاشة الإعداد (Phase 3):
- `ArmyGenerator.Options` = مدخلات الواجهة (Budget/Strategy/Seed/القوالب).
- `BudgetValidator.ValidationReport` = تغذية شريط التحقق الحي في الواجهة.
- `ArmyModel` = كائن قابل للتعديل (إضافة/حذف فصائل) مع تحقق فوري.
- `NatoSymbol` = أيقونة كل عقدة في شجرة الوحدات.
- `ScenarioDefinition.ToJson/FromJson` = حفظ/تحميل إعداد المستخدم.

---

_آخر تحديث: 2026-12-13 — المرحلة 2._
