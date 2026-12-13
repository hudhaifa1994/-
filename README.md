# 🎖️ معركة النار — Ma'rakat Al-Nār

**لعبة محاكاة معارك عسكرية تكتيكية ثلاثية الأبعاد** | 3D Tactical Military Battle Simulator
**الإصدار:** 0.8.0-phase7 (المستشار المحلي) · **المحرك:** Unity 6.7 LTS (6000.7.x) · **المحرك البديل المدعوم:** Unity 6.3 LTS (6000.3.x)

---

> **حالة المشروع:** **المراحل 0–6 مكتملة** — وثائق معمارية كاملة (GDD + بنية تقنية + **36 ADR**) + مشروع Unity 6.7 LTS + نظام خريطة كامل (GeoMath, MapAnchor, DEM, Terrain) + **طبقة دومين كاملة** (شجرة جيش 6 مستويات، 18 سلاحًا، 10 قوالب، ميزانية وتوازن، مُولِّد حتمي، رمز NATO) + **شاشة إعداد معركة كاملة بـ UI Toolkit** + **محرك حركة حتمي** (تكامل حركي، 5 تشكيلات، NavMesh وقت التشغيل) + **محرك قتال كامل بلا UnityEngine** (خط نظر DDA، بالستيات، خسائر، معنويات، إمداد، إخلاء، اتصالات، ضباب حرب) + **ذكاء اصطناعي بثلاث طبقات** (شجرة سلوك بـ12 عقدة، Utility AI بعتبة 0.15، قائد عملياتي بثماني استراتيجيات، سجل قرارات مُفسَّر) + 3 ساحات يمنية + 3 سيناريوهات + **753 حالة اختبار EditMode + 5 PlayMode**.
> **المرحلة التالية:** المرحلة 7 (مستشار LLM — Online + Offline بقواعد). **بانتظار تأكيدك.**

---

## 📦 محتويات المشروع (المراحل 0–6)

| الملف | المحتوى |
|---|---|
| [`docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md`](docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md) | وثيقة تصميم اللعبة الكاملة (الرؤية، الحلقات، الأنظمة، الوحدات، البيانات، القوانين الفيزيائية، AI، LLM، UI، الصوت، AAR) |
| [`docs/10-Architecture/Technical-Architecture-v1.0-ar.md`](docs/10-Architecture/Technical-Architecture-v1.0-ar.md) | البنية المعمارية التقنية، مخطط المجلدات، مخططات النظام، جداول البيانات الرئيسية، حزم UPM، ميزانية الأداء، خطة المخاطر |
| [`docs/20-Phases/Phase-0-Plan-ar.md`](docs/20-Phases/Phase-0-Plan-ar.md) | خطة المرحلة 0 + مخطط المراحل 0–10 مع المخرجات ومعايير القبول لكل مرحلة |
| [`docs/90-Reference/Licensing-and-Compliance-ar.md`](docs/90-Reference/Licensing-and-Compliance-ar.md) | **وثيقة الترخيص والامتثال** — قيود Cesium ion وGoogle 3D Tiles والأصول، مع مسارات بديلة |
| [`docs/90-Reference/Historical-Battles-Catalog-ar.md`](docs/90-Reference/Historical-Battles-Catalog-ar.md) | كتالوج 15 سيناريو (12 تاريخيًا + 3 ساحات يمنية حديثة) بإحداثياتها وخططها وتصنيفها |
| [`docs/90-Reference/AAR-Template-ar.md`](docs/90-Reference/AAR-Template-ar.md) | قالب مراجعة ما بعد المعركة (After Action Review) |
| [`docs/90-Reference/Decision-Log-ar.md`](docs/90-Reference/Decision-Log-ar.md) | **سجل القرارات المعمارية (ADR-001…032)** — قراراتك الثلاثة + قرارات المراحل 1–5 |
| [`docs/20-Phases/Phase-1-Setup-Guide-ar.md`](docs/20-Phases/Phase-1-Setup-Guide-ar.md) | **دليل إعداد المرحلة 1** — فتح المشروع، توليد الساحات، DEM، URP، اختبار القبول |
| [`docs/20-Phases/Phase-1-Report-ar.md`](docs/20-Phases/Phase-1-Report-ar.md) | تقرير إنجاز المرحلة 1 — الملفات، القرارات، معايير القبول |
| [`docs/20-Phases/Phase-2-Setup-Guide-ar.md`](docs/20-Phases/Phase-2-Setup-Guide-ar.md) | **دليل إعداد المرحلة 2** — طبقة الدومين، توليد الأسلحة والقوالب والسيناريوهات، 142 اختبارًا، معايير القبول |
| [`docs/20-Phases/Phase-2-Report-ar.md`](docs/20-Phases/Phase-2-Report-ar.md) | تقرير إنجاز المرحلة 2 — العيوب المكتشفة والمصلحة، حدود المرحلة، التحقق |
| [`docs/20-Phases/Phase-3-Setup-Guide-ar.md`](docs/20-Phases/Phase-3-Setup-Guide-ar.md) | **دليل إعداد المرحلة 3** — بناء مشهد الإعداد، الخطوات السبع، 117 اختبارًا جديدًا، معايير القبول، الأخطاء وحلولها |
| [`docs/20-Phases/Phase-3-Report-ar.md`](docs/20-Phases/Phase-3-Report-ar.md) | تقرير إنجاز المرحلة 3 — المعمارية، قرارات التصميم، 10 عيوب مكتشفة ومصلحة، حدود التحقق، اقتراحات |
| [`docs/20-Phases/Phase-4-Setup-Guide-ar.md`](docs/20-Phases/Phase-4-Setup-Guide-ar.md) | **دليل إعداد المرحلة 4** — بناء مشهد المعركة، أدوات التحكم، التشكيلات، معايير القبول الأربعة، أرقام التوازن |
| [`docs/20-Phases/Phase-4-Report-ar.md`](docs/20-Phases/Phase-4-Report-ar.md) | تقرير إنجاز المرحلة 4 — قرارات الحركة/الملاحة، 10 عيوب مكتشفة ومصلحة، حدود التحقق |
| [`docs/20-Phases/Phase-5-Setup-Guide-ar.md`](docs/20-Phases/Phase-5-Setup-Guide-ar.md) | **دليل إعداد المرحلة 5** — الأنظمة الستة، تشغيل القتال، 198 اختبارًا جديدًا، معايير القبول الخمسة |
| [`docs/20-Phases/Phase-5-Report-ar.md`](docs/20-Phases/Phase-5-Report-ar.md) | تقرير إنجاز المرحلة 5 — 4 أعطال مكتشفة ومصلحة (قتل جماعي، ضربة أولى، تثبيت يقتل، أثر صوتي ميت)، حدود التحقق |
| [`docs/20-Phases/Phase-5-Unity-Run-Guide-ar.md`](docs/20-Phases/Phase-5-Unity-Run-Guide-ar.md) | **دليل التشغيل على Unity خطوة بخطوة** — من الاستنساخ إلى معركة تعمل: أوامر القوائم، التحقق، 14 عطلًا وحلولها، قائمة تحقق نهائية |
| [`docs/20-Phases/Phase-6-Setup-Guide-ar.md`](docs/20-Phases/Phase-6-Setup-Guide-ar.md) | **إعداد المرحلة 6** — البنية التسعة ملفات، تشغيل اختبارات الذكاء، التحقق البصري، 10 أعراض وحلولها |
| [`docs/20-Phases/Phase-6-Report-ar.md`](docs/20-Phases/Phase-6-Report-ar.md) | **تقرير المرحلة 6** — 5 أعطال مكتشفة (بلاك بورد مشترك، التفاف معكوس، تقدّم نحو الأصل، ثابت مُهمَل، اختبار يقيس الخطأ)، معايير القبول، حدود التحقق |
| [`docs/20-Phases/Unity-Full-Run-Guide-ar.md`](docs/20-Phases/Unity-Full-Run-Guide-ar.md) | **دليل التشغيل الكامل على Unity — من الصفر إلى معركة بمستشار** ⭐ — 14 قسمًا: الاستنساخ، فتح المشروع، توليد كل البيانات عبر قوائم `MaN`، المعالج، المعركة، AI، المستشار، الاختبارات، البناء، 14 مشكلة وحلولها |
| [`docs/20-Phases/Phase-7-Setup-Guide-ar.md`](docs/20-Phases/Phase-7-Setup-Guide-ar.md) | **إعداد المرحلة 7** — بنية المستشار، الكواشف الخمسة، تشغيل الاختبارات و 6 سكربتات تحقق، الاستخدام في المشهد، 7 أعراض وحلولها، كيف يُضاف Online لاحقًا |
| [`docs/20-Phases/Phase-7-Report-ar.md`](docs/20-Phases/Phase-7-Report-ar.md) | **تقرير المرحلة 7** — 3 عيوب حقيقية اكتشفها التحقق (JSON متسامح، خرق العقود، ترتيب ثغرات)، إثبات «قابلة للتطوير»، 903 تحقق رقمي |
| [`docs/20-Phases/Headless-Smoke-Tests-Report-ar.md`](docs/20-Phases/Headless-Smoke-Tests-Report-ar.md) | **تشغيل `HeadlessSmokeTests`** — 8/8 منطقيًا بعد إصلاح عطل في الاختبار 3 (محاكاة فارغة تُعلن تعادلًا فلا زمن يُقاس)، تصريح صريح بأن C# لم يُجمَّع |
| [`docs/20-Phases/Implementation-Report-ar.md`](docs/20-Phases/Implementation-Report-ar.md) | **تقرير تنفيذ المقترحات** ⭐ — 4 بنود نُفِّذت كاملة (ضباب الحرب، ربط الطقس، الدعم الناري، تصحيح المعايرة)، 5 لم تُنفَّذ أو جزئية بأسبابها، 18 اختبارًا جديدًا (882 إجمالًا)، 7 أعطال حقيقية اكتُشفت أثناء التنفيذ وأُصلحت |
| [`docs/20-Phases/Feature-Proposals-ar.md`](docs/20-Phases/Feature-Proposals-ar.md) | **مقترحات تطوير اللعبة** ⭐ — 14 ثغرة مؤكَّدة بالكود (`FogOfWarGrid` كامل وغير موصول، `ExplosionSystem` و`CallSupport` ميتان، صفر صوت/أصول، اللاعب يملك أمرًا واحدًا)، 5 مسارات (عصرية/سلاسة/متعة/واقعية/معاصرة)، ترتيب بالأثر÷الجهد، خارطة 8 أسابيع |
| [`docs/20-Phases/تشغيل-على-VSCode-و-Unity-ar.md`](docs/20-Phases/تشغيل-على-VSCode-و-Unity-ar.md) | **دليل التشغيل على VS Code وUnity** ⭐ — فكّ الأرشيف، أول فتح، ربط VS Code (C# Dev Kit + Unity)، تشغيل 864 EditMode و5 PlayMode، سلسلة أوامر `MaN` الكاملة، 10 مشاكل وحلولها، قائمة تحقق |
| [`dist/`](dist/) | **أرشيفات جاهزة للتحميل** — `MaaretAlNar-1.0-lite.zip` (760 KB، بلا Cesium) و`MaaretAlNar-1.0-full.zip` (761 KB)، كلاهما بمحتوى واحد: مشروع Unity + الوثائق + أدوات التحقق |
| [`tools/verify/`](tools/verify/) | سكربتات التحقق العددي — ترجمة بايثون لمنطق المرحلة 7 + مطابقة `jsonschema` الحقيقي + محرّك `headless_smoke_engine.py` (8 اختبارات دخان) |
| [`assets/schemas/`](assets/schemas/) | مخططات JSON (Draft-07) لبيانات العرض، الحفظ، تلخيص LLM، رد LLM، سجل إعادة التشغيل |

---

## 🚀 البدء السريع (5 دقائق)

1. **اقرأ أولاً:** `docs/90-Reference/Licensing-and-Compliance-ar.md` — لأن قيود Google 3D Tiles تؤثر مباشرة على المرحلة 1.
2. **افتح Unity Hub** → ثبّت **Unity 6.7 LTS (6000.7.x)** بموديول *Windows Build Support (IL2CPP)* و*Linux/Android حسب الهدف*.
3. **افتح مشروع المرحلة 1 مباشرة:** `unity/MaaretAlNar/` (ليس إنشاءً جديدًا — المشروع جاهز).
4. **Scoped Registry** موجود مسبقًا في `manifest.json` (`https://unity.pkg.cesium.com`).
5. **بعد فتح المشروع:** من قائمة Unity نفّذ:
   - `MaN → Phase 1 → Create Yemen Map Assets`
   - `MaN → Phase 1 → Generate Procedural DEMs (dev only)` (أو استورد SRTM/Copernicus)
   - `MaN → Phase 1 → Build Map Preview Scene`  ← (كانت «Build Battle Scene»؛ أُعيدت تسميتها في المرحلة 4)
   - اضغط **Play**.
6. **المرحلة 2** — نفّذ بالترتيب (بعد اختفاء أخطاء الترجمة):
   - `MaN → Phase 2 → Create Weapon Database`
   - `MaN → Phase 2 → Create Unit Templates`
   - `MaN → Phase 2 → Create Domain Assets`
   - `MaN → Phase 2 → Build Yemen Scenarios`
   - ثم `Window → General → Test Runner → EditMode → Run All`.
7. **المرحلة 3** — بعد نجاح اختبارات المرحلة 2:
   - `MaN → Phase 3 → Build Setup Scene`
   - اضغط **Play** → تظهر شاشة الإعداد (اختر ساحة، ولّد الجيشين، بدّل الاستراتيجية والطقس، ثم «بدء المعركة»).
   - بديل بلا Play: `MaN → Phase 3 → Setup Validator` (يعمل Headless ويطبع تقريرًا).
8. **المرحلة 4** — بعد المرحلة 3:
   - `MaN → Phase 4 → Build Battle Scene`
   - من شاشة الإعداد: اختر ساحة → ولّد الجيشين → **⚔ بدء المعركة**.
   - في المعركة: **Tab** لتبديل الكاميرا، **M** لأمر حركة، **1-4** لتسريع الزمن.
   - **القتال يعمل تلقائيًا** — HUD يعرض القوة والخسائر والمعنويات. لا حاجة لأي أداة إضافية.
   - إن أردت أرقام الأسلحة الحقيقية: نفّذ `MaN → Phase 2 → Create Weapon Database` أولًا.
9. **الأدلة الكاملة:** [`Phase-1-Setup-Guide-ar.md`](docs/20-Phases/Phase-1-Setup-Guide-ar.md) ← [`Phase-2-Setup-Guide-ar.md`](docs/20-Phases/Phase-2-Setup-Guide-ar.md) ← [`Phase-3-Setup-Guide-ar.md`](docs/20-Phases/Phase-3-Setup-Guide-ar.md) ← [`Phase-4-Setup-Guide-ar.md`](docs/20-Phases/Phase-4-Setup-Guide-ar.md) ← [`Phase-5-Setup-Guide-ar.md`](docs/20-Phases/Phase-5-Setup-Guide-ar.md) ← [`Phase-6-Setup-Guide-ar.md`](docs/20-Phases/Phase-6-Setup-Guide-ar.md).
   - **للتشغيل الفعلي على Unity:** [`Phase-5-Unity-Run-Guide-ar.md`](docs/20-Phases/Phase-5-Unity-Run-Guide-ar.md) — دليل مفصّل من الاستنساخ إلى المعركة.

---

## 🧭 خارطة الطريق (10 مراحل)

| # | المرحلة | المخرجات الرئيسية |
|---|---|---|
| 0 | **GDD + البنية** | ✅ هذه الحزمة |
| 1 | إعداد المشروع + الخريطة الحقيقية | ✅ مشروع Unity 6.7، GeoMath، DEM، Terrain، 3 ساحات يمنية، أدوات، 33 اختبارًا |
| 2 | نموذج البيانات الهرمي + الأسلحة | ✅ طبقة دومين نقية، شجرة جيش 6 مستويات، 18 سلاحًا، 10 قوالب، ميزانية/توازن، مُولِّد حتمي، رمز NATO، 3 سيناريوهات، 142 اختبارًا |
| 3 | شاشة الإعداد | ✅ Setup Wizard بـ UI Toolkit (6 خطوات + مراجعة)، ميزانية النقاط، الاستراتيجيات الثماني مع عقائدها، الطقس/الوقت مع 5 تأثيرات محسوبة، مناطق الانتشار وخطوط التقدم والأهداف، 117 اختبارًا |
| 4 | الحركة والملاحة والكاميرات | ✅ تكامل حركي حتمي (20Hz)، 5 تشكيلات، NavMesh وقت التشغيل، نشر من السيناريو، RTS + Third-Person بتبديل <100ms، 146 اختبارًا |
| 5 | محرك القتال | ✅ `MaN.Simulation` بلا UnityEngine، LoS DDA، بالستيات واختراق، انفجارات، خسائر متراكمة، معنويات/تماسك، إمداد بالعقد، إخلاء طبي، C2، ضباب حرب، تجميع تشكيلات، 198 اختبارًا |
| 6 | الذكاء الاصطناعي | Behavior Trees + Utility AI للوحدات، قائد عام يتكيف |
| 7 | مستشار LLM | Prompt/Schema، عميل API قابل للتبديل، وضع Offline، واجهة التوصيات |
| 8 | الواجهة والصوت والمؤثرات | UI Toolkit، HUD، صوت 3D، دورة ليل/نهار |
| 9 | الأداء + AAR/Replay | Profiling، Streaming، إعادة تشغيل، تقرير ما بعد المعركة |
| 10 | البناء والتوثيق | Build Pipeline، دليل المستخدم، حزمة الإصدار |

---

## ⚠️ تنبيه قانوني مختصر (التفاصيل في وثيقة الامتثال)

- **Cesium for Unity** — مفتوح المصدر بترخيص **Apache-2.0** ✅ مجاني للاستخدام التجاري وغير التجاري.
- **Cesium ion (الخدمة السحابية)** — **خطة Community مجانية للاستخدام غير التجاري فقط** (مشاريع فردية شخصية/تقييم/تعليم غير ممول). أي استخدام تجاري أو حكومي يتطلب **خطة Commercial (149$/شهر)**. ✅ بديلنا: **Self-Hosted / Terrain محلي مفتوح المصدر**.
- **Google Photorealistic 3D Tiles** — يخضع لشروط Google Maps Platform. **حسابات الفوترة داخل EEA (مثل هولندا) لا تحصل على 3D Tiles للمشاريع الجديدة بعد 8 يوليو 2025**. لذلك **لا نعتمد عليها في المسار الافتراضي**؛ المسار الافتراضي في المرحلة 1 هو **خرائط مفتوحة (OSM/MapTiler) + تضاريس DEM مفتوحة + توليد إجرائي**، مع دعم Cesium/Google كخيار اختياري.
- **الأصول الفنية** — سنستخدم أصولًا مجانية/مرخصة فقط (Kenney، Quaternius، Mixamo، Freesound، إلخ) مع ملف `THIRD_PARTY_NOTICES.md` يوثّق كل أصل.

---

## 🗂️ هيكل المستودع (الحالي)

```
/
├── README.md
├── docs/
│   ├── 00-GDD/Maaret-AlNar-GDD-v1.0-ar.md
│   ├── 10-Architecture/Technical-Architecture-v1.0-ar.md
│   ├── 20-Phases/Phase-0-Plan-ar.md
│   ├── 90-Reference/
│   │   ├── Licensing-and-Compliance-ar.md
│   │   ├── Historical-Battles-Catalog-ar.md
│   │   └── AAR-Template-ar.md
│   └── 99-Production/phase0/MOVED.md
├── assets/
│   └── schemas/ (5 JSON schemas)
├── scripts/
│   └── assemble_gdd.py
└── unity/MaaretAlNar/              ← مشروع Unity 6.7 LTS
    ├── Packages/manifest.json      (29 حزمة)
    ├── ProjectSettings/ (15 ملفًا)
    └── Assets/
        ├── Code/
        │   ├── Foundation/ Central utilities (Guard, GeoMath, GeoConstants)
        │   ├── Map/        MapAnchor, MapOrigin, DEM, Terrain, Runtime bootstrap
        │   ├── Domain/     Army tree, templates, weapons, budget, generator
        │   ├── Setup/      SetupState, services, UI Toolkit wizard (المرحلة 3)
        │   ├── Gameplay/   Movement, Formations, Deployment, Navigation,
        │   │               Camera rigs, Battle scene + CombatDirector (المرحلة 4–5)
        │   ├── Simulation/ Core, Vision, Combat, Logistics, Command,
        │   │               Battle — محرك القتال بلا UnityEngine (المرحلة 5)
        │   │               Advisor/ — المستشار: JSON، تحقق، كواشف (المرحلة 7)
        │   └── Editor/     Domain + Map + Setup tools (menus MaN → …)
        ├── UI/Setup/       SetupWizard.uxml + .uss
        ├── Ai/             الذكاء (BT + Utility + قائد + قرارات) — 2,648 سطر
        ├── Tests/          EditMode 864 + PlayMode 5
        └── StreamingAssets/Dem/
```

> توثيق المستودع يشمل المراحل 0–7. بيانات اللعبة (أصول الأسلحة/القوالب/الخرائط/السيناريوهات)
> لا تُخزَّن في Git — تُولَّد داخل المحرر عبر قوائم `MaN → Phase N`.
>
> **`MaN.Simulation` تجميعة معزولة:** تشير إلى `MaN.Foundation` و`MaN.Domain` فقط،
> ولا تعرف `UnityEngine` إطلاقًا. هذا ما يجعل 198 اختبار قتال تعمل بلا مشهد،
> ويجعل نقلها إلى Burst/Jobs في المرحلة 9 نسخًا حرفيًا لا إعادة تصميم.

---

## 🧑‍✈️ قرارات المستخدم (2026-12-13) — الأسئلة الثلاثة

| # | السؤال | القرار |
|---|---|---|
| 1 | الهدف الإنتاجي | **بحث/تدريب داخلي، غير تجاري** → Cesium ion Community مسموح، وGoogle 3D Tiles عبر Cesium ion (1,000 root/شهر) مع الإسناد. التفاصيل في **ADR-004** |
| 2 | الساحة الافتراضية | **اليمن — الحرب الحديثة** → 3 مناطق: الحديدة (ساحلي)، تعز (جبلي)، مأرب (صحراوي). الافتراضي للمرحلة 1: الحديدة 8×8 كم. **ADR-006 معتمد** |
| 3 | اللعب الجماعي | **مؤجل مع تخطيط معماري** → فصل Command/State، أوامر قابلة للإرسال، بدون Netcode حتى المرحلة 9+. **ADR-005** |

📄 السجل الكامل: [`docs/90-Reference/Decision-Log-ar.md`](docs/90-Reference/Decision-Log-ar.md)

---

## 📜 الترخيص

- **الكود والوثائق في هذا المستودع:** © 2026 hudhaifa1994 — مخصص للاستخدام الشخصي/التعليمي ما لم يُتفق على غير ذلك.
- **المكتبات والأصول الخارجية:** تخضع لتراخيصها الخاصة (انظر `docs/90-Reference/Licensing-and-Compliance-ar.md` و`THIRD_PARTY_NOTICES.md`).

---

<div dir="rtl">

**التالي:** افتح المشروع، شغّل **بوابة الدخان** (`HeadlessSmoke` — 8 حالات، أقل من ثانية، بلا أصول)، ثم نفّذ أدوات المراحل 1–4، ثم الاختبارات كاملة (753 EditMode + 5 PlayMode)، وأخيرًا اكتب **«ابدأ المرحلة 7»**.

</div>
