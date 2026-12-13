# 🎖️ معركة النار — Ma'rakat Al-Nār

**لعبة محاكاة معارك عسكرية تكتيكية ثلاثية الأبعاد** | 3D Tactical Military Battle Simulator
**الإصدار:** 0.1.0-phase0 (وثائق التصميم) · **المحرك:** Unity 6.7 LTS (6000.7.x) · **المحرك البديل المدعوم:** Unity 6.3 LTS (6000.3.x)

---

> **حالة المشروع:** المرحلة 0 مكتملة — وثيقة التصميم (GDD)، البنية المعمارية، مخطط المجلدات، الحزم، ميزانية الأداء، رخصة البيانات والامتثال.
> **المرحلة التالية:** المرحلة 1 (إعداد المشروع واستيراد Cesium + خريطة حقيقية). **بانتظار تأكيدك للانتقال.**

---

## 📦 محتويات حزمة المرحلة 0

| الملف | المحتوى |
|---|---|
| [`docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md`](docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md) | وثيقة تصميم اللعبة الكاملة (الرؤية، الحلقات، الأنظمة، الوحدات، البيانات، القوانين الفيزيائية، AI، LLM، UI، الصوت، AAR) |
| [`docs/10-Architecture/Technical-Architecture-v1.0-ar.md`](docs/10-Architecture/Technical-Architecture-v1.0-ar.md) | البنية المعمارية التقنية، مخطط المجلدات، مخططات النظام، جداول البيانات الرئيسية، حزم UPM، ميزانية الأداء، خطة المخاطر |
| [`docs/20-Phases/Phase-0-Plan-ar.md`](docs/20-Phases/Phase-0-Plan-ar.md) | خطة المرحلة 0 + مخطط المراحل 0–10 مع المخرجات ومعايير القبول لكل مرحلة |
| [`docs/90-Reference/Licensing-and-Compliance-ar.md`](docs/90-Reference/Licensing-and-Compliance-ar.md) | **وثيقة الترخيص والامتثال** — قيود Cesium ion وGoogle 3D Tiles والأصول، مع مسارات بديلة |
| [`docs/90-Reference/Historical-Battles-Catalog-ar.md`](docs/90-Reference/Historical-Battles-Catalog-ar.md) | كتالوج 15 سيناريو (12 تاريخيًا + 3 ساحات يمنية حديثة) بإحداثياتها وخططها وتصنيفها |
| [`docs/90-Reference/AAR-Template-ar.md`](docs/90-Reference/AAR-Template-ar.md) | قالب مراجعة ما بعد المعركة (After Action Review) |
| [`docs/90-Reference/Decision-Log-ar.md`](docs/90-Reference/Decision-Log-ar.md) | **سجل القرارات المعمارية (ADR-001…010)** — قراراتك الثلاثة موثّقة هنا |
| [`assets/schemas/`](assets/schemas/) | مخططات JSON (Draft-07) لبيانات العرض، الحفظ، تلخيص LLM، رد LLM، سجل إعادة التشغيل |

---

## 🚀 البدء السريع (5 دقائق)

1. **اقرأ أولاً:** `docs/90-Reference/Licensing-and-Compliance-ar.md` — لأن قيود Google 3D Tiles تؤثر مباشرة على المرحلة 1.
2. **افتح Unity Hub** → ثبّت **Unity 6.7 LTS (6000.7.x)** بموديول *Windows Build Support (IL2CPP)* و*Linux/Android حسب الهدف*.
3. **أنشئ مشروعًا** بقالب **Universal 3D (URP)** باسم `MaaretAlNar`.
4. **أضف الـ Scoped Registry** (Project Settings → Package Manager):
   - الاسم: `Cesium` · الرابط: `https://unity.pkg.cesium.com` · النطاق: `com.cesium.unity`
5. **انسخ `Packages/manifest.json`** من القسم 7 في وثيقة البنية إلى مشروعك (أو أضف الحزم يدويًا بالترتيب).
6. **تحقق من الأداء:** فعّل **Entities 1.5 + Burst** أولًا قبل أي كود ECS — ستحتاجها في المرحلة 4/5.
7. **في المرحلة 1** سنضيف `CesiumGeoreference` + `Cesium3DTileset` ونضع أصل الإحداثيات على **الحديدة، اليمن (14.7950°N, 42.9530°E)** — ساحة الحرب الحديثة (اليمن)، وبديلًا **تعز (جبلي)** و**مأرب (صحراوي)**.

---

## 🧭 خارطة الطريق (10 مراحل)

| # | المرحلة | المخرجات الرئيسية |
|---|---|---|
| 0 | **GDD + البنية** | ✅ هذه الحزمة |
| 1 | إعداد المشروع + الخريطة الحقيقية | مشروع Unity يعمل، Cesium، Georeference، تحميل مربع 5×5 كم، تطبيع الإحداثيات |
| 2 | نموذج البيانات الهرمي + الأسلحة | ScriptableObjects، شجرة الجيش، تكوين الوحدات، فاليديتور، أدوات محرر |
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
└── assets/
    └── schemas/
        ├── scenario.schema.json
        ├── savegame.schema.json
        ├── llm-summary.schema.json
        ├── llm-response.schema.json
        └── replay.schema.json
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
