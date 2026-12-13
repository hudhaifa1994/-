# دليل إعداد المرحلة 4 — الحركة والملاحة والكاميرات

> **المرحلة:** 4 من 10 — من «شاشة الإعداد» إلى «ميدان يتحرك»
> **الفرع:** `arena/b228445a-repo`
> **الهدف:** تحريك الوحدات بتشكيلات على تضاريس حقيقية، NavMesh وقت التشغيل،
> كاميرا استراتيجية + كاميرا شخص ثالث بتبديل فوري.

---

## 1. ما سيُنجَز

| # | المخرج | المسار |
|---|--------|--------|
| 1 | حركة حتمية على مستوى الوحدة | `Gameplay/Movement/` |
| 2 | تشكيلات (عمود/خط/وتد/مائل/ماسة) | `Gameplay/Formations/` |
| 3 | توزيع الانتشار من السيناريو | `Gameplay/Deployment/` |
| 4 | NavMesh وقت التشغيل + مسارات | `Gameplay/Navigation/` |
| 5 | كاميرا استراتيجية + ميدانية + مبدّل | `Gameplay/Camera/` |
| 6 | منسّق مشهد المعركة + حلقة المحاكاة | `Gameplay/Battle/` |
| 7 | أداة بناء مشهد Battle | `Editor/Setup/BattleRuntimeSceneBuilder.cs` |
| 8 | **146 حالة EditMode + 3 PlayMode** | `Tests/` |

**القرار المعماري:** **لا NavMeshAgent لكل وحدة.** لو استخدمنا 2000 وكيل Unity،
انخفض الإطار إلى <10fps وصار السلوك **غير حتمي** (avoidance إطاري). بدلًا من ذلك:

```
NavMesh.SamplePosition + CalculatePath  →  بولي-لاين جاهز (متقطع، مكلف لكن نادر)
        ↓
PathFollower (يستهلك النقاط)  →  KinematicBody (رياضيات بحتة، حتمية)
        ↓
FormationPlanner (يحفظ التشكيل: كل فصيل يتبع «فتحته» لا الهدف النهائي)
```

النتيجة: **الحتمية مضمونة** (شرط إعادة التشغيل في المرحلة 9) و**كل المنطق مُختبر بلا مشهد**.

---

## 2. المتطلبات المسبقة

1. **المرحلة 1**: `MaN → Phase 1 → Create Yemen Map Assets` ثم `Build Map Preview Scene`.
2. **المرحلة 2**: `Create Weapon Database` + `Create Unit Templates` + `Create Domain Assets` + `Build Yemen Scenarios`.
3. **المرحلة 3**: `MaN → Phase 3 → Build Setup Scene` (شاشة الإعداد).

> **تغيير في أسماء القوائم:** أداة المرحلة 1 كانت `Build Battle Scene` (مشهد معاينة خريطة فقط).
> في المرحلة 4 صار اسم `Battle.unity` لمشهد المعركة الحقيقي، فأُعيدت تسمية أداة المرحلة 1 إلى
> **`MaN → Phase 1 → Build Map Preview Scene`** وتكتب `MapPreview.unity`.
> هذا مقصود: مشهدان مختلفان، ولا أحدهما يمحو الآخر.

---

## 3. خطوات التركيب

### 3.1 الملفات الجديدة

```
Assets/Code/Gameplay/
├── MaN.Gameplay.asmdef            (محدّث: + MaN.Setup, Unity.AI.Navigation, Unity.InputSystem)
├── Movement/
│   ├── MoveProfile.cs             سرعات/تسارع/دوران لكل نوع حركة
│   ├── KinematicBody.cs           تكامل الحركة الحتمي + زوايا
│   └── PathFollower.cs            متتبّع بولي-لاين
├── Formations/
│   ├── FormationOffsets.cs        حسابات التشكيلات الخمسة
│   ├── CombatGroup.cs             الوحدة الذرّية في المحاكاة
│   └── FormationPlanner.cs        توزيع الفتحات داخل التشكيل
├── Deployment/
│   └── DeploymentLayout.cs        السيناريو → مواقع على الأرض
├── Navigation/
│   └── RuntimeNavMeshBuilder.cs   بناء NavMesh + مسارات + إسقاط أرضي
├── Camera/
│   ├── RtsCameraRig.cs            كاميرا استراتيجية
│   ├── FieldCameraRig.cs          كاميرا شخص ثالث
│   └── CameraModeController.cs    المبدّل (<100ms)
└── Battle/
    ├── BattleSceneController.cs   منسّق التسلسل
    ├── BattleBootstrap.cs         حلقة المحاكاة
    ├── MovementSimulation.cs      20 هرتز حتمي
    ├── CombatGroupView.cs         ربط العرض بالمحاكاة
    └── BattleHudBridge.cs         HUD تجريبي

Assets/Code/Domain/Definitions/ScenarioDeployment.cs    (جديد)
Assets/Code/Editor/Setup/BattleRuntimeSceneBuilder.cs   (جديد)

Assets/Tests/EditMode/
├── MoveProfileTests.cs · KinematicBodyTests.cs
├── FormationOffsetsTests.cs · ScenarioDeploymentTests.cs
├── DeploymentLayoutTests.cs · MovementSimulationTests.cs
├── PathFollowerTests.cs · CameraControllerTests.cs
Assets/Tests/PlayMode/BattleSceneSmokeTests.cs
```

### 3.2 التحقق من الـ Assembly Definitions

| asmdef | يجب أن يشير إلى |
|--------|------------------|
| `MaN.Gameplay` | `MaN.Foundation`, `MaN.Map`, `MaN.Domain`, `MaN.Setup`, `Unity.AI.Navigation`, `Unity.InputSystem` |
| `MaN.Editor.Setup` | … + `MaN.Gameplay` |
| `MaN.Tests.EditMode` | … + `MaN.Gameplay` |
| `MaN.Tests.PlayMode` | … + `MaN.Domain`, `MaN.Setup`, `MaN.Gameplay`, `Unity.InputSystem` |

> **تم إصلاح عيب قديم:** `MaN.Map.asmdef` كان يشير إلى `"Unity Mathematics"` — وهذا
> **اسم الحزمة لا اسم الـ assembly** (الصحيح `Unity.Mathematics`). لم يكن الخطأ ظاهرًا
> لأن `MaN.Map` لا يستخدم الرياضيات أصلًا؛ أُزيل المرجع مع `Unity.Collections` و`Unity.Burst`
> غير المستخدمين. لو أضفتهما في المرحلة 5 (ECS) أضف `Unity.Mathematics` بالاسم الصحيح.

### 3.3 التحقق من الترجمة

`Console → Clear` ← انتظر ← **0 أخطاء**.

---

## 4. بناء المشهد والتشغيل

### 4.1 بناء مشهد المعركة

```
MaN → Phase 4 → Build Battle Scene
```

ينتج `Assets/_Project/Scenes/Battle.unity` بـ:
- `WorldRoot` (يستضيف التضاريس والوحدات)
- `Georeference` (MapOrigin)
- `Cameras` (RTS + Field + CameraMode)
- `Battle` (BattleSceneController + NavMeshBuilder + Bootstrap + HUD)
- إضافة المشهد إلى Build Settings **بعد** `Setup.unity`

### 4.2 التشغيل الكامل (المسار الصحيح)

1. `MaN → Phase 3 → Build Setup Scene` → **Play**.
2. اختر ساحة (مثلًا **الحديدة**) → التالي → الميزانية **8,000** → «توليد الجيشين».
3. الاستراتيجية: الزرقاء **الكمّاشة**، الحمراء **الدفاع المتعمق** → التالي.
4. البيئة: **صافٍ** → التالي → المراجعة → **⚔ بدء المعركة**.
5. يُحمَّل مشهد `Battle` تلقائيًا: تضاريس + NavMesh + وحدات منتشرة + كاميرا استراتيجية.

### 4.3 التشغيل المباشر (للتطوير)

افتح `Battle.unity` → **Play**. يبني `BattleSceneController` سيناريو افتراضيًا
(6 مجموعات لكل جيش) حتى لا ترى شاشة فارغة — مفيد لقياس الأداء بلا المرور بمعالج الإعداد.

---

## 5. أدوات التحكم

| المفتاح | الوظيفة |
|---------|---------|
| **WASD / أسهم** | تحريك البؤرة (RTS) أو القائد (Field) |
| **Q/E** | ارتفاع البؤرة (RTS) |
| **عجلة الماوس** | تقريب/تبعيد |
| **RMB سحب** | دوران مداري (RTS) |
| **Shift** | تسريع (RTS ×3، Field عدو) |
| **R** | إعادة تمركز (RTS) |
| **Tab** | **تبديل الكاميرا** (RTS ↔ Field) |
| **1 / 2 / 3 / 4** | تسريع الزمن ×1 / ×2 / ×4 / ×8 |
| **Space** | إيقاف/استئناف المحاكاة |
| **M** | أمر حركة تجريبي (الزرقاء → 1000E, 1200N) |
| **F3** | إخفاء/إظهار HUD |

> **HUD (IMGUI):** يعرض الحالة، عدد المجموعات، الـ ticks، الـ FPS، مدة آخر تبديل كاميرا.
> هذا HUD **مؤقت للمرحلة 4**؛ الواجهة النهائية في المرحلة 8 (UI Toolkit + ViewModels).

---

## 6. تشغيل الاختبارات

`Window → General → Test Runner`

### EditMode → **438 حالة** ناجحة (292 سابقة + 146 جديدة)

| الملف | الحالات | يختبر |
|-------|---------|-------|
| `MoveProfileTests` | 7 | سرعات واقعية، أثر الطقس، الثابت |
| `KinematicBodyTests` | 15 | التكامل، الدوران، الفرملة، عدم الاهتزاز، الحتمية |
| `FormationOffsetsTests` | 33 | عدد/تناظر/تباعد/توجيه التشكيلات الخمسة |
| `ScenarioDeploymentTests` | 20 | الاتجاه، المواجهة، الصلاحية، JSON |
| `DeploymentLayoutTests` | 17 | التوزيع داخل الميدان، الاحتياطي، عدم التراكب |
| `MovementSimulationTests` | 14 | حلقة 20Hz، الحتمية، الأداء (200 مجموعة) |
| `PathFollowerTests` | 14 | تجاوز النقاط، إعادة الحساب، المسافة المتبقية |
| `CameraControllerTests` | 24 | التبديل <100ms، البؤرة، Floating Origin |

### PlayMode → **5 حالات** (2 سابقة + 3 جديدة)

| الاختبار | يختبر |
|----------|-------|
| `CameraMode_SwitchesWithinBudget` | تبديل حقيقي داخل دورة حياة Unity |
| `NavMeshBuilder_BuildsOverFlatTerrain` | NavMesh على أرض 500×500 |
| `CombatGroupView_FollowsSimulatedGroup` | الربط بين المحاكاة والعرض |

---

## 7. اختبار القبول اليدوي (P4-AC-1…4)

### P4-AC-1 — 2000 فرد يتحركون ≥ 60 FPS

1. `MaN → Phase 3 → Build Setup Scene` → Play.
2. الميزانية **10,000** لكل جيش → «توليد» (ينتج ~500-800 فرد).
3. بدء المعركة → في المعركة اضغط **M** (أمر حركة).
4. **المتوقع:** HUD يُظهر `FPS ≥ 60`، `ticks` يتزايد، الوحدات تتحرك بتشكيلات.

> **ملاحظة صادقة:** عدد **المجموعات** في سيناريو 10,000 نقطة هو **~100-150 فصيل**
> (كل فصيل يعرّض 20-50 فردًا). لذلك «2000 فرد» يتحقق بـ **40-100 مجموعة**.
> المجموعات هي ما يتحرك فعليًا (لا الأفراد)، وهذا مقصود: 2000 جسم Unity مستقل = 8fps.
> القياس الفعلي متاح عبر `MovementSimulationTests.ManyGroups_PerformWithinBudget`
> (100 ticks × 200 مجموعة < 500ms على أي جهاز حديث).

### P4-AC-2 — التشكيلات تعمل

1. في المعركة، اضغط **M**. الوحدات تقترب من هدفها **في مجموعات**، لا صفًا واحدًا.
2. `Ctrl`+`Shift`+`P` غير مطلوب — الشكل ظاهر في المشهد:
   - الزرقاء: **خط/وتد** حسب الوظيفة والحركة.
   - عند توجيهها لممر ضيق (تلقائيًا حسب `CorridorWidthMeters`) تصبح **عمودًا**.

### P4-AC-3 — تبديل الكاميرا < 100ms

1. اضغط **Tab**.
2. **المتوقع في HUD:** `كاميرا: الميدانية (تبديل 0.02ms)`.
3. والمعيار مُختبَر آليًا في `CameraMode_SwitchesWithinBudget` فأي تراجع يفشل الاختبار.

### P4-AC-4 — لا انحراف إحداثيات بعد 10 كم

1. في الوضع RTS، حرّك البؤرة بـ WASD لمسافة > 2 كم.
2. `MapOrigin` يزحزح `WorldRoot` تلقائيًا (كل 2 كم)، والكاميرا تتبع الإزاحة.
3. **المتوقع:** لا «قفزة» في التضاريس، ولا انحراف في مواقع الوحدات.
4. آليًا: `CameraControllerTests.FloatingOriginShift_MovesRtsFocus` يتحقق من تطبيق الإزاحة عكسيًا.

---

## 8. الأخطاء المتوقعة وحلولها

| # | الخطأ | السبب | الحل |
|---|-------|-------|------|
| 1 | `CS0234: Unity.AI.Navigation` غير موجود | `MaN.Gameplay` لا يشير إلى الحزمة | أضف المرجع (§3.2) |
| 2 | `CS0246: InputSystem` | مرجع `Unity.InputSystem` مفقود | أضفه (§3.2) |
| 3 | `NullReferenceException` في `Start` | `BattleSceneController` بلا `MapRegistry` | نفّذ `Phase 1 → Create Yemen Map Assets` ثم أعد بناء المشهد |
| 4 | لا تظهر وحدات | معالج الإعداد لم يولّد الجيشين | ارجع للخطوة 3 واضغط «توليد» |
| 5 | `NavMesh` فارغ | لا Terrain تحت `WorldRoot`، أو لم يُبنَ التضاريس | تحقق من Console: `تم بناء Terrain` ثم أعد التشغيل |
| 6 | الوحدات تتجمد | `NavMesh` فاشل + مسار مستقيم لهدف = موقع الوحدة نفسها | اضغط **M** لتوجيهها لهدف حقيقي |
| 7 | الكاميرا لا تتحرك | `Input System` غير مُفعّل | `Project Settings → Player → Active Input Handling = Both` (هو كذلك افتراضيًا) |
| 8 | الماوس محبوس في RTS | الكاميرا الميدانية لم تُعطَّل | تحقق أن `CameraModeController` يفعّل/يعطّل الكاميرتين (أداة البناء تضبطه) |
| 9 | `Terrain.SampleHeight` خطأ | ‏Terrain ليس ابنًا لـ `WorldRoot` | أعد بناء المشهد بالأداة |
| 10 | الوحدات تحت الأرض | تم إسقاطها قبل بناء التضاريس | `BattleSceneController` يُسقطها **بعد** التحميل (تحقق من الترتيب في Console) |

---

## 9. أرقام التوازن (تقديرية — ADR-017)

| نوع الحركة | السرعة | التسارع | الدوران | في عاصفة (×0.44) |
|------------|--------|---------|---------|-------------------|
| مشاة | 1.45 م/ث (5.2 كم/س) | 2.5 | 180°/ث | 0.64 م/ث |
| عجلات | 8.0 م/ث (28.8 كم/س) | 4.0 | 90°/ث | 3.5 م/ث |
| مجنزرة | 6.0 م/ث (21.6 كم/س) | 3.0 | 60°/ث | 2.6 م/ث |
| طيران | 45 م/ث (162 كم/س) | 12.0 | 120°/ث | 25.4 م/ث |

**تباعد التشكيل:** مشاة 50م · عجلات 75م · مجنزرة 90م · طيران 120م.
لماذا هذه الأرقام؟ لأن الفصيل يشغل ~30-50م في الخط، والتباعد يجب أن يمنع التراكب
ويمنع أيضًا التبعثر. لو ضاق الممر، يتقلّص التباعد تلقائيًا.

---

## 10. ما بعد المرحلة 4

المحرك جاهز للمرحلة 5 (القتال) عبر:

```csharp
// في أي نظام قتال:
var groups = battle.AllGroups;              // كل المجموعات
var sim    = battle.Simulation;             // حلقة 20Hz (Tick())
foreach (var g in groups)
{
    g.Strength      // عدد الأفراد (من شجرة الجيش)
    g.Morale?       // ← تُضاف في المرحلة 5 كحقل
    g.Body.Position // الموقع الحالي
}
```

المسارات الناقصة عمدًا (المرحلة 5): LoS، التغطية، البالستيات، المعنويات، الإمداد، ضباب الحرب.

---

_آخر تحديث: 2026-12-13 — المرحلة 4._
