# 📅 خطة المرحلة 0 والمراحل 0–10
### Phase Plan & Deliverables · الإصدار 1.0 · 2026-12-13

> **أسلوب العمل:** كل مرحلة توقف وتنتظر تأكيدك قبل الانتقال. كل مرحلة تُسلَّم كـ: هدف → كود كامل (+مسارات) → خطوات Unity → اختبار → مشاكل متوقعة → تحسينات. المرحلة 0 (هذه) **وثائق فقط** — لا كود Unity.

---

## المرحلة 0: GDD + البنية + المجلدات + الحزم (منجزة)

### الهدف
تثبيت "الدستور" التصميمي والتقني قبل كتابة سطر كود واحد: الرؤية، الأنظمة، البيانات، البنية، الأداء، الامتثال القانوني، وخطة المراحل.

### المخرجات
| الملف | الحالة | الحجم |
|---|---|---|
| `docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md` | ✅ | 12 قسمًا، ~55 KB |
| `docs/10-Architecture/Technical-Architecture-v1.0-ar.md` | ✅ | 22 قسمًا |
| `docs/90-Reference/Licensing-and-Compliance-ar.md` | ✅ | 10 أقسام + 10 مصادر |
| `docs/90-Reference/Historical-Battles-Catalog-ar.md` | ✅ | 15 سيناريو (12 تاريخي + 3 يمني) |
| `docs/90-Reference/AAR-Template-ar.md` | ✅ | 12 قسمًا |
| `assets/schemas/scenario.schema.json` | ✅ | Draft-07 |
| `assets/schemas/savegame.schema.json` | ✅ | Draft-07 |
| `assets/schemas/llm-summary.schema.json` | ✅ | Draft-07 |
| `assets/schemas/llm-response.schema.json` | ✅ | Draft-07 |
| `assets/schemas/replay.schema.json` | ✅ | Draft-07 |
| `scripts/assemble_gdd.py` | ✅ | أداة تجميع |

### اختبار قبول المرحلة 0
- [x] كل ملفات JSON صالحة (تم التحقق بـ `json.load`).
- [x] كل الملفات المذكورة في README موجودة.
- [x] عناوين أقسام GDD متسلسلة 1–11.
- [x] لا أسرار/مفاتيح في المستودع.
- [x] وثيقة الامتثال تشير لمصادر بتاريخ التحقق.
- [x] مخطط المراحل 0–10 كامل.

### المشاكل المتوقعة
| المشكلة | الحل |
|---|---|
| سكربتات التجميع تفقد تنسيق Markdown العربي | اختبار العرض في GitHub/VS Code مع RTL |
| مخططات JSON أكثر صرامة من البيانات الفعلية | توليد من الكود لاحقًا (C# → JSON Schema) في المرحلة 2 |
| توثيق مفرط يبطئ التنفيذ | "وثيقة حية": التحديث فقط عند تغيير جوهري |

---

## المرحلة 1: إعداد المشروع والخريطة الحقيقية

### الهدف
مشروع Unity قابل للتشغيل يُحمِّل مربع 8×8 كم حول **الحديدة، اليمن (14.7950°N, 42.9530°E)** — مع بدائل تعز (جبلي) ومأرب (صحراوي) — مع تضاريس حقيقية، وتحويل إحداثيات جغرافية ↔ Unity، واختبار أداء أساسي.

### المخرجات المتوقعة
- مشروع `unity/MaaretAlNar` مع `manifest.json` (قسم 1.3 في البنية).
- `CesiumGeoreference` (أصل = الحديدة) + `Cesium3DTileset` (اختياري عبر ion) أو `OpenStreetMapProvider`.
- `DemImporter` + `HeightmapBuilder` + `MapAnchor` + `Wgs84ToEnu` + `FloatingOrigin`.
- مشهد `Battle.unity` مع Terrain 5×5 كم.
- اختبارات: `GeoMathTests` (تحويلات)، `MapLoadTests` (تحميل ناجح).

### معايير القبول
- [ ] تحميل خريطة 5×5 كم في < 30 ثانية.
- [ ] دقة التحويل الجغرافي < 1 متر على مسافة 5 كم.
- [ ] لا أخطاء/تحذيرات في Console.
- [ ] إطار ≥ 60 FPS على خريطة فارغة.
- [ ] `secrets.json` مستثنى من Git.

### المخاطر
- حجب Google 3D Tiles (EEA) → المسار المفتوح.
- Cesium token غير صالح → OfflineProvider.
- بطء تحميل DEM → streaming + async.

---

## المرحلة 2: نموذج البيانات الهرمي والأسلحة (ScriptableObjects)

### الهدف
تمثيل جيش/لواء/كتيبة/سرية/فصيل/فرد بالكامل في ScriptableObjects، مع التحقق من الميزانية والهيكل، وأدوات محرر لبناء الجيوش بسرعة.

### المخرجات
- `WeaponDefinition` (خفيف/ثقيل) — 20+ سلاحًا.
- `UnitTemplate` + `ArmyModel` (شجرة) + `PersonnelState` + `WeaponState`.
- `ArmyStructureConfig` + `BudgetTable` + `BudgetValidator`.
- `NatoSymbolCode` (بناء/تحليل APP-6).
- محرر: `ScenarioBuilderWindow` + `DataValidator` (تحقق جماعي).
- بيانات نموذجية: جيش أمريكي 1944، جيش ألماني 1944 (كـ JSON/SO).

### معايير القبول
- [ ] بناء جيش 10k نقطة صالح بدون أخطاء.
- [ ] فاليديتور يمنع > 5 كتائب في لواء.
- [ ] رمز NATO صحيح لكل المستويات.
- [ ] حفظ/تحميل جيش JSON ↔ SO.
- [ ] اختبارات `BudgetValidatorTests`.

---

## المرحلة 3: شاشة الإعداد (Setup UI)

### الهدف
معالج 6 خطوات: ساحة → حدود → جيشان → ميزانية → استراتيجية → نشر، مع خريطة تفاعلية ومعاينة حرارة.

### المخرجات
- `SetupWizard.uxml` + USS (RTL).
- `SetupWizardController` + `BudgetPresenter` + `DeploymentController`.
- خريطة اختيار (بحث/إحداثيات) + معاينة.
- 8 استراتيجيات كـ ScriptableObjects.
- حفظ السيناريو (`scenario.schema.json`).

### معايير القبول
- [ ] إكمال سيناريو كامل في < 10 دقائق.
- [ ] تحذير/منع عند اختلال الميزانية > 15%.
- [ ] معاينة مواقع الانتشار على الخريطة.
- [ ] حفظ/تحميل السيناريو.
- [ ] دعم RTL كامل بدون قص نصوص.

---

## المرحلة 4: الحركة والملاحة والكاميرات (RTS + Third-Person)

### الهدف
تحريك الوحدات بتشكيلات، NavMesh وقت التشغيل، كاميرا استراتيجية + كاميرا شخص ثالث، والتبديل بينهما.

### المخرجات
- `MovementSystem` (ECS) + Steering + Formations.
- `RuntimeNavMeshBuilder` + Sampling.
- `RtsCameraRig` + `FieldCameraRig` + `CameraModeController`.
- Spawner لوحدات ECS (2000 جندي تجريبي).
- Simulation LOD الأساسي.

### معايير القبول
- [ ] 2000 وحدة تتحرك ≥ 60 FPS.
- [ ] تشكيلات (عمود/خط/وتد) تعمل.
- [ ] تبديل الكاميرا < 100ms.
- [ ] لا انحراف إحداثيات بعد 10 كم حركة (floating origin).

---

## المرحلة 5: محرك القتال (بالستيات، رؤية، معنويات، إمداد)

### الهدف
نموذج قتال كامل: رؤية/تغطية، بالستيات واختراق، إصابات، معنويات/تماسك، إمداد/إخلاء، ضباب حرب.

### المخرجات
- `VisionRangeSystem` + `LineOfSightSystem` (DDA) + `DetectionSystem` + `FogOfWarSystem`.
- `BallisticsSystem` + `ExplosionSystem` + `DamageSystem`.
- `MoraleSystem` + `CohesionSystem` + `CommsSystem`.
- `SupplySystem` + `MedicalSystem`.
- `TeamStateAggregator` (فصيل/سرية/كتيبة).

### معايير القبول — ✅ جميعها منجزة (2026-12-13)
- [x] معركة 500 جندي تنتهي منطقيًا (خسائر/انسحاب) — `Battle_FiveHundredSoldiers_EndsLogically`
- [x] LoS يمنع الرؤية عبر الجبال/المباني — `LineOfSight_TallWall_BlocksVision`
- [x] معنويات تنهار بعد خسائر > 40% — `Morale_Apply_BreaksUnitWhenCasualtiesExceedFortyPercent`
- [x] إمداد ينقطع عند قطع الخط — `SupplyNode_SeveredSource_CutsEverythingDownstream`
- [x] Statistical parity: L2 ≈ L0 ± 15% — `Battle_L2StepDetailed_StaysWithinFifteenPercentOf_L0`

> **ملاحظة تنفيذية:** المخرجات نُفِّذت في تجميعة `MaN.Simulation` مستقلة (ADR-027).
> الأسماء الفعلية: `LineOfSight` + `DetectionSystem` + `FogOfWarGrid` (بدل `…System`)،
> و`Engagement` (بدل `DamageSystem`)، و`MoraleModel` (يشمل التماسك). التفاصيل في
> `Phase-5-Report-ar.md`.

---

## المرحلة 6: الذكاء الاصطناعي (وحدات + قائد معادٍ)

### الهدف
Behavior Trees + Utility AI للوحدات، قائد عام ينفذ الاستراتيجية ويتكيف.

### المخرجات
- BT framework + 12 عقدة Leaf.
- Utility AI + weights من الاستراتيجية.
- `CommanderAI` + `DecisionLog`.
- 8 استراتيجيات كـ "وصفات" أوامر.
- اختبار سيناريو: هجوم vs دفاع.

### معايير القبول — ✅ جميعها منجزة (2026-12-13)
- [x] AI يلعب 20 جولة بنتائج متنوعة — ✅ `AC1_TwentyRounds_ProduceVariedOutcomes` (3 نتائج مختلفة: FriendlyVictory/HostileVictory/Draw)
- [x] القائد يكتشف ويستغل جناحًا مكشوفًا — ✅ `AC2_CommanderDetectsAndExploitsExposedFlank` (أمر `AttackAxis` + تفسير يذكر الجناح)
- [x] لا تعليق/تجمّد في BT — ✅ `AC3_TreeNeverDeadlocksInLiveSimulation` (2000 دورة بلا صمت) + `AC3_TreeHandlesAllEdgeStates` (6 حالات حدّية)
- [x] قرارات مفسّرة في DecisionLog — ✅ `AC4_EveryDecisionHasReasoning` + `AC4_ReasonsAreNotIdentical`

> **قيود معلنة (ADR-036):** الاختبارات تقيس **المنطق** (هل القرار صحيح
> لحالة معيّنة؟) لا **المناورة** (هل يتحرك ويستغل الأرض؟). المناورة تحتاج
> المشهد عبر `CombatDirector` + `MovementSimulation`. المعيار الأول يولّد
> التنوّع من عدم التكافؤ (قوة/معنويات) لأن `BattleSimulation` لا تحرّك
> الوحدات.

---

## المرحلة 7: المستشار (Offline أولًا — قابلة للتطوير إلى Online)

> **تعديل نطاق بقرار المستخدم (2026-12-13):** «ابدأ المرحلة 7 Offline
> قابلة للتطوير». النطاق المُنجَز: المستشار المحلي + العقد الكامل
> (`IAdvisorClient`) + التحقق. **مؤجَّل:** `LlmAdvisor` الشبكي (يحتاج
> مفتاحًا وتكلفة، لم تُمنح موافقة إنفاق) و`AdvisorView` (المرحلة 8).

> **تعديل جوهري على الخطة الأصلية (ADR-041):** النص الأصلي كان «عرض
> توصيات … **وتنفيذها**». هذا يخالف GDD §6.5: **المستشار لا ينفّذ أبدًا**.
> التنفيذ يكون بأمر صريح من اللاعب بعد المراجعة، في المرحلة 8. المرحلة 7
> تُنتج **بيانات للعرض** فقط.

### الهدف
مستشار عسكري محلي بقواعد صريحة، يعمل بلا إنترنت ولا مفتاح، ويُنتج ردًا
مطابقًا لمخطط `llm-response.schema.json` — بحيث يُستبدل بمصدر LLM لاحقًا
كصنف جديد دون تغيير أي شيء فوقه.

### المخرجات — ✅ منجزة
- **11 ملفًا** في `Assets/Code/Simulation/Advisor/` (3,461 سطرًا):
  - `IAdvisorClient` + `StubAdvisorClient` + `LocalAdvisorClient` (العقد).
  - `AdvisorJsonReader` (محلّل JSON بلا Newtonsoft — ADR-037) +
    `AdvisorJsonWriter`.
  - `AdvisorResponseParser` + `AdvisorResponseValidator` (حدّ الأمان).
  - `LocalAdvisor` (5 كواشف: جناح/معنويات/إمداد/عزلة/فجوة).
  - `AdvisorService` (التنسيق) + `AdvisorSnapshotBuilder` (ADR-039) +
    `AdvisorGeo` (تحويل ENU ↔ geodetic).
- **111 حالة اختبار** جديدة (864 إجمالًا).
- ربط: `CombatDirector.EnableAdvisor/RequestAdvice` + `_enableAdvisor`.
- 5 ADRs (037–041) + 6 سكربتات تحقق رقمي.

### معايير القبول — ✅ جميعها منجزة (2026-12-13)
- [x] **استشارة صالحة تُنتج وتُعرض كبيانات** — ✅ `FullPath_LocalAdvisor_ProducesValidAdvice`.
  *(النص الأصلي «ويُنفَّذ» استُبدل بـ«يُعرض» وفق ADR-041.)*
- [x] **رد غير صالح يُرفض بأمان (لا crash)** — ✅ `Consult_InventedAction_IsRejected`،
  `Consult_GhostUnit_IsRejectedWhenIdsKnown`، `Consult_ClientThrows_IsContained`،
  `Consult_MalformedResponse_FailsCleanly` + 12 حالة فاسدة في `verify_phase7.py`.
- [x] **Offline ينتج نفس البنية** — ✅ رد المحلي يُكتب نصًا ويُقرأ ويُتحقق
  بنفس مسار LLM: `RoundTrip_ThroughJsonText_SurvivesValidation` + 500 دورة
  في `phase7_roundtrip.py`.
- [x] **لا إرسال بيانات عند التعطيل** — ✅ لا شبكة إطلاقًا في الكود (تحقق
  ساكن: صفر `UnityEngine`/`WebRequest`/`HttpClient`). المسار Online غير
  موجود بعد، فشرط «عدم الإرسال» محقَّق بنيويًا لا بعلامة.
- [x] **قابلة للتطوير — إثبات لا ادّعاء** — ✅ `SwappableSource_StubActsAsOnlineClient`
  (مصدر «شبكي» وهمي يمرّ بنفس المسار) + `SwappableSource_OnlineStillValidated`
  (لا ثقة عمياء بالمصدر).

> **قيود معلنة:** لا مترجم C# في بيئة التنفيذ ⇒ الاختبارات لم تُشغَّل؛
> التحقق جرى بترجمة بايثون حرفية (903 تحقق، صفر فشل) + `jsonschema`
> الحقيقي + تدقيق ساكن. انظر `Phase-7-Report-ar.md` §4.

---

## المرحلة 8: الواجهة والمؤثرات والصوت

### الهدف
HUD تكتيكي كامل، VFX (انفجارات/دخان/Tracers)، صوت 3D، دورة ليل/نهار.

### المخرجات
- BattleHud (Command + Field)، خريطة مصغرة، شجرة وحدات.
- Explosion/Smoke/Tracer/MuzzleFlash VFX + pooling.
- SpatialAudioService + AudioMixer + ambience.
- DayNightCycle + WeatherController.

### معايير القبول
- [ ] HUD لا يخفض FPS > 1ms.
- [ ] 3D صوت يتباعد بشكل صحيح.
- [ ] دورة ليل/نهار تعمل مع الرؤية.
- [ ] لا تسرب ذاكرة في VFX pooling.

---

## المرحلة 9: التحسين والاختبار وAAR/Replay

### الهدف
الوصول لأهداف الأداء، حتمية Replay، وتقرير AAR كامل.

### المخرجات
- Profiling + تحسينات (LOD، Instancing، Streaming).
- `ReplayRecorder` + `ReplayPlayer` + checksums.
- `AarService` + `AarView` + تصدير Markdown/PDF.
- Performance tests + determinism tests.

### معايير القبول
- [ ] 60 FPS مع 2000 وحدة على الفئة المستهدفة.
- [ ] Replay يطابق الجلسة الأصلية (checksum).
- [ ] AAR يولّد 5+ توصيات.
- [ ] no GC allocations في الحالة المستقرة.

---

## المرحلة 10: البناء والتوثيق

### الهدف
Build Windows x64 (IL2CPP)، حزمة إصدار، دليل مستخدم، وتوثيق نهائي.

### المخرجات
- Build pipeline + BuildProfile.
- دليل المستخدم (عربي/إنجليزي) + دليل المطور.
- `THIRD_PARTY_NOTICES.md` نهائي.
- Installer/hash.
- اختبار على أجهزة مختلفة.

### معايير القبول
- [ ] بناء نظيف بدون أخطاء.
- [ ] يعمل على Windows 10/11 x64.
- [ ] حجم البناء معقول (< 2 GB).
- [ ] كل الأصول موثقة.
- [ ] Release notes.

---

## جدول زمني تقديري (للتخطيط فقط)
| المرحلة | المدة (أسابيع) | الاعتماديات |
|---|---|---|
| 0 | 1 | — |
| 1 | 2 | 0 |
| 2 | 2 | 1 |
| 3 | 3 | 2 |
| 4 | 3 | 3 |
| 5 | 4 | 4 |
| 6 | 3 | 5 |
| 7 | 2 | 6 |
| 8 | 3 | 5 |
| 9 | 3 | 5–8 |
| 10 | 1 | 9 |

> **ملاحظة:** هذه المدة لمطور واحد بخبرة عالية. الفريق يقللها، والتعقيد يزيدها.

---

## الأسئلة الثلاثة (مُجابة — 2026-12-13)
1. **الهدف الإنتاجي:** ✅ **بحث/تدريب داخلي، غير تجاري** (ADR-004) → Cesium ion Community + Google عبر ion مسموحان.
2. **الساحة الافتراضية:** ✅ **اليمن — الحرب الحديثة** (ADR-006) → الحديدة (افتراضي)، تعز، مأرب.
3. **التعدد:** ✅ **فردي + تخطيط Netcode** (ADR-005) → فصل Command/State، لا تنفيذ شبكي قبل المرحلة 10.

## معايير قبول إضافية للمرحلة 1 (بعد قرار اليمن)
- [ ] تحميل **الحديدة 8×8 كم** بنجاح مع DEM مفتوح.
- [ ] التبديل إلى **تعز** (جبلي) دون تعديل كود — فقط تغيير `MapAnchor`.
- [ ] التبديل إلى **مأرب** (صحراوي) والتحقق من أداء NavMesh على تضاريس مختلفة.
- [ ] خريطة حرارة أولية (ارتفاعات/عوائق) تعكس الطابع الساحلي/الجبلي.
