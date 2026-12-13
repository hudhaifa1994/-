# 🎖️ معركة النار — Ma'rakat Al-Nār

**لعبة محاكاة معارك عسكرية تكتيكية ثلاثية الأبعاد** | 3D Tactical Military Battle Simulator
**الإصدار:** 0.3.0-phase2 (نموذج البيانات الهرمي والأسلحة) · **المحرك:** Unity 6.7 LTS (6000.7.x) · **المحرك البديل المدعوم:** Unity 6.3 LTS (6000.3.x)

---

> **حالة المشروع:** **المرحلتان 1 و2 مكتملتان** — مشروع Unity 6.7 LTS + نظام خريطة كامل (GeoMath, MapAnchor, DEM, Terrain, Runtime) + **طبقة دومين كاملة** (شجرة جيش Army→Brigade→Battalion→Company→Platoon، 18 سلاحًا، 10 قوالب، ميزانية وتوازن، مُولِّد حتمي، رمز NATO) + 3 ساحات يمنية + 3 سيناريوهات + **175 حالة اختبار**.
> **المرحلة التالية:** المرحلة 3 (شاشة الإعداد، الميزانية، الاستراتيجيات، مناطق الانتشار). **بانتظار تأكيدك.**

---

## 📦 محتويات المشروع (المراحل 0 و1 و2)

| الملف | المحتوى |
|---|---|
| [`docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md`](docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md) | وثيقة تصميم اللعبة الكاملة (الرؤية، الحلقات، الأنظمة، الوحدات، البيانات، القوانين الفيزيائية، AI، LLM، UI، الصوت، AAR) |
| [`docs/10-Architecture/Technical-Architecture-v1.0-ar.md`](docs/10-Architecture/Technical-Architecture-v1.0-ar.md) | البنية المعمارية التقنية، مخطط المجلدات، مخططات النظام، جداول البيانات الرئيسية، حزم UPM، ميزانية الأداء، خطة المخاطر |
| [`docs/20-Phases/Phase-0-Plan-ar.md`](docs/20-Phases/Phase-0-Plan-ar.md) | خطة المرحلة 0 + مخطط المراحل 0–10 مع المخرجات ومعايير القبول لكل مرحلة |
| [`docs/90-Reference/Licensing-and-Compliance-ar.md`](docs/90-Reference/Licensing-and-Compliance-ar.md) | **وثيقة الترخيص والامتثال** — قيود Cesium ion وGoogle 3D Tiles والأصول، مع مسارات بديلة |
| [`docs/90-Reference/Historical-Battles-Catalog-ar.md`](docs/90-Reference/Historical-Battles-Catalog-ar.md) | كتالوج 15 سيناريو (12 تاريخيًا + 3 ساحات يمنية حديثة) بإحداثياتها وخططها وتصنيفها |
| [`docs/90-Reference/AAR-Template-ar.md`](docs/90-Reference/AAR-Template-ar.md) | قالب مراجعة ما بعد المعركة (After Action Review) |
| [`docs/90-Reference/Decision-Log-ar.md`](docs/90-Reference/Decision-Log-ar.md) | **سجل القرارات المعمارية (ADR-001…019)** — قراراتك الثلاثة + قرارات المرحلتين 1 و2 |
| [`docs/20-Phases/Phase-1-Setup-Guide-ar.md`](docs/20-Phases/Phase-1-Setup-Guide-ar.md) | **دليل إعداد المرحلة 1** — فتح المشروع، توليد الساحات، DEM، URP، اختبار القبول |
| [`docs/20-Phases/Phase-1-Report-ar.md`](docs/20-Phases/Phase-1-Report-ar.md) | تقرير إنجاز المرحلة 1 — الملفات، القرارات، معايير القبول |
| [`docs/20-Phases/Phase-2-Setup-Guide-ar.md`](docs/20-Phases/Phase-2-Setup-Guide-ar.md) | **دليل إعداد المرحلة 2** — طبقة الدومين، توليد الأسلحة والقوالب والسيناريوهات، 142 اختبارًا، معايير القبول |
| [`docs/20-Phases/Phase-2-Report-ar.md`](docs/20-Phases/Phase-2-Report-ar.md) | تقرير إنجاز المرحلة 2 — العيوب المكتشفة والمصلحة، حدود المرحلة، التحقق |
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
   - `MaN → Phase 1 → Build Battle Scene`
   - اضغط **Play**.
6. **المرحلة 2** — نفّذ بالترتيب (بعد اختفاء أخطاء الترجمة):
   - `MaN → Phase 2 → Create Weapon Database`
   - `MaN → Phase 2 → Create Unit Templates`
   - `MaN → Phase 2 → Create Domain Assets`
   - `MaN → Phase 2 → Build Yemen Scenarios`
   - ثم `Window → General → Test Runner → EditMode → Run All` (142 حالة).
7. **الأدلة الكاملة:** [`Phase-1-Setup-Guide-ar.md`](docs/20-Phases/Phase-1-Setup-Guide-ar.md) ثم [`Phase-2-Setup-Guide-ar.md`](docs/20-Phases/Phase-2-Setup-Guide-ar.md).

---

## 🧭 خارطة الطريق (10 مراحل)

| # | المرحلة | المخرجات الرئيسية |
|---|---|---|
| 0 | **GDD + البنية** | ✅ هذه الحزمة |
| 1 | إعداد المشروع + الخريطة الحقيقية | ✅ مشروع Unity 6.7، GeoMath، DEM، Terrain، 3 ساحات يمنية، أدوات، 33 اختبارًا |
| 2 | نموذج البيانات الهرمي + الأسلحة | ✅ طبقة دومين نقية، شجرة جيش 6 مستويات، 18 سلاحًا، 10 قوالب، ميزانية/توازن، مُولِّد حتمي، رمز NATO، 3 سيناريوهات، 142 اختبارًا |
| 3 | شاشة الإعداد | Setup Wizard (6 خطوات)، ميزانية النقاط، الاستراتيجيات، الطقس، مناطق الانتشار |
| 4 | الحركة والملاحة والكاميرات | RTS Camera، Third-Person، NavMesh Surface وقت التشغيل، تشكيلات الحركة |
| 5 | محرك القتال | بالستيات ECS، LoS/Cover، إصابات، معنويات، إمداد، ضباب الحرب |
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
└── unity/MaaretAlNar/              ← مشروع Unity 6.7 LTS (المرحلة 1)
    ├── Packages/manifest.json
    ├── ProjectSettings/ (15 ملفًا)
    └── Assets/
        ├── Code/ (Foundation, Map, Gameplay, Editor)
        ├── Tests/ (EditMode 31 + PlayMode 2)
        ├── StreamingAssets/Dem/
        └── _Project/Data/Map/ (Anchors, Definitions, Registry)
```

> ملاحظة: هذا المستودع يحتوي حاليًا على **وثائق المرحلة 0 + مخططات JSON** فقط. مشروع Unity نفسه (`unity/MaaretAlNar/`) سيُنشأ في المرحلة 1 وفق مخطط المجلدات في وثيقة البنية.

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

**التالي:** راجع الحزمة، أجب على الأسئلة الثلاثة (أو وافق على الافتراضات)، ثم اكتب **«ابدأ المرحلة 1»**.

</div>
