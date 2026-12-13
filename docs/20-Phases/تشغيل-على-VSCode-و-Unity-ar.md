# تشغيل المشروع على Visual Studio Code و Unity

**التاريخ:** 2026-12-13 · **إصدار Unity:** 6000.7.0f1 · **الحالة:** المراحل 0–7

هذا الدليل يشرح فكّ الأرشيف، وفتح المشروع في Unity، وربطه بـ VS Code، وتشغيل
الاختبارات (864 EditMode + 5 PlayMode)، وتشغيل لعبة فعلية من الصفر.

> **اقرأ هذا أولًا:** المشروع لا يحوي أي مشهد `.unity` ولا ملف `.meta`.
> كل المشاهد تُولَّد بأوامر قوائم `MaN`. هذا مقصود: لا تعارض مراجع GUID،
> ويمكن إعادة توليد كل الأصول من الصفر في أي وقت.

---

## 1. ما في الأرشيفين

| | `MaaretAlNar-1.0-full.zip` | `MaaretAlNar-1.0-lite.zip` |
|---|---|---|
| مشروع Unity | ✅ كامل | ✅ كامل |
| المراحل 0–7 (كود) | ✅ 173 ملف C# | ✅ 172 (بلا `CesiumMapBridge.cs`) |
| الاختبارات | ✅ 864 + 5 | ✅ 864 + 5 |
| الوثائق `docs/` | ✅ | ✅ |
| أدوات التحقق `tools/` | ✅ | ✅ |
| حزمة Cesium for Unity | ✅ مُعلنة في `manifest.json` | ❌ محذوفة |
| الحجم | ~2.9 MB | ~2.1 MB |
| تحتاج إنترنت عند أول فتح | نعم (تنزيل الحزم) | نعم (تنزيل الحزم) |

**أيّهما أختار؟** ابدأ بـ **lite**. الفرق الوحيد: `CesiumMapBridge.cs` — وهو
ملف محاط بالكامل بـ `#if CESIUM_PRESENT` (106 سطرًا، بلا أي استدعاء من
المشروع — تحقّقتُ: الإشارات الثلاث المتبقية في `MapDefinition.cs` و
`MapLoaderService.cs` هي tooltips وتعليقات فقط). أي أن النسخة الخفيفة تبني وتُشغّل كل المراحل 0–7 بلا نقص.
انتقل إلى **full** فقط إن أردت عرض التضاريس عبر Cesium ion لاحقًا.

> **لماذا قد يزعج Cesium؟** `manifest.json` يشير إلى سجل خارجي
> `https://unity.pkg.cesium.com`. لو كان السجل بطيئًا أو محجوبًا في شبكتك،
> يتعلّق استيراد الحزم. النسخة الخفيفة تحذف السجل والحزمة معًا.

**بنية الأرشيفين متطابقة مع المستودع** حتى تصحّ كل المسارات في الوثائق:

```
MaaretAlNar-1.0-lite/
├── اقرأني-أولًا.txt
├── README.md
├── .gitignore
├── docs/                        ← 30 وثيقة (تقارير وأدلة المراحل)
│   └── 20-Phases/
│       ├── Unity-Full-Run-Guide-ar.md        ← الدليل الشامل (1062 سطرًا)
│       ├── تشغيل-على-VSCode-و-Unity-ar.md    ← هذا الملف
│       └── Headless-Smoke-Tests-Report-ar.md
├── tools/verify/                ← 7 سكربتات تحقق بايثون
└── unity/MaaretAlNar/           ← مشروع Unity نفسه
    ├── Assets/Code/             ← 173 ملف C#
    ├── Assets/Tests/            ← EditMode + PlayMode
    ├── Packages/manifest.json
    └── ProjectSettings/
```

---

## 2. المتطلبات

| المطلوب | الإصدار | ملاحظة |
|---|---|---|
| **Unity Hub** | أي حديث | لتسجيل المشروع |
| **Unity Editor** | **6000.7.0f1** بالضبط | لا تفتح بإصدار أقدم — سيهاجر المشروع بصمت |
| **Visual Studio Code** | أي حديث | محرر الكود (اختياري لكن مُستحسن) |
| مساحة القرص | ~5 غيغا | `Library/` يتضخم عند أول استيراد |
| إنترنت | عند أول فتح فقط | لتنزيل الحزم من سجل Unity |

**تحذير الإصدار:** `ProjectSettings/ProjectVersion.txt` يقول `6000.7.0f1`.
لو فتحت بإصدار أحدث، سيسألك Unity عن الترقية — رفضها إن أردت البقاء على
الإصدار المُختبَر. لو فتحت بأقدم، سيفشل الاستيراد.

### تثبيت Unity 6000.7.0f1

```
Unity Hub → Installs → Install Editor → Archive
→ ابحث عن 6000.7.0f1 → Install
```

اختر أثناء التثبيت وحدتين إضافيتين على الأقل:

- **Windows Build Support (IL2CPP)** أو **Linux/Mac Build Support** حسب نظامك
- **Visual Studio Code Editor** (تحت *Development Tools*)

---

## 3. فكّ الأرشيف

```bash
unzip MaaretAlNar-1.0-lite.zip -d ~/Projects
cd ~/Projects/MaaretAlNar-1.0-lite
ls unity/MaaretAlNar          # يجب أن ترى Assets/ Packages/ ProjectSettings/
```

على ويندوز: كليك يمين → *Extract All*.

**تجنّب:** مسارات فيها أحرف عربية أو مسافات — Unity يخطئ في بعضها مع
`Library/`. استخدم مثلًا `D:\Projects\MaaretAlNar-1.0-lite`.

**تحقّق سريع قبل الفتح:**

```bash
# 1) إصدار المحرر
cat unity/MaaretAlNar/ProjectSettings/ProjectVersion.txt
# → m_EditorVersion: 6000.7.0f1

# 2) عدد ملفات C# (يجب أن يكون 173 في full و172 في lite)
find unity/MaaretAlNar/Assets -name "*.cs" | wc -l

# 3) صحة كل asmdefs (10 ملفات)
for f in $(find unity/MaaretAlNar/Assets -name "*.asmdef"); do
  python3 -c "import json;json.load(open('$f'))" && echo "OK $f"
done

# 4) وضع الإدخال (يجب أن يكون 2 = Both)
grep activeInputHandler unity/MaaretAlNar/ProjectSettings/ProjectSettings.asset
```

---

## 4. الفتح في Unity — أول مرة

```
Unity Hub → Projects → Add → Add project from disk
→ اختر  …/MaaretAlNar-1.0-lite/unity/MaaretAlNar
→ Open
```

**ما سيحدث (توقّعات واقعية):**

1. **0–2 دقيقة:** Unity يبني `Library/`، يستورد 200 ملف.
2. **2–10 دقائق:** تنزيل الحزم من سجل Unity (28 حزمة في lite، 29 في full:
   Universal RP، Entities، Burst، Input System، Newtonsoft…). شاهد شريط
   التقدّم أسفل يمين المحرر.
3. **رسالة ترقية الإدخال:** «Unity wants to restart to enable the new
   Input System backends» → اضغط **Yes**. المشروع مضبوط على
   `activeInputHandler: 2` (Both) فسيعمل، لكن إعادة التشغيل مطلوبة مرة واحدة.
4. **بعد إعادة التشغيل:** Console يجب أن يكون **خاليًا من الأخطاء الحمراء**.

**ماذا لو ظهرت أخطاء تجميع؟** راجع القسم 9. أول ما يُتحقق منه: هل استورد
Unity الحزم كلها (`Window → Package Manager → In Project`).

**لا تقلق من هذه الرسائل:**

| الرسالة | معناها | الفعل |
|---|---|---|
| `Assets/ has no .meta files` | طبيعي — تُولَّد الآن | لا شيء |
| `Cesium not found` (في full فقط) | الحزمة لم تُنزَّل بعد | انتظر، أو استخدم lite |
| `Enter Play Mode Options` | إعداد أداء | تجاهل |

---

## 5. ربط VS Code بـ Unity

### 5.1 تثبيت الإضافات

من داخل VS Code → Extensions (`Ctrl+Shift+X`):

| الإضافة | المعرّف | الغرض |
|---|---|---|
| **C# Dev Kit** | `ms-dotnettools.csdevkit` | IntelliSense وحل الأخطاء |
| **C#** | `ms-dotnettools.csharp` | يأتي مع Dev Kit |
| **Unity** | `visualstudiotoolsforunity.vstuc` | يربط VS Code بـUnity وينتج `.csproj` |

**.NET SDK مطلوب** لـ C# Dev Kit:

```bash
dotnet --version     # يجب أن يطبع 8.x أو أحدث
```

إن لم يكن مثبتًا: <https://dotnet.microsoft.com/download> — ثم أعد تشغيل VS Code.

### 5.2 جعل Unity يستخدم VS Code

```
Unity → Edit → Preferences → External Tools
→ External Script Editor → Visual Studio Code
```

ثم في نفس النافذة:

- ☑ **Generate .csproj files for:** → اختر *Embedded packages* + *Local packages*
- ☐ **Auto Refresh** — اتركه (أبطأ لكن أكثر أمانًا)

### 5.3 توليد ملفات الحل

```
Unity → Assets → Open C# Project
```

أو من الطرفية بعد أن يولّدها Unity:

```bash
cd unity/MaaretAlNar
ls *.sln *.csproj
code MaaretAlNar.sln
```

المشروع يحوي **11 تجميعة** (`asmdef`)، فسترى 11 ملف `.csproj`:

```
MaN.Foundation.csproj       MaN.Simulation.csproj
MaN.Domain.csproj           MaN.Gameplay.csproj
MaN.Map.csproj              MaN.Setup.csproj
MaN.Editor.csproj           MaN.Editor.Setup.csproj
MaN.Tests.EditMode.csproj   MaN.Tests.PlayMode.csproj
```

> **مهم:** Unity هو من يولّد `.csproj`. لا تُنشئها يدويًا ولا تُعدّلها —
> تُعاد كتابتها عند كل تحديث. `.gitignore` في الأرشيف يتجاهلها.

### 5.4 ملف إعدادات جاهز

أنشئ `.vscode/settings.json` في جذر الأرشيف:

```json
{
  "dotnet.defaultSolution": "unity/MaaretAlNar/MaaretAlNar.sln",
  "omnisharp.useModernNet": true,
  "files.exclude": {
    "**/Library": true,
    "**/Temp": true,
    "**/Logs": true,
    "**/*.meta": true,
    "**/obj": true
  },
  "search.exclude": {
    "**/Library": true,
    "**/Temp": true
  },
  "files.associations": {
    "*.asmdef": "json"
  }
}
```

و `.vscode/tasks.json` لتشغيل الاختبارات بـ `Ctrl+Shift+B`:

```json
{
  "version": "2.0.0",
  "tasks": [
    {
      "label": "Unity: EditMode Tests",
      "type": "shell",
      "command": "\"${config:unity.editorPath}\" -batchmode -projectPath unity/MaaretAlNar -runTests -testPlatform EditMode -testResults results-editmode.xml -quit",
      "problemMatcher": []
    },
    {
      "label": "Unity: PlayMode Tests",
      "type": "shell",
      "command": "\"${config:unity.editorPath}\" -batchmode -projectPath unity/MaaretAlNar -runTests -testPlatform PlayMode -testResults results-playmode.xml -quit",
      "problemMatcher": []
    }
  ]
}
```

عرّف `unity.editorPath` في `settings.json` بمسار المحرر، مثلًا:

```
"unity.editorPath": "/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity"
"unity.editorPath": "C:\\Program Files\\Unity\\Hub\\Editor\\6000.7.0f1\\Editor\\Unity.exe"
```

---

## 6. تشغيل الاختبارات

### 6.1 من داخل Unity (الأسهل)

```
Window → General → Test Runner
→ تبويب EditMode → Run All
```

**المتوقَّع: 864 اختبارًا، كلها تنجح.** المدة: 30–90 ثانية.

ثم تبويب **PlayMode** → Run All: **5 اختبارات** (3 في `BattleSceneSmokeTests`,
2 في `MapLoadSmokeTests`).

> **إن فشل اختبار واحد:** اقرأ اسمه. `HeadlessSmokeTests` هو بوابة الدخان
> (8 اختبارات) — تفاصيله في `docs/20-Phases/Headless-Smoke-Tests-Report-ar.md`.
> لاحظ أن `Ticks_AdvanceFixedTimeStep` أُصلح مؤخرًا (كان يطلب قياس الزمن على
> محاكاة فارغة، وهي تُعلن تعادلًا فورًا).

### 6.2 من سطر الأوامر (CI)

```bash
"$UNITY" -batchmode -nographics \
  -projectPath unity/MaaretAlNar \
  -runTests -testPlatform EditMode \
  -testResults /tmp/results.xml \
  -logFile /tmp/unity-test.log \
  -quit

echo "exit=$?"
```

- `exit 0` = كل الاختبارات نجحت
- `exit 2` = فشل اختبار واحد أو أكثر (اقرأ `results.xml`)
- `exit 3` = فشل تشغيل المحرر نفسه (اقرأ `unity-test.log`)

`UNITY` = مسار المحرر. لا تستخدم `-nographics` مع PlayMode إن كانت اختباراتك
تلمس الكاميرا — هذا المشروع لا يفعل، فـ`-nographics` آمن.

### 6.3 اختبارات المرحلة 7 بلا Unity

6 سكربتات بايثون مستقلة تتحقق من منطق المستشار رقميًا:

```bash
cd tools/verify
python3 verify_phase7.py       # 903 تحققًا
python3 phase7_roundtrip.py    # مطابقة jsonschema
python3 headless_smoke_engine.py   # 8/8 لبوابة الدخان
```

هذه **لا تستبدل** Unity — تتحقق من المعادلات والعقود فقط.

---

## 7. تشغيل لعبة فعلية — من الصفر

هذه هي السلسلة الكاملة. **الترتيب إلزامي** — كل خطوة تعتمد على مخرجات ما قبلها.

### الخطوة 1 — بيانات الخريطة (المرحلة 1)

```
MaN → Phase 1 → Generate Procedural DEMs (dev only)
MaN → Phase 1 → Create Yemen Map Assets
MaN → Phase 1 → Validate Map Data
```

**المتوقَّع في Console:**

```
[MaN] أُنشئت 3 ساحة يمنية في Assets/_Project/Data/Map
[MapDataValidator] انتهى — 0 أخطاء، 0 تحذيرات.
```

**المخرجات:** `Assets/_Project/Data/Map/` — تعريفات الساحات + DEM `.raw`
(اندفاع 512×512، R16) + `Anchors`.

> `Generate Procedural DEMs` للتطوير فقط. للإنتاج: `Import SRTM (.hgt)...`
> واستورد ملفات NASA SRTM الحقيقية.

### الخطوة 2 — البيانات الأساسية (المرحلة 2)

```
MaN → Phase 2 → Create Weapon Database
MaN → Phase 2 → Create Unit Templates
MaN → Phase 2 → Create Domain Assets
MaN → Phase 2 → Build Yemen Scenarios
MaN → Phase 2 → NATO Symbol Preview        (اختياري — معاينة)
```

**المتوقَّع:**

```
[MaN] أنشئت/حدّثت 18 تعريف سلاح في Assets/_Project/Data/Definitions/Weapons.
[MaN] قوالب الوحدات: 10/10
```

**المخرجات:**

| المسار | المحتوى |
|---|---|
| `Data/Definitions/Weapons/` | 18 سلاحًا |
| `Data/Definitions/UnitTemplates/` | 10 قوالب وحدات |
| `Data/Domain/ArmyStructureConfig` | بنية الجيش |
| `Data/Scenarios/` | سيناريوهات يمنية |

### الخطوة 3 — مشهد التحضير (المرحلة 3)

```
MaN → Phase 3 → Build Setup Scene
MaN → Phase 3 → Open Setup Scene
MaN → Phase 3 → Setup Validator
```

المتوقَّع: `Setup Validator` يطبع ملخصًا بلا أخطاء.

### الخطوة 4 — مشهد المعركة (المرحلة 4)

```
MaN → Phase 4 → Build Battle Scene
MaN → Phase 4 → Open Battle Scene
→ اضغط Play
```

**المتوقَّع:** معركة تعمل بجيشين مُولَّدين تلقائيًا، وHUD.

### الخطوة 5 — المفاتيح

| المفتاح | الفعل |
|---|---|
| `Tab` | تبديل الكاميرا |
| `1` / `2` / `3` / `4` | سرعة الزمن (توقف / عادي / ×2 / ×4) |
| `Space` | إيقاف مؤقت |
| `M` | أمر حركة |
| `F3` | إظهار/إخفاء HUD |
| `C` | قفل/تحرير المؤشر |

### الخطوة 6 — التحقق البصري

من `BattleSceneController` في الـ Inspector أثناء التشغيل:

- `AiReport` — تقرير نصي عن قرارات الذكاء
- `CommanderStatus` — حالة القادة
- `combatDirector.Ai.Log` — سجل القرارات الخام (`Count` و`this[i]`)

---

## 8. أوامر قوائم MaN كلها (15)

| الأمر | يعمل في |
|---|---|
| `MaN/Phase 1/Build Map Preview Scene` | EditMode |
| `MaN/Phase 1/Create Yemen Map Assets` | EditMode |
| `MaN/Phase 1/Generate Procedural DEMs (dev only)` | EditMode |
| `MaN/Phase 1/Import SRTM (.hgt)...` | EditMode |
| `MaN/Phase 1/Validate Map Data` | EditMode |
| `MaN/Phase 2/Create Domain Assets` | EditMode |
| `MaN/Phase 2/Create Unit Templates` | EditMode |
| `MaN/Phase 2/Create Weapon Database` | EditMode |
| `MaN/Phase 2/Build Yemen Scenarios` | EditMode |
| `MaN/Phase 2/NATO Symbol Preview` | EditMode |
| `MaN/Phase 3/Build Setup Scene` | EditMode |
| `MaN/Phase 3/Open Setup Scene` | EditMode |
| `MaN/Phase 3/Setup Validator` | EditMode |
| `MaN/Phase 4/Build Battle Scene` | EditMode |
| `MaN/Phase 4/Open Battle Scene` | EditMode |

> **المرحلة 8 (المستشار) لم تبدأ بعد.** لا توجد قوائم لها. المستشار الحالي
> هو `LocalAdvisor` (قواعد صريحة، بلا LLM) ويعمل عبر الكود والاختبارات.

---

## 9. المشاكل وحلولها

### مشكلة 1: `Package Manager` عالق أو يفشل التنزيل

**السبب الأرجح:** سجل Cesium بطيء/محجوب (في النسخة full).

**الحل:** استخدم `lite` — لا سجل خارجي ولا Cesium. أو أضف إلى
`Packages/manifest.json` بدلًا من حذف السجل:

```json
"scopedRegistries": []
```

### مشكلة 2: أخطاء تجميع بعد الاستيراد

```
error CS0246: The type or namespace name 'X' could not be found
```

**الحل بالترتيب:**

1. `Assets → Reimport All` (5 دقائق)
2. أغلق Unity، احذف `Library/`، أعد الفتح (استيراد كامل من جديد)
3. تحقق: `Window → Package Manager` — هل الحزم الـ28 (lite) / 29 (full) مثبتة؟
4. `Edit → Project Settings → Player → Other Settings → Api Compatibility
   Level` = **.NET Standard 2.1**

### مشكلة 3: `The type or namespace 'InputSystem' could not be found`

`activeInputHandler` لم يُطبَّق بعد. Unity طلب إعادة تشغيل ولم تفعل.

**الحل:** أغلق Unity وافتحه. تحقق:

```bash
grep activeInputHandler unity/MaaretAlNar/ProjectSettings/ProjectSettings.asset
# يجب: activeInputHandler: 2
```

### مشكلة 4: قائمة `MaN` غير موجودة

**السبب:** `MaN.Editor` لم تُجمَّع (خطأ تجميع في مكان آخر يمنع كل التجميعات).

**الحل:** راجع Console. لا توجد قائمة `MaN` قبل أن يُجمَّع المشروع بلا أخطاء.

### مشكلة 5: `No 'MaN' menu after Build Battle Scene`

تحقق من مسار المشهد: `Assets/Scenes/Battle.unity` — يجب أن يكون موجودًا بعد
`Phase 4 → Build Battle Scene`. لو لم يوجد، فالخطوة فشلت — اقرأ Console.

### مشكلة 6: VS Code لا يجد الأنواع (`using MaN.Simulation`)

**السبب:** ملفات `.csproj` لم تُولَّد بعد.

**الحل:**

```
Unity → Edit → Preferences → External Tools → External Script Editor = VS Code
Unity → Assets → Open C# Project
```

ثم في VS Code: `Ctrl+Shift+P` → `Developer: Reload Window`.

### مشكلة 7: `dotnet` غير موجود وتريد C# Dev Kit

ثبّت .NET SDK 8: <https://dotnet.microsoft.com/download>
ثم: `dotnet --info` للتحقق، وأعد تشغيل VS Code.

### مشكلة 8: Play Mode لا يعمل — الشاشة سوداء

**تحقق:** هل بنيت المشهد؟ `MaN → Phase 4 → Build Battle Scene` أولًا.
المشروع **لا يحوي** مشهدًا جاهزًا — هذا مقصود.

### مشكلة 9: الاختبارات تفشل جماعيًا

**السبب الشائع:** نسخة Unity مختلفة عن 6000.7.0f1.

**الحل:** ثبّت 6000.7.0f1 بالضبط (القسم 2). لا تُرقِّ المشروع.

### مشكلة 10: الاستيراد يستغرق أكثر من 20 دقيقة

طبيعي على أجهزة بطيئة مع أول تنزيل للحزم. لا تُغلق Unity. لو تجاوز 40 دقيقة،
اقرأ `~/Library/Logs/Unity/Editor.log` (macOS) أو
`%LOCALAPPDATA%\Unity\Editor\Editor.log` (ويندوز).

---

## 10. قائمة تحقق نهائية

```
[ ] Unity 6000.7.0f1 مثبَّت (تحقّق من Archive في Hub)
[ ] الأرشيف مفكوك في مسار بلا أحرف عربية/مسافات
[ ] unity/MaaretAlNar/ProjectSettings/ProjectVersion.txt = 6000.7.0f1
[ ] Unity Hub → Add project → فتح
[ ] انتظر انتهاء تنزيل الحزم (28 حزمة في lite، 29 في full)
[ ] أعد تشغيل Unity عند طلب تمكين Input System
[ ] Console خالٍ من الأخطاء الحمراء
[ ] Test Runner → EditMode → Run All → 864/864 ✅
[ ] Test Runner → PlayMode → Run All → 5/5 ✅
[ ] MaN → Phase 1 → Generate Procedural DEMs
[ ] MaN → Phase 1 → Create Yemen Map Assets
[ ] MaN → Phase 1 → Validate Map Data → "0 أخطاء"
[ ] MaN → Phase 2 → Create Weapon Database → 18 سلاح
[ ] MaN → Phase 2 → Create Unit Templates → 10 قوالب
[ ] MaN → Phase 2 → Create Domain Assets
[ ] MaN → Phase 2 → Build Yemen Scenarios
[ ] MaN → Phase 3 → Build Setup Scene
[ ] MaN → Phase 4 → Build Battle Scene
[ ] MaN → Phase 4 → Open Battle Scene → Play → معركة تعمل
[ ] VS Code: C# Dev Kit + Unity extensions مثبّتة
[ ] VS Code: Unity → Assets → Open C# Project → IntelliSense يعمل
```

---

## 11. ما لم يُختبر في هذا الدليل

كما في كل تقارير هذا المشروع — تصريح صريح:

1. **لم يُفتح المشروع في Unity هنا.** لا يوجد Unity في بيئة الإعداد
   (`dotnet`/`mono`/`csc` كلها غائبة، و`unity.com` محجوب). كل الأرقام أعلاه
   مستخرجة من الكود: 864 `[Test]` عُدّت في `EditMode/*.cs`، و5 في
   `PlayMode/*.cs`، و15 `MenuItem` في `Editor/`.
2. **864/864 و5/5 هي توقعات، لا نتائج مُشاهدة.** قد يفشل اختبار بسبب بيئة
   محلية (دقة شاشة، خط عربي مفقود في اختبارات IMGUI).
3. **حذف Cesium لم يُختبر بتجميع فعلي.** تحقّقت ثابتًا: `CesiumMapBridge.cs`
   محاط بـ `#if CESIUM_PRESENT` كاملًا، ولا `using CesiumForUnity` خارجه،
   وأُزيلت `versionDefines` من `MaN.Map.asmdef` و`MaN.Editor.asmdef`.
   هذا يزيل كل مرجع لكن لا يُثبت التجميع الناجح.
4. **أوامر القوائم صحيحة نصيًا** (طابقتها مع 15 `[MenuItem]` حقيقية)، لكن
   سلاسل Console المتوقَّعة مقتبسة من الكود لا من تشغيل مُشاهَد.
5. **`-nographics` في سطر أوامر الاختبارات** لم يُجرَّب هنا؛ بعض نسخ Unity
   ترفض PlayMode معها. لو فشل، احذف العلم.

---

## 12. مراجع

| الملف | المحتوى |
|---|---|
| `docs/20-Phases/Unity-Full-Run-Guide-ar.md` | الدليل الشامل — 1062 سطرًا، 14 قسمًا |
| `docs/20-Phases/Headless-Smoke-Tests-Report-ar.md` | تشغيل بوابة الدخان ومنهجية التحقق |
| `docs/90-Reference/Decision-Log-ar.md` | 41 قرارًا معماريًا (ADR-001..041) |
| `README.md` | فهرس المشروع وكل الوثائق |
