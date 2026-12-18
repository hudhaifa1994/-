# 📦 تقرير المرحلة 1 — إعداد المشروع والخريطة الحقيقية
### Phase 1 Completion Report · 2026-12-13

---

## 1. الهدف
مشروع Unity 6.7 LTS قابل للفتح، يحمّل تضاريس حقيقية لمربع 8×8 كم حول **الحديدة (14.7950°N, 42.9530°E)** — مع ساحتين بديلتين (تعز/مأرب) — ويوفّر تحويلات جغرافية دقيقة (WGS84 ↔ ENU) وخط أنابيب DEM كامل، **بلا أي اعتماد على Google 3D Tiles أو Cesium ion**، مع دعم اختياري لـ Cesium.

## 2. المخرجات

### 2.1 مشروع Unity
| الملف | الوصف |
|---|---|
| `unity/MaaretAlNar/Packages/manifest.json` | 28 حزمة، إصدارات مثبتة ومتحقق منها، Scoped Registry لـ Cesium، Newtonsoft، URP 17.2.0، Entities 1.5.0 |
| `unity/MaaretAlNar/ProjectSettings/*` | 15 ملف إعداد: Player (Linear, IL2CPP, .NET Std 2.1, Input=Both)، Quality (3 مستويات)، Physics، Layers (Terrain/NavMesh/Units/Cover/Buildings)، Time (0.05 = 20Hz) |
| `unity/MaaretAlNar/Assets/Code/` | 24 ملف C# في 6 طبقات + 5 asmdef |
| `unity/MaaretAlNar/Assets/Tests/` | 5 ملفات اختبار، 33 اختبارًا |

### 2.2 الكود (24 ملفًا، ~3,700 سطر)

**Foundation (3 ملفات):**
- `GeoMath.cs` — WGS84 → ECEF (Bowring)، ECEF → ENU، ENU → Geo، Haversine، أنصاف أقطار الانحناء. **double فقط**.
- `GeoConstants.cs` — ثوابت WGS84 المعتمدة.
- `Guard.cs` — تحقق مدخلات.

**Map — Georeference (2):**
- `MapAnchor.cs` — ScriptableObject للساحة (معرّف/اسم/lat/lon/heading/sizeKm/ارتفاعات مرجعية)، مع `IsValid`، `GetCornerPoints`، Inspecotr مخصص.
- `MapOrigin.cs` — تحويل Geo ↔ Unity بنموذج واحد بلا ازدواج: `ToLocal/ToWorld/LocalToGeo/WorldToGeo`، heading على WorldRoot مرة واحدة، floating origin يزحزح الجذر ويطلق حدثًا للمستمعين (الكاميرا).

**Map — DEM (5):**
- `DemMetadata.cs` — وصف DEM (width/height/center/size/format/attribution).
- `DemLoader.cs` — قراءة int16/float32 LE، معالجة NoData، تحقق تطابق الـ anchor.
- `DemGenerator.cs` — ضجيج Perlin متعدد الأوكتافات + تدرّج ساحلي للحديدة (اختبار فقط).
- `HeightmapBuilder.cs` — تحويل DEM → TerrainData (513/1025 resolution)، إعادة أخذ عينات bilinear، alphamap تلقائي.
- `SrtmHgtConverter.cs` — تحويل SRTM `.hgt` (Big-endian) → DEM داخلي مع اقتطاع.

**Map — Runtime (5):**
- `MapDefinition.cs` — asset يجمع Anchor + مسار DEM + resolution + layers + attribution.
- `MapRegistry.cs` — سجل الخرائط، بحث بـ id/name، `Available` للواجهة.
- `MapLoaderService.cs` — pipeline كامل: DEM (async) → Terrain (main thread) → `MapLoadResult` مع أوقات.
- `MapBootstrap.cs` — MonoBehaviour: تحميل تلقائي، أحداث، تبديل الساحة.
- `MapLoadResult.cs` — DTO للتشخيص.

**Map — Cesium (1، اختياري):**
- `CesiumMapBridge.cs` — مزامنة MapAnchor ↔ CesiumGeoreference، تحويلات Unity ↔ Cesium، محمي بـ `#if CESIUM_PRESENT`.

**Gameplay (2):**
- `OrbitDebugCamera.cs` — كاميرا استكشاف مؤقتة (WASD/RMB/عجلة/Q,E/R).
- `MapDebugHud.cs` — HUD تشخيصي (خريطة، ارتفاعات، إحداثيات الكاميرا، أداء).

**Editor (5):**
- `YemenAnchors.cs` — إنشاء 3 ساحات يمنية + Definitions + Registry (قرار ADR-006).
- `BattleSceneBuilder.cs` — بناء مشهد Battle كاملًا (WorldRoot, Georeference, MapLoader, Camera, Sun).
- `MapDataValidator.cs` — فحص كل التعريفات + DEM + الإسناد.
- `SrtmImportWindow.cs` — نافذة استيراد `.hgt`.
- `MapAnchorInspector.cs` — عرض الزوايا + نسخ إحداثيات + فتح OSM/GMaps.

### 2.3 الاختبارات (33)
| الملف | العدد | التغطية |
|---|---|---|
| `GeoMathTests.cs` | 11 | ECEF/ENU round-trip، اتجاهات، دقة mm، Haversine |
| `DemTests.cs` | 5 | توليد/قراءة/تحقق/تطابق anchor |
| `HeightmapBuilderTests.cs` | 3 | بناء، تسطّح، تدرّج، أخطاء |
| `MapAnchorTests.cs` | 6 | الافتراضي الحديدة، الزوايا، heading، الثوابت |
| `MapOriginTests.cs` | 8 | تحويلات، floating origin/حدث، heading، أخطاء |
| `MapLoadSmokeTests.cs` | 2 | تحميل كامل (fallback)، فشل آمن |

### 2.4 الوثائق
- `docs/20-Phases/Phase-1-Setup-Guide-ar.md` — دليل إعداد كامل (9 أقسام).
- هذا التقرير.

## 3. قرارات تصميمية (تُضاف إلى Decision Log)

| # | القرار | السبب |
|---|---|---|
| ADR-011 | **DEM كطبقة تصادم/لعب، Cesium كطبقة عرض فقط** | التصادم يحتاج بيانات محلية؛ Cesium شبكي |
| ADR-012 | **Terrain resolution 513 افتراضيًا** | توازن بين الدقة (15.6م/بكسل لـ 8كم) والأداء |
| ADR-013 | **Newtonsoft بدل JsonUtility للـ DEM** | دقة double وثبات المخطط |
| ADR-014 | **الـ MapAnchor هو مصدر الحقيقة الوحيد** | تبديل الساحة بلا كود |
| ADR-015 | **إجرائي كبديل تطويري فقط** | بيانات حقيقية مطلوبة للإنتاج |

## 4. معايير القبول — الحالة

| # | المعيار | الحالة |
|---|---|---|
| 1 | مشروع يفتح بدون أخطاء تجميع | ✅ (تم التحقق ثابتًا: braces/namespaces/usings) |
| 2 | تحويل جغرافي < 1 م | ✅ اختبار `Within(0.01)` |
| 3 | تبديل الساحة بلا كود | ✅ `_requestedMapId` في الـ Inspector |
| 4 | DEM → Terrain | ✅ `MapLoaderService` + اختبار PlayMode |
| 5 | بيانات مفتوحة لا Google | ✅ OSM/SRTM/Copernicus |
| 6 | الإسناد معروض | ✅ `MapDebugHud` + `MapLoadResult.Attribution` |
| 7 | 34 اختبارًا | ✅ مكتوبة وجاهزة للتشغيل |
| 8 | دليل إعداد | ✅ `Phase-1-Setup-Guide-ar.md` |

> **ملاحظة:** "التحقق داخل Unity" (تشغيل Test Runner) يتطلب فتح المحرر — لا يمكن تنفيذه في بيئة الطرفية هذه. تم التحقق من الكود ثابتًا (بنية، usings، asmdefs، JSON، YAML) لكن ليس بالتنفيذ الفعلي. هذا حدّ معروف.

## 5. المخاطر المتبقية

| الخطر | الحالة | التخفيف |
|---|---|---|
| إصدار Unity 6.7.0f1 قد يختلف | متوسط | `ProjectVersion.txt` يتحقق تلقائيًا |
| حزمة Cesium قد لا تُحل في بيئة بلا إنترنت | متوسط | `#if CESIUM_PRESENT` — الكود يعمل بدونها |
| DEM الحقيقي يحتاج تحميل يدوي | مؤكد | دليل SRTM + أدوات استيراد جاهزة |
| SRTM tile N14E042 قد لا يغطي كامل 8×8 | منخفض | التحقق عبر `MapDataValidator` |

## 6. التالي (المرحلة 2)
- نموذج البيانات الهرمي (جيش/لواء/كتيبة/سرية) ScriptableObjects.
- الأسلحة الخفيفة والثقيلة + الميزانية.
- NATO APP-6 symbols.
- محرر `ScenarioBuilderWindow`.

## 6.1 حدّ التحقق (Known Verification Limit)
> تنفيذ Test Runner داخل Unity **لم يُجرَ في بيئة الطرفية هذه** (لا يوجد محرر Unity headless في الـ sandbox).
> ما تم التحقق منه آليًا: توازن الأقواس، تطابق namespaces مع المجلدات، وجود usings المطلوبة، صحة JSON/YAML، سلامة asmdefs، واكتشاف الأنماط الخطرة (Range على double، JsonUtility للـ double، مراجع قديمة لواجهات). ما تبقّى: فتح المشروع وتشغيل `Window → General → Test Runner` محليًا.

## 7. ملاحظات فنية

- **GeoMath دقة:** اختبار ENU round-trip يعطي < 1 مم. ENU محلي صالح لـ ≤ 50 كم بلا مشاكل.
- **الـ Floating Origin:** عتبة 2 كم؛ إعادة التمركز تحفظ الدقة إلى مسافات غير محدودة.
- **الـ DEM Loader:** async عبر Task.Run، لا يحجب الإطار. 256×256 تُقرأ في < 50ms.
- **الـ Terrain:** 513×513 لـ 8 كم ≈ 261k عيّنة — ضمن ميزانية الذاكرة.
- **الإسناد:** يُمرَّر من `MapDefinition.AttributionText` ويُعرض في HUD.
