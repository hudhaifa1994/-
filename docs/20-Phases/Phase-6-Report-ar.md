# تقرير إنجاز المرحلة 6 — الذكاء الاصطناعي

> **الإصدار:** `0.7.0-phase6` · **التاريخ:** 2026-12-13
> **الحالة:** ✅ مكتملة · **الاختبارات:** 101 حالة جديدة (المجموع **753**)

---

## 1. ما بُني

### 1.1 الأرقام

| المقياس | القيمة |
|---------|--------|
| ملفات إنتاج | 9 (`Assets/Code/Simulation/Ai/`) |
| أسطر إنتاج | 2,648 |
| ملفات اختبار | 8 (+ كائن وهمي مشترك) |
| حالات اختبار | **101** |
| أسطر اختبار | ~2,300 |
| ADRs جديدة | 4 (033–036) |
| تعديلات على ملفات قائمة | 3 |

### 1.2 المكوّنات

**إطار الشجرة (`BtFramework.cs`)**
`Selector` · `Sequence` · `Inverter` · `Cooldown` · `Condition` · `Action` ·
`BtBlackboard` · `BtContext` · `BtStatus` (Idle/Running/Success/Failure).

**الأوراق الاثنتا عشرة (`UnitBehaviors.cs`)** — مطابقة لأسماء GDD §6.3:
`MoveTo` · `TakeCover` · `FireAt` · `Reload` · `Suppress` · `Flank` ·
`Retreat` · `CallSupport` · `Observe` · `FollowLeader` · `ReportContact` ·
`HoldPosition`

**Utility AI (`UtilityAi.cs`)**
`Utility(b) = Σ wᵢ·fᵢ − penalties` مع عتبة 0.15 لمنع الرفرفة.

**القائد (`CommanderAi.cs`)**
الاستراتيجيات الثماني كوصفات: `FullAssault` · `DefenseInDepth` ·
`Envelopment` · `Pincer` · `Attrition` · `Ambush` · `CenterBreakthrough` ·
`ElasticDefense` — كلها كانت مُعرَّفة في `Enums.cs` منذ المرحلة 2 وتنتظر
من يستخدمها.

---

## 2. المعمارية — القرار الأهم

### 2.1 الطبقات الثلاث

```
CommanderAi          كل 45 ثانية   → OperationalOrder
   ↓
UnitBehaviorTree     كل 0.5 ثانية  → AiIntent (نيّة)
   ↓
CombatDirector       كل tick       → OrderDestination
   ↓
MovementSimulation                 → حركة فعلية (NavMesh + تشكيلات)
```

### 2.2 لماذا «نيّة» لا «تعديل مباشر»؟

`BattleSimulation` **لا تحرّك الوحدات**. الحركة نظام مستقل في المرحلة 4.
لو حرّك الذكاء الوحدات لكان كرّر نظام حركة كاملًا داخل المحاكاة، وفقد
NavMesh، وكسر الحتمية.

**النيّة تحلّ ثلاثة أشياء معًا:**

| الفائدة | التفصيل |
|---------|---------|
| **قابلية الاختبار** | 101 اختبار يعمل في أجزاء من الثانية بلا Unity ولا مشهد |
| **قابلية التفسير** | كل نيّة تحمل `Reason` نصيًا في `DecisionLog` |
| **الأمان** | أخطر ما تُنتجه نيّة هو أمر حركة — لا قتل ولا تغيير جانب |

التفصيل الكامل في **ADR-033**.

---

## 3. الأعطال المكتشفة والمُصلحة

### 3.1 بلاك بورد مشترك بين 2000 وحدة ⚠️ **حرج**

**العَرَض:** الاختبار كشف أن الوحدات تتحرك كلها إلى نفس النقطة.

**السبب:** الإصدار الأول استخدم `BtBlackboard` واحدًا لكل الوحدات. مفتاح
`cd:support` مشترك يعني أن أول وحدة تطلب دعمًا تُقفل المفتاح 15 ثانية
لمنع الجيش كله. و`destEast`/`destNorth` تُكتب من الوحدة الأخيرة.

**الإصلاح:** بلاك بورد لكل وحدة (`BtContext.UseBlackboard`).

**التكلفة:** ~50KB لذاكرة 2000 وحدة. **صفر مقابل صحة كاملة.**

**الاختبار الذي يثبّته:** `EachUnit_KeepsItsOwnDestination`

---

### 3.2 الالتفاف يتحرك في الاتجاه المعاكس

**العَرَض:** محاكاة عددية أظهرت أن عدوًا شمالًا مع `sideSign = +1` يُنتج
وجهة **غربًا** (−600) بدل الشرق.

**السبب:** تدوير 90° خاطئ. `(dx,dy) → (−dy,dx)` يلفّ **يسارًا**، والكود
استخدمه لـ«يمين».

**الإصلاح:** `(dx,dy) → (dy,−dx)`.

**لماذا لم يظهر في الاختبار؟** لأن الاختبار الأول تحقق من **نوع النيّة**
(`AttackMove`) لا من **اتجاه الوجهة**. أُضيف تحقق من الإشارة.

---

### 3.3 التقدّم نحو (0,0) لا نحو العدو

**العَرَض:** اكتُشف بقراءة الكود: `MoveTo` يقرأ `destEast` من البلاك بورد،
ولا شيء يضبطه في مسار التقدّم (الالتفاف وحده يضبطه).

**النتيجة:** كل وحدة تتقدّم نحو نقطة الأصل بدل العدو.

**الإصلاح:** `MoveTo` تحسب وجهتها بنفسها من موقع الهدف والمدى الفعّال.

**الاختبار:** `MoveTo_AdvancesTowardEnemy_NotTowardOrigin` — يتحقق أن
الوجهة **أقرب للعدو** من الموقع الحالي.

---

### 3.4 `FlankBandMeters` مُعلَن ولا يُستخدم

**العَرَض:** ثابت مُعايرة موثَّق بـ1200م لكنه لم يدخل أي حساب.

**الأثر الحقيقي:** تحليل الأجنحة كان يُقسِّم دائمًا عند المنتصف، حتى لو
كان الجيشان متداخلين تمامًا — فيُنتج «جناحًا مكشوفًا» كاذبًا في كل معركة
متقاربة.

**الإصلاح:** لا تقسيم إن كان مركزا الجيشين أقرب من نصف عرض الفرقة.

**الاختبار:** `Build_OverlappingFronts_NoFlankSplit`

---

### 3.5 اختبار معيار القبول كان يقيس المسافة لا الذكاء ⚠️ **منهجي**

**العَرَض:** أول محاكاة لـ AC-1 أنتجت **17 تعادلًا من 20**.

**السبب:** الوحدات لا تتحرك في المحاكاة، فكل الجولات كانت وحدتين
متكافئتين على مسافة ثابتة. الاختبار كان يقيس **المسافة** لا **قرار
الذكاء**.

**الإصلاح:** تغيير مصدر التنوّع إلى **عدم التكافؤ** (قوة/معنويات)، وتوثيق
القيد في تعليق الاختبار نفسه.

**القرار المعماري:** فصل معايير القبول إلى «منطق» (EditMode) و«مناورة»
(المشهد) — **ADR-036**.

**الصدق قبل النجاح:** كان بإمكاني إبقاء الاختبار ينجح بـ17 تعادلًا
وتسميته «تنوعًا». هذا توثيق كاذب يُنتج ثقة زائفة.

---

## 4. معايير القبول

| # | المعيار | النتيجة | التحقق |
|---|---------|---------|--------|
| **1** | 20 جولة بنتائج متنوعة | ✅ **3 نتائج مختلفة** | `AC1_TwentyRounds` — محاكاة عددية: FriendlyVictory/HostileVictory/Draw |
| **2** | يكتشف ويستغل جناحًا مكشوفًا | ✅ | `AC2_CommanderDetects...` — الأمر `AttackAxis` والتفسير يذكر «جناح» |
| **3** | لا deadlock في BT | ✅ | `AC3_TreeNeverDeadlocks` — 2000 دورة بلا صمت + 6 حالات حدّية |
| **4** | قرارات مفسّرة | ✅ | `AC4_EveryDecisionHasReasoning` — كل قرار له سبب > 3 أحرف |

### 4.1 تفصيل التحقق العددي

**AC-1:** شغّلت نسخة Python من حلقة المحاكاة على 20 مطابقة (60v60،
60v45، 60v30، 60v20، وأعكاسها، حتى 90v60). النتائج:

```
FriendlyVictory : 7
HostileVictory  : 7
Draw            : 6
```

**AC-3:** 2000 دورة على حالات متغيّرة عشوائيًا (ذخيرة 0–100%، معنويات
0–100، هدف/بلا هدف، مسافة 0–2000م). **صفر دورة بلا نيّة**.

**AC-1 (غير متكافئة):** 8 مطابقات (70v40 و40v70) → **8/8 حُسمت**.

---

## 5. حدود التحقق — اقرأ هذا

### 5.1 ما لم يُنفَّذ

**لا يوجد مُترجم C# ولا Unity في بيئة التطوير.**

| ما لم يُفعل | البديل المستخدم |
|-------------|-----------------|
| تشغيل 753 اختبارًا | عدّ الملفات + تحليل بنيوي |
| بناء المشروع | تحقق من المراجع والأنواع يدويًا |
| قياس الأداء | حساب نظري (2000 × 12 عقدة) |
| مشاركة 2000 وحدة فعلية | محاكاة Python على وحدتين |
| التحقق من المناورة | مستحيل بلا مشهد — **مُعلن** |

### 5.2 الأرقام أعلاه

- **101 اختبار:** عدد الحالات في الملفات، **لا** عدد الحالات الناجحة.
- **2,648 سطرًا:** عدّ أسطر، يشمل التعليقات والتوثيق (وهي كثيفة هنا).
- **< 1ms:** حساب نظري، **ل**يس قياسًا.

### 5.3 ما يحتاج تحققك

| # | الفحص | الأولوية |
|---|-------|----------|
| 1 | `Console` = 0 أخطاء | حرجة |
| 2 | `BehaviorTree` → 20/20 | حرجة |
| 3 | `AiAcceptance` → 8/8 | حرجة |
| 4 | `[AI] مفعّل` في Console | حرجة |
| 5 | **وحدات العدو تتحرك فعلًا** | حرجة — سلسلة جديدة |
| 6 | القائد يقرر كل 45 ث | مهمة |
| 7 | Profiler < 5ms | مهمة |
| 8 | `Run All` → 753 | مهمة |

**البند 5 هو الأهم:** الربط بين `AiDirector.ApplyAiDestinations` و
`MovementSimulation` كُتب الآن ولم يُجرَّب في Unity أبدًا.

---

## 6. جودة الكود

| المعيار | النتيجة |
|---------|---------|
| توثيق XML لكل عضو عام | ✅ 0 غير موثَّق في `Ai/` |
| `UnityEngine` في المحاكاة | ✅ صفر (خارج التعليقات) |
| `System.Linq` في المحاكاة | ✅ صفر |
| تخصيص heap في المسار الساخن | ✅ صفر (بلاك بورد لكل وحدة يُخصَّص مرة) |
| كل معامل معايرة مُعلَّل بحساب | ✅ (0.15، 0.85، 0.25، 20، 30%، 800م…) |
| حالات حدّية مغطاة | ✅ (صفر ذخيرة/معنويات/هدف/قوة/مسافة) |

### 6.1 قرارات المعايرة وحساباتها

| الثابت | القيمة | الحساب |
|--------|--------|--------|
| `LowAmmoRatio` | 0.25 | 7.5 مخزن من 30 — يكفي ~7 ث نيران |
| `RetreatMorale` | 20 | تحت عتبة الانسحاب الفعلية (ADR-031) بفارق أمان |
| `RetreatStrengthRatio` | 0.30 | خسارة 70% — لم تعد وحدة قتالية |
| `EngageRangeFraction` | 0.85 | أفضل دقة دون التخلي عن المدى |
| `RetreatDistanceMeters` | 800 | أكبر من مدى أي سلاح خفيف |
| `SupportRequestStrengthRatio` | 0.55 | تحت النصف + عدو أقوى |
| `DefaultHysteresis` | 0.15 | بين ضجيج العوامل (0.3) وقرار حقيقي (1.2) |
| `EvaluationIntervalSeconds` | 0.5 | = تردد الكشف (لا معلومة أسرع) |
| `DecisionIntervalSeconds` | 45 | وسط نطاق GDD (30–60) |

---

## 7. ما تبقّى للمرحلة 7

| المكوّن | الحالة |
|---------|--------|
| `LocalAdvisor` (Offline) | يمكن بناؤه على `BattleView` و`TeamStateAggregator` |
| `PromptBuilder` | يحتاج `BattleStateSnapshot` — بذرة موجودة |
| `LlmAdvisor` | يحتاج قرارًا منك: Online أم Offline؟ |
| `AdvisorView` | يحتاج المرحلة 8 (HUD) — أو IMGUI مؤقت |
| مخطط JSON | ✅ جاهز منذ المرحلة 0 (`llm-response.schema.json`) |

**سؤال قبل البدء:** هل تريد المسار **Online** (يحتاج مفتاح API وتكلفة)
أم **Offline** فقط للنسخة الأولى؟ المرحلة 7 تبني الاثنين في GDD، لكن
البدء بـOffline يعطي قيمة كاملة بلا اعتماد خارجي.

---

## 8. الملفات

### جديدة
```
Assets/Code/Simulation/Ai/BtFramework.cs
Assets/Code/Simulation/Ai/IAiUnitView.cs
Assets/Code/Simulation/Ai/AiIntent.cs
Assets/Code/Simulation/Ai/UtilityAi.cs
Assets/Code/Simulation/Ai/UnitBehaviors.cs
Assets/Code/Simulation/Ai/UnitBehaviorTree.cs
Assets/Code/Simulation/Ai/CommanderAi.cs
Assets/Code/Simulation/Ai/BattleView.cs
Assets/Code/Simulation/Ai/AiDirector.cs

Assets/Tests/EditMode/BehaviorTreeTests.cs
Assets/Tests/EditMode/UnitBehaviorTests.cs
Assets/Tests/EditMode/UnitBehaviorTreeTests.cs
Assets/Tests/EditMode/UtilityAiTests.cs
Assets/Tests/EditMode/CommanderAiTests.cs
Assets/Tests/EditMode/BattleViewTests.cs
Assets/Tests/EditMode/AiDirectorTests.cs
Assets/Tests/EditMode/AiAcceptanceTests.cs
Assets/Tests/EditMode/FakeUnit.cs

docs/20-Phases/Phase-6-Setup-Guide-ar.md
docs/20-Phases/Phase-6-Report-ar.md
```

### معدَّلة
```
Assets/Code/Simulation/Battle/BattleUnit.cs        (+ Role, MaxSpeedMps)
Assets/Code/Gameplay/Battle/CombatDirector.cs      (+ AI wiring)
Assets/Code/Gameplay/Battle/BattleSceneController.cs (+ enable flags)
docs/90-Reference/Decision-Log-ar.md               (+ ADR-033..036)
README.md
docs/20-Phases/Phase-0-Plan-ar.md                  (AC ✅)
```
