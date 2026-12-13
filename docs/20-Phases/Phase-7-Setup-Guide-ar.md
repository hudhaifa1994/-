# دليل إعداد المرحلة 7 — المستشار (Offline)

**المرحلة:** 7 من 10 · **النسخة:** `0.8.0-phase7`
**الهدف:** مستشار تكتيكي **محلي** يقرأ وضع جيش اللاعب ويقترح توصيات
**مُتحقَّق منها**، بلا إنترنت ولا مفتاح API — ومبنيّ بحيث يُستبدل بمصدر
LLM لاحقًا **دون تغيير أي شيء فوقه**.

> **القاعدة الحاكمة (GDD §6.5):** المستشار **لا ينفّذ شيئًا**.
> يوصي، واللاعب يراجع ويؤكّد. انظر ADR-041.

---

## 1. ما أُضيف في هذه المرحلة

### 1.1 كود جديد — `Assets/Code/Simulation/Advisor/` (11 ملفًا، ~3,460 سطرًا)

| الملف | المسؤولية |
|-------|-----------|
| `IAdvisorClient.cs` | العقد بين المستشار وأي مصدر + `StubAdvisorClient` (يُحاكي مسار Online) |
| `AdvisorRequest.cs` | لقطة الحالة + `AdvisorGeo` (تحويل المتر إلى lat/lon) |
| `AdvisorResponse.cs` | أنواع الرد: 10 أنواع ثغرات، 12 فعلًا، 3 مستويات خطر، 4 خطورة |
| `AdvisorJsonReader.cs` | محلّل JSON **مكتوب هنا** — بلا Newtonsoft (ADR-037) |
| `AdvisorJsonWriter.cs` | كاتب JSON مطابق للمخططين + أسماء الحقول snake/kebab |
| `AdvisorResponseParser.cs` | نص JSON ← `AdvisorResponse` (قراءة فقط، لا حكم) |
| `AdvisorResponseValidator.cs` | **حدّ الأمان**: أعداد مغلقة، regex للمعرّفات، فشل آمن |
| `LocalAdvisor.cs` | المحلّل القواعدي: 5 كواشف مستقلة تُنتج ثغرات وتوصيات |
| `LocalAdvisorClient.cs` | يُنفّذ `IAdvisorClient` بتحويل رد المحلي إلى نص |
| `AdvisorService.cs` | التنسيق: طلب ← مصدر ← قراءة ← تحقق ← نتيجة |
| `AdvisorSnapshotBuilder.cs` | بناء اللقطة من `IAiUnitView` بقاعدة «لا غش» (ADR-039) |

### 1.2 ربط اللعبة

| الملف | ما أُضيف |
|-------|---------|
| `CombatDirector.cs` | `EnableAdvisor()` · `RequestAdvice(side)` · `LastConsultation` · `SetScenarioName()` |
| `BattleSceneController.cs` | حقل `_enableAdvisor` (فعّال افتراضيًا) + استدعاء التفعيل عند التهيئة |

### 1.3 الكواشف الخمسة

| الكاشف | يبحث عن | الثابت | الحساب |
|--------|---------|--------|--------|
| **الجناح** | تفاوت قوة بين الجناحين | `FlankRatioThreshold = 3f` | نفس نسبة تفوق التركيز في العقيدة |
| **المعنويات** | وحدات تحت العتبة | `LowMoraleThreshold = 30f` | نفس عتبة الانسحاب في ADR-031 |
| **الإمداد** | ذخيرة منخفضة | `LowAmmoThreshold = 0.30f` | نفس عتبة التلقيم في المرحلة 6 |
| **العزلة** | بُعد عن أقرب صديق | `IsolationDistanceMeters = 900f` | أكبر من مدى السلاح الخفيف (800م) بقليل |
| **الفجوة** | فراغ في الخط | `GapDistanceMeters = 1200f` | ضعف عرض سرية منتشرة (~600م) |

**كل توصية تحمل تفسيرًا رقميًا** — لا «الجناح مكشوف» بل «تفاوت 5.0:1
بين الجناحين (4 شمالًا / 2 جنوبًا)».

---

## 2. التحقق من التجميع

### 2.1 من محرر Unity

1. افتح المشروع في Unity 6.7.
2. انتظر انتهاء Compilation (أسفل يمين النافذة).
3. **يجب أن ترى صفر أخطاء.** إن ظهر خطأ، التقط الرسالة كاملة قبل أي
   تعديل.

### 2.2 فحص التبعيات (سطر أوامر)

```bash
cd unity/MaaretAlNar

# يجب أن يكون فارغًا: الحزمة لا تعتمد على UnityEngine ولا Newtonsoft
grep -rn "UnityEngine\|Newtonsoft" Assets/Code/Simulation/Advisor/ \
  | grep -v "^.*://" | grep -v "///"

# يجب أن يكون فارغًا: لا LINQ في مسار المحاكاة
grep -rn "System.Linq" Assets/Code/Simulation/Advisor/

# تحقق من أن التجميعة تشير إلى Foundation وDomain فقط
cat Assets/Code/Simulation/MaN.Simulation.asmdef
```

**النتيجة المتوقعة:** الأولان فارغان. الثالث يُظهر
`["MaN.Foundation", "MaN.Domain"]`.

> **ملاحظة:** ذكر `Newtonsoft` يظهر في **تعليقات توثيق**
> `AdvisorJsonReader.cs` (شرحًا لسبب عدم استخدامه) — لا في `using`
> ولا في كود. الفلتر أعلاه يستثني سطور `///`.

### 2.3 تحقق أن المستشار لا يعتمد على طبقة المعركة

هذا فحص **ADR-041** — أهم فحص في هذه المرحلة:

```bash
grep -rn "MaN.Simulation.Battle\|CombatDirector\|BattleSimulation\|BattleUnit" \
  Assets/Code/Simulation/Advisor/
```

**المتوقع:** نتيجة واحدة فقط، داخل تعليق توثيقي في `AdvisorRequest.cs`
(يشرح **لماذا** النوع منفصل). صفر إشارات في كود فعلي.

---

## 3. تشغيل اختبارات المرحلة 7

### 3.1 من محرر Unity

`Window → General → Test Runner` ← تبويب **EditMode** ← **Run All**

**العدد المتوقع:** 864 حالة (807 `[Test]` + 57 `[TestCase]`)، منها **111
حالة جديدة** لهذه المرحلة:

| الملف | حالات |
|-------|-------|
| `AdvisorJsonTests.cs` | 51 (19 `[Test]` + 32 `[TestCase]`) |
| `LocalAdvisorTests.cs` | 22 |
| `AdvisorServiceTests.cs` | 16 |
| `AdvisorSnapshotTests.cs` | 15 |
| `AdvisorIntegrationTests.cs` | 7 |

### 3.2 من سطر الأوامر (بلا Unity)

الاختبارات تحتاج Unity Test Runner، لكن **منطق المرحلة 7 قابل للتحقق
بـ Python** بلا محرك. الأوامر التالية تُعيد تنفيذ الخوارزميات نفسها:

```bash
cd /path/to/repo

pip install --break-system-packages jsonschema

python3 tools/verify/verify_phase7.py       # الكواشف + المخططات + الفشل الآمن
python3 tools/verify/phase7_json_reader.py  # المحلّل: 44 حالة (مطابقة json.loads)
python3 tools/verify/phase7_fuzz.py         # 20,000 إدخال مشوَّه
python3 tools/verify/phase7_roundtrip.py    # 500 دورة كاملة
python3 tools/verify/phase7_writer.py       # الهروب + 300 لقطة عشوائية
python3 tools/verify/phase7_geo.py           # الإحداثيات: خطأ 0.00 سم
```

**النتائج المتوقعة (مُتفَّق عليها في هذه المرحلة):**

| السكربت | النتيجة |
|---------|---------|
| `verify_phase7.py` | 27 ناجح · 0 فاشل |
| `phase7_json_reader.py` | 44 ناجح · 0 فاشل |
| `phase7_fuzz.py` | سلوك غير آمن: **0** |
| `phase7_roundtrip.py` | 500 نجحت · 0 فشلت |
| `phase7_writer.py` | 14/14 هروب + 300/300 لقطة |
| `phase7_geo.py` | أقصى خطأ 0.00 سم |

> **تصريح صادق:** هذه السكربتات **لا تُشغّل كود C#**. تُعيد تنفيذ
> الخوارزميات في بايثون وتتحقق من **المنطق**، لا من الترجمة. الترجمة
> تُتحقَّق في Unity (القسم 2).

---

## 4. الاستخدام في المشهد

### 4.1 التفعيل

مكوّن `BattleSceneController` في مشهد `Battle.unity` يحمل الآن:

```
المستشار (المرحلة 7)
  ☑ Enable Advisor — تفعيل المستشار المحلي — يوصي فقط، لا ينفّذ.
```

**مفعّل افتراضيًا** — لا تكلفة (بلا شبكة، بلا مفتاح، بلا GPU).

### 4.2 طلب استشارة من الكود

```csharp
// داخل أي سكربت يملك مرجعًا إلى CombatDirector
AdvisorConsultation result = combat.RequestAdvice(Affiliation.Friendly);

if (result.IsValid)
{
    Debug.Log(result.Response.Summary);

    foreach (AdvisorRecommendation r in result.Response.Recommendations)
        Debug.Log($"[{r.Id}] {r.Action} · {r.Units.Count} وحدة · أولوية {r.Priority}\n" +
                  $"     السبب: {r.Reasoning}");
}
else
{
    Debug.LogWarning($"استشارة مرفوضة: {result.FailureReason}");
    if (result.Validation != null)
        Debug.Log(result.Validation.Describe());
}
```

### 4.3 من زر مؤقت (IMGUI) للاختبار اليدوي

المرحلة 8 تبني `AdvisorView` الحقيقي. للاختبار الآن، أضف هذا إلى أي
`MonoBehaviour` في المشهد:

```csharp
private void OnGUI()
{
    if (CombatDirectorRef == null) return;

    if (GUI.Button(new Rect(10, 300, 190, 30), "استشارة المستشار"))
    {
        AdvisorConsultation r = CombatDirectorRef.RequestAdvice();

        _message = r.IsValid
            ? r.Response.Summary
            : $"مرفوض: {r.FailureReason}";
    }

    GUI.Label(new Rect(10, 335, 600, 200), _message);
}
```

> **تحذير:** هذا زر **تشخيصي** فقط. لا تعتمد عليه في اللعب — المرحلة 8
> تُنتج واجهة حقيقية ببطاقات توصيات وتأكيد صريح.

---

## 5. التحقق البصري والسلوكي

### 5.1 لقطة سليمة ← لا نصائح

1. شغّل `Battle.unity`.
2. انقر «استشارة المستشار» **في أول ثانيتين**.
3. **المتوقع:** «قوة N جندي في M وحدة… لا ثغرات أو توصيات — الوضع مستقر».

إن ظهرت توصيات في جيش متوازن **تمامًا**، فهذا عيب في كاشف — سجّله.

### 5.2 لقطة بها جناح ضعيف ← التماس التفاف

لاختبار الكاشف يدويًا:

1. في `BattleSceneController`، أوقف `_enableAi` مؤقتًا.
2. انقل مجموعة واحدة فقط إلى الجناح الشمالي والبقية جنوبًا (من الـ
   Inspector، أو حرّكها يدويًا).
3. اطلب استشارة.
4. **المتوقع:** ثغرة `exposed-flank` + توصية `flank` تشير إلى وحدات
   الجناح **القوي**.

### 5.3 معدل الطلبات

`AdvisorService.MinConsultationIntervalSeconds = 5f`. إن نقرت مرتين
متتاليتين ستُرفض الثانية بـ «الاستشارة السابقة قبل X ث». **هذا صحيح**:
الغرض منع إغراق اللاعب والتوصيات المتضاربة.

### 5.4 فحص سجل القرارات

إن كان الذكاء مفعّلًا، يُسجَّل كل استشارة في `DecisionLog` المشترك:

```csharp
foreach (DecisionLog.Entry e in Combat.AiReport())
    Debug.Log(e.ToString());
```

---

## 6. الأعراض والحلول

| العرض | السبب المحتمل | الحل |
|-------|---------------|------|
| «لا يوجد مصدر استشارة» | `_advisor` لم يُنشأ | استدعِ `EnableAdvisor()` أو `RequestAdvice()` مباشرة |
| «المصدر غير متاح الآن» | عميل يرمي (`StubAdvisorClient.Failing`) | هذا مقصود في الاختبار — بدّل العميل |
| «اللقطة بلا وحدات» | `AllGroups.Count == 0` | تحقق من السيناريو؛ شغّل `Battle.unity` لا `MapPreview` |
| كل الاستشارات مرفوضة | المدقّق يرفض الرد | اطبع `result.Validation.Describe()` — يُسمّي كل خطأ |
| «وحدة مجهولة U-99» | توصية تشير إلى وحدة غير موجودة | مدقّق يعمل كما يجب — هذا **نجاح** لا عطل |
| مواضع كلها 0/0 | أصل الخريطة غير معروف | مرّر `OriginLatitude/Longitude` في `AdvisorRequest` |
| ترجمة تفشل: `cref` غير محلول | تحقق من عدم وجود `cref` إلى `MaN.Simulation.Battle` | ADR-041: الاسم عادي لا `cref` |

---

## 7. الأداء

لا شبكة، لا تخصيصات كبيرة في المسار الحرج (الاستشارة ليست كل إطار):

| المقياس | القيمة |
|---------|--------|
| زمن استشارة على 40 وحدة | < 1 مللي ثانية (تقدير C#) |
| تخصيصات | كائنات الرد فقط (تُجمع مع الاستشارة) |
| حد ممارسة المُستخدَم | 12 استشارة/دقيقة (`5f` فاصل) |
| محرّك المنطق في محاكاة | لا — يعمل عند الطلب |

**ملاحظة:** `AdvisorService.History` يحتفظ بـ 16 استشارة فقط (حلقة
دائرية) — لا نمو بلا حد.

---

## 8. ما لا تفعله المرحلة 7

- ❌ **لا تُنفّذ توصية.** لا حركة، لا أمر، لا تعديل محاكاة. **ADR-041**.
- ❌ **لا تتصل بالشبكة.** لا مفتاح API، لا تكلفة، لا خصوصية تُنتهَك.
- ❌ **لا تُنتج `AdvisorView`.** واجهة اللاعب في المرحلة 8 (يجوز IMGUI مؤقت).
- ❌ **لا تُطبّق `exploitEnemyWeakness`.** القائم الآن: الثغرات والتوصيات.
  EXPLOIT يُقرأ ويُتحقق منه ويُعرض في المرحلة 8.
- ❌ **لا ترى حالة العدو الحقيقية.** المرصود فقط بخط رؤية (**ADR-039**).

---

## 9. قائمة تحقق

- [ ] Unity يُترجم بلا أخطاء.
- [ ] `grep UnityEngine|Newtonsoft` في Advisor = صفر (خارج التوثيق).
- [ ] `grep MaN.Simulation.Battle` = صفر في الكود (تعليق واحد فقط).
- [ ] `Test Runner` EditMode: 864 حالة، كلها خضراء.
- [ ] السكربتات الستة في `tools/verify/` تُنتج النتائج في §3.2.
- [ ] في المشهد: استشارة على جيش متوازن ← «الوضع مستقر».
- [ ] في المشهد: استشارة على جيش بجناح ضعيف ← `exposed-flank` + `flank`.
- [ ] استشارة مكرّرة خلال 5 ثوانٍ ← مرفوضة برسالة الفاصل.
- [ ] `Combat.Advisor.Client.DisplayName` = «محلي (قواعد)».

---

## 10. الخطوة التالية: كيف يُضاف Online لاحقًا

هذا هو مقياس نجاح «قابلة للتطوير». **كل** ما يلزم:

```csharp
// 1. صنف جديد — 30 سطرًا
public sealed class LlmAdvisorClient : IAdvisorClient
{
    public string DisplayName => "LLM (GPT)";
    public bool IsAvailable => _apiKey != null && _http.IsReady;
    public string Request(AdvisorRequest request, string requestJson) { /* HTTP */ }
}

// 2. سطر واحد عند التفعيل
combat.EnableAdvisor(new LlmAdvisorClient(config));

// 3. لا شيء آخر.
```

**صفر** تغيير في: `AdvisorService`، `AdvisorResponseParser`،
`AdvisorResponseValidator`، `AdvisorSnapshotBuilder`، `CombatDirector`،
`BattleSceneController`، أو أي اختبار قائم.

السبب: كل هذه تعتمد على `IAdvisorClient` فقط — والنص يعود خامًا ليمرّ
بنفس المصارع (ADR-038).

> **مؤجَّل بقرار:** `LlmAdvisor` (يحتاج مفتاحًا وتكلفة، وموافقة صريحة
> على إنفاق). عند الموافقة يُضاف كما أعلاه بلا مساس بالمرحلة 7.
