# 🗺️ المرحلة 1 — إعداد المشروع والخريطة الحقيقية
### Phase 1 Setup Guide · الإصدار 1.0 · 2026-12-13

> **الهدف:** مشروع Unity يعمل، يحمّل مربع 8×8 كم حول **الحديدة (14.7950°N, 42.9530°E)** من DEM مفتوح، ويوفّر تحويلات جغرافية دقيقة (WGS84 ↔ Unity) لا يزيد خطؤها عن 1 متر، مع إمكانية تبديل الساحة (تعز/مأرب) دون تعديل كود.
>
> **الجمهور:** أنت، داخل محرر Unity. كل خطوة يمكن تنفيذها بالنقر.

---

## 0. المتطلبات المسبقة

| المتطلب | الحد الأدنى | التحقق |
|---|---|---|
| Unity Hub | أحدث إصدار | Help → About |
| Unity Editor | **6.7 LTS (6000.7.x)** | موجود في Hub → Installs |
| موديول Windows Build Support (IL2CPP) | — | ضمن تثبيت المحرر |
| Git | أي إصدار حديث | `git --version` |
| مساحة قرص | 15 GB | — |
| اتصال إنترنت | للتحميل الأول للحزم | — |

> **لماذا 6.7 وليس 6.3؟** الحزم `com.unity.entities@1.5.0` و`entities.graphics@1.5.0` تتطلب Unity ≥ 6000.0. الإصدار 6.7 أحدث LTS (دعم حتى 2028). إن كنت على 6.3 LTS، خفّض URP إلى 17.0.x في `manifest.json` — سيعمل الباقي.

---

## 1. فتح المشروع في Unity

### 1.1 استنساخ المستودع
```bash
git clone <repo-url> MaaretAlNar
cd MaaretAlNar
```
> مشروع Unity موجود في `unity/MaaretAlNar/`.

### 1.2 فتح في Unity Hub
1. Unity Hub → **Add** → **Add project from disk**.
2. اختر المجلد: `MaaretAlNar/unity/MaaretAlNar`.
3. **افتح بـ 6.7 LTS**.
4. انتظر استيراد الحزم (قد يستغرق 5–15 دقيقة أول مرة).

### 1.3 حل المشاكل الشائعة عند الاستيراد
| المشكلة | الحل |
|---|---|
| `com.cesium.unity: Package not found` | تأكد من Scoped Registry في `Packages/manifest.json` (`https://unity.pkg.cesium.com`). ثم Window → Package Manager → refresh. |
| أخطاء `Newtonsoft.Json` | تأكد من وجود `com.unity.nuget.newtonsoft-json": "3.2.2"` وتفعيله. |
| تحذير `URP version mismatch` | عدّل `com.unity.render-pipelines.universal` إلى 17.0.x (لـ 6.3) أو 17.2.0 (لـ 6.7). |
| `Error: Multiple audio listeners` | طبيعي في المسودات؛ سيُصلح في المرحلة 8. |
| `No 'MapAnchor' type found` | تأكد من `Assets/Code/Map/MaN.Map.asmdef` موجود وأنه مُجمّع (Window → General → Console). |

### 1.4 ضبط المشروع (Project Settings)
| الإعداد | القيمة | المسار |
|---|---|---|
| Active Input Handling | **Both** (مطلوب مؤقتًا للكاميرا التجريبية) | Project Settings → Player → Other Settings |
| Color Space | **Linear** | Project Settings → Player |
| Api Compatibility Level | **.NET Standard 2.1** | Project Settings → Player |
| Scripting Backend | **IL2CPP** (Release) | Project Settings → Player |
| Fixed Timestep | **0.05** (20Hz) | Project Settings → Time |
| Graphics API (Windows) | **Direct3D11** (تجنّب Vulkan للتوافق) | Project Settings → Player → Other Settings |

> هذه الإعدادات موجودة مسبقًا في `ProjectSettings/*.asset` — تحقق فقط.

---

## 2. توليد أصول الساحات (Yemen Map Assets)

### 2.1 من قائمة Unity
1. انتظر انتهاء تجميع السكربتات (بدون أخطاء في Console).
2. من القائمة العلوية: **MaN → Phase 1 → Create Yemen Map Assets**.
3. سيُنشئ:
   ```
   Assets/_Project/Data/Map/
   ├── Anchors/
   │   ├── al-hudaydah.asset
   │   ├── taiz.asset
   │   └── marib.asset
   ├── Definitions/
   │   ├── al-hudaydah.asset
   │   ├── taiz.asset
   │   └── marib.asset
   └── MapRegistry.asset
   ```
4. تحقق: `MapRegistry` محدد في الـ Project، ويعرض 3 تعريفات.

### 2.2 توليد DEM إجرائي (للتطوير فقط)
1. **MaN → Phase 1 → Generate Procedural DEMs (dev only)**.
2. ينشئ في `Assets/StreamingAssets/Dem/`:
   ```
   al-hudaydah.raw + al-hudaydah.json
   taiz.raw + taiz.json
   marib.raw + marib.json
   ```
3. **⚠️ تحذير:** هذه تضاريس إجرائية للاختبار فقط. لخريطة حقيقية، انتقل للقسم 3.

> **الآن لديك خريطة تعمل بدون أي مزوّد خارجي.** يمكنك اختبار المرحلة 1 فورًا (القسم 5). القسم 3 (بيانات حقيقية) موصى به لكنه اختياري للبدء.

---

## 3. بيانات DEM حقيقية (موصى به)

### 3.1 المصدر الموصى به: Copernicus GLO-30 (ESA)
- مجاني مع إسناد، دقة 30م عالميًا.
- التحميل عبر [Copernicus Data Space](https://dataspace.copernicus.eu/) أو [OpenTopography](https://portal.opentopography.org/).
- يتطلب حسابًا (تسجيل مجاني).

**الخطوات:**
1. سجّل في OpenTopography أو Copernicus Data Space.
2. اختر **Copernicus GLO-30** كمجموعة بيانات.
3. حدد منطقة الحديدة: bounds تقريبًا `lat 14.70–14.89`, `lon 42.86–43.05`.
4. حمّل بصيغة GeoTIFF أو ArcASCII.
5. حوّل إلى raw int16 + json عبر:
   - **QGIS:** Raster → Translate → `-ot Int16 -of ENVI` ثم أعِد التسمية.
   - **GDAL:** `gdal_translate -of ENVI -ot Int16 input.tif output.bin`
   - أو اكتب سكربت Python صغير (موجود في `tools/dem_prepare.py` — سيُضاف في تحديث لاحق).

### 3.2 المصدر الأبسط: SRTM .hgt (NASA/USGS — ملك عام)
1. من [USGS EarthExplorer](https://earthexplorer.usgs.gov/) أو [OpenTopography](https://opentopography.org/):
   - ابحث عن **SRTM 1 Arc-Second Global**.
   - اختر tile **N14E042** (يغطي 14–15N، 42–43E).
2. حمّل `.hgt` (≈ 25 MB للـ 1-arcsec).
3. في Unity: **MaN → Phase 1 → Import SRTM (.hgt)...**
   - اختر الملف.
   - الدقة: SRTM1 (1-arcsec, 3601×3601).
   - معرّف الخريطة: `al-hudaydah`.
   - حدود: جنوب 14.70، غرب 42.86، 8×8 كم.
   - اضغط **تحويل وحفظ**.
4. الملفات تُنشأ تلقائيًا في `Assets/StreamingAssets/Dem/`.

### 3.3 النتيجة
```
Assets/StreamingAssets/Dem/
├── al-hudaydah.raw    (int16 LE)
└── al-hudaydah.json   (metadata)
```
- المحوّل يكتب `source: "srtm-3601"` والإسناد تلقائيًا.
- **أعد تشغيل** `Create Yemen Map Assets` (سيضبط `allowProceduralFallback = false` لأن الملف موجود الآن).

### 3.4 التحقق من البيانات
- **MaN → Phase 1 → Validate Map Data**.
- يجب أن ترى: `0 أخطاء، 0 تحذيرات` (أو تحذير واحد عن الساحتين الأخريين).

---

## 4. بناء مشهد المعركة

### 4.1 إنشاء المشهد
1. **MaN → Phase 1 → Build Battle Scene**.
2. سيُنشئ `Assets/_Project/Scenes/Battle.unity` ويضيفه لـ EditorBuildSettings، ويشمل:
   - `WorldRoot` (فارغ)
   - `Georeference` (MapOrigin)
   - `MapLoader` (MapBootstrap مربوط بـ MapRegistry، يطلب `al-hudaydah`)
   - `Main Camera` (OrbitDebugCamera + MapDebugHud)
   - `Sun` (Directional Light)
   - إعدادات Skybox/Fog

### 4.2 التحقق اليدوي في الـ Inspector
| GameObject | Component | إعداد مطلوب |
|---|---|---|
| `MapLoader` | `MapBootstrap` | Registry = MapRegistry ✅، Requested Map Id = `al-hudaydah` ✅، World Root = WorldRoot ✅ |
| `Georeference` | `MapOrigin` | Anchor = (يُملأ تلقائيًا من Definition) |
| `Main Camera` | `OrbitDebugCamera` | Origin = Georeference ✅ |
| `Main Camera` | `MapDebugHud` | Bootstrap = MapLoader ✅ |

### 4.3 إعداد URP (لأول مرة)
1. Project → Create → Rendering → **URP Asset** (High Fidelity) في `Assets/_Project/Settings/`.
2. Project Settings → Graphics → **Default Render Pipeline** = URP Asset.
3. Project Settings → Quality → لكل مستوى: Render Pipeline = URP Asset.
4. تأكد من وجود **Universal Renderer** (يُنشأ مع URP Asset).

> إن فاتتك هذه الخطوة: Scene ستظهر بلون وردي (Shader mismatch). راجعها.

---

## 5. اختبار القبول (Acceptance Tests)

### 5.1 اختبار سريع (2 دقيقة)
1. اضغط **Play**.
2. راقب Console: يجب أن ترى:
   ```
   [MapLoader] تم بناء Terrain 'Terrain_al-hudaydah' بدقة 513.
   [MapBootstrap] MapLoad OK: al-hudaydah | ... | elev[...]m | ...ms
   ```
3. في HUD أعلى اليسار:
   - `Map: al-hudaydah | DEM 256×256` (أو 3601×3601 لو SRTM)
   - `Elev: ...` قيم معقولة
   - `Load: ... ms`
   - `Camera: 14.7950, 42.9530` (تقريبًا مع تحريك الكاميرا)
4. حرّك الكاميرا (WASD + RMB + عجلة) — التضاريس والتضاريس المرئية تتبعك.

### 5.2 تبديل الساحة (بلا كود)
- في `MapBootstrap` → **Requested Map Id** = `taiz` → Play.
- يجب أن يعمل بنفس السلوك مع تضاريس جبلية.

### 5.3 اختبارات آلية (Test Runner)
1. **Window → General → Test Runner**.
2. شغّل **EditMode** — يجب أن تمر كل الاختبارات الخضراء:
   - `GeoMathTests` (10 اختبارات)
   - `DemTests` (5)
   - `HeightmapBuilderTests` (3)
   - `MapAnchorTests` (6)
   - `MapOriginTests` (7)
3. شغّل **PlayMode** — `MapLoadSmokeTests` (2).

### 5.4 معايير القبول الرسمية للمرحلة 1
| # | المعيار | كيف نتحقق |
|---|---|---|
| 1 | تحميل 8×8 كم في < 30 ثانية | HUD `Load: ... ms` |
| 2 | دقة تحويل جغرافي < 1 متر على 5 كم | `GeoMathTests` (Within 0.01m) |
| 3 | تبديل الساحة بلا كود | Play مع taiz/marib |
| 4 | لا أخطاء Console | لقطة شاشة Console فارغة |
| 5 | بيانات حقيقية (اختياري) | `source` في JSON ليس procedural |
| 6 | الإسناد يظهر | HUD سطر `© OpenStreetMap...` |

---

## 6. مشاكل متوقعة وحلولها

| العَرَض | السبب | الحل |
|---|---|---|
| `NullReferenceException` في `MapOrigin.ToUnity` | `MapOrigin` غير مهيأ | تأكد أن `MapBootstrap` يستدعي `Initialize` (يحدث تلقائيًا عند Play). |
| `Terrain يظهر مسطحًا` | DEM كل ارتفاعاته متساوية | تحقق من `min/max` في HUD. لمولد إجرائي: غيّر `MaxElevation` في `DemGenerator`. |
| `Terrain وردي` | URP غير مُفعّل | القسم 4.3. |
| `Console: "map not found"` | `MapRegistry` لا يحتوي التعريف | أعد `Create Yemen Map Assets`. |
| `Play Mode: DEM not found + fallback` | الملفات في مجلد خاطئ | تحقق من `StreamingAssets/Dem/`. |
| `Texture/Texture2D` أخطاء | غير مربوط بالمرحلة 1 | تجاهل مؤقتًا؛ سُيصلح في المرحلة 8. |
| `Hidden/khr...` shaders | Cesium shaders مشتقة | طبيعي إذا لم تُستخدم Cesium؛ عطّل المزوّد. |

---

## 7. هيكل المخرجات النهائي

```
unity/MaaretAlNar/
├── Packages/manifest.json           ← 28 حزمة + Scoped Cesium
├── ProjectSettings/                 ← 15 ملف إعداد
├── Assets/
│   ├── Code/
│   │   ├── Foundation/              ← GeoMath, GeoConstants, Guard
│   │   ├── Map/                     ← Geographic core + DEM + runtime
│   │   │   ├── Georeference/ (MapAnchor, MapOrigin)
│   │   │   ├── Dem/ (DemMetadata, DemLoader, DemGenerator, HeightmapBuilder, SrtmHgtConverter)
│   │   │   ├── Runtime/ (MapDefinition, MapRegistry, MapLoaderService, MapBootstrap, MapLoadResult)
│   │   │   └── Cesium/ (CesiumMapBridge — اختياري)
│   │   ├── Gameplay/Debug/          ← OrbitDebugCamera, MapDebugHud
│   │   └── Editor/Map/              ← YemenAnchors, BattleSceneBuilder, MapDataValidator, SrtmImportWindow, MapAnchorInspector
│   ├── Tests/
│   │   ├── EditMode/                ← 31 اختبار
│   │   └── PlayMode/                ← 2 اختبار
│   ├── StreamingAssets/Dem/         ← بيانات DEM (raw + json)
│   └── _Project/Data/Map/           ← Anchors, Definitions, Registry
└── docs/ (في الجذر)
```

---

## 8. ما بعد المرحلة 1 (تحسينات مقترحة)

- ✅ **DEM من Copernicus** بدل SRTM (دقة أفضل للجبال اليمنية).
- ✅ **توليد مباني OSM** للمرحلة 2: طبقة `OccupancyGrid` للـ LoS.
- ✅ **River/Water mask** للحديدة (الساحل) — منع NavMesh فوق الماء.
- ✅ **Bake أولي للـ NavMesh** — المرحلة 4.
- ✅ **اختبار أداء**: Time → Play → 1000 وحدة تجريبية → FPS.

---

## 9. روابط خارجية

- Cesium for Unity: https://github.com/CesiumGS/cesium-unity/releases
- OpenTopography SRTM: https://portal.opentopography.org/
- Copernicus GLO-30: https://dataspace.copernicus.eu/
- OpenStreetMap: https://www.openstreetmap.org/
- URP docs: https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.2/manual/
- Entities docs: https://docs.unity3d.com/Packages/com.unity.entities@1.5/manual/
- ADR-006 (اليمن): [`docs/90-Reference/Decision-Log-ar.md`](../90-Reference/Decision-Log-ar.md)

---

> **ملاحظة قانونية:** عند استخدام أي بيانات، تذكّر:
> - OSM → ODbL (إسناد إلزامي).
> - SRTM → ملك عام.
> - Copernicus → إسناد ESA.
> - Cesium/Google → راجع `docs/90-Reference/Licensing-and-Compliance-ar.md`.
