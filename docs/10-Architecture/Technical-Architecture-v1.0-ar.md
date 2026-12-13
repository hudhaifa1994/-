# 🏗️ البنية المعمارية التقنية — Ma'rakat Al-Nār
### Technical Architecture & Project Blueprint · الإصدار 1.0 · 2026-12-13

> **الغرض:** هذا المستند هو "الدستور التقني" للمشروع: قرارات المحرك، بنية المجلدات، Assemblies، الأنماط، عقود الواجهات، مخططات البيانات، ميزانية الأداء، وخطة المخاطر. كل مرحلة لاحقة (1–10) تُنفَّذ **داخل** هذا الإطار، وأي انحراف عنه يُوثَّق كـ ADR (Architecture Decision Record).

---

## 1. قرارات المحرك والحزم (Verified 2026-12-13)

### 1.1 إصدار Unity
| الخيار | الإصدار | الحالة | القرار |
|---|---|---|---|
| **Unity 6.7 LTS** | `6000.7.x` | أحدث LTS (صدر 2026-12-09)، دعم حتى 2028 [^u1] | ✅ **الافتراضي** |
| Unity 6.3 LTS | `6000.3.x` | LTS مدعوم حتى ديسمبر 2027 [^u2] | ✅ بديل مدعوم رسميًا |
| Unity 2022.3 LTS | `2022.3.x` | قديم؛ CSM/Cesium يدعمه لكن DOTS أقدم | ❌ غير مستخدم |

**سبب الاختيار:** Needle-mirror يؤكد أن `com.unity.entities@1.5.0` يتطلب Unity ≥ 6000.0، و`entities.graphics@1.5.0` يتطلب Unity ≥ 6000.0 مع URP Core 17.x. هذا يعني أن **DOTS الحديث يتطلب Unity 6**. Cesium for Unity v1.27.0 يدعم 2022.3+ (يعمل على 6.7).

### 1.2 جدول الحزم (manifest.json) — نسخ مُتحقَّق منها من مستودعات الحزم
| الحزمة | الإصدار | المصدر | ملاحظات |
|---|---|---|---|
| `com.unity.render-pipelines.universal` | **17.2.0** | Registry | URP لـ Unity 6.x (النسخة المُستخدَمة في عينات ECS الرسمية) |
| `com.unity.entities` | **1.5.0** | Registry | DOTS core (يتطلب 6000.0+) |
| `com.unity.entities.graphics` | **1.5.0** | Registry | عرض ECS عبر URP |
| `com.unity.burst` | **1.8.29** | Registry | مضمن كتبعية لـ Entities؛ لا نثبّته يدويًا إلا للتحكم |
| `com.unity.collections` | **2.7.1** | Registry | تبعية Entities |
| `com.unity.mathematics` | **1.3.2** | Registry | تبعية Entities |
| `com.unity.ai.navigation` | **2.0.17** | Registry | NavMesh Surface وقت التشغيل |
| `com.unity.inputsystem` | **1.20.2** | Registry | تحكم Player/Camera |
| `com.unity.ui` (UI Toolkit) | مدمج | Built-in | لا حزمة صريحة مطلوبة |
| `com.unity.cinemachine` | **3.1.8** | Registry | كاميرات RTS/Third-person |
| `com.unity.addressables` | **4.2.0** (أو 5.0.0) | Registry | Streaming للخريطة والأصول؛ نبدأ بـ 4.2.0 للاستقرار |
| `com.unity.nuget.newtonsoft-json` | **3.2.2** | Registry | JSON للـ LLM والحفظ |
| `com.unity.test-framework` | **1.4.6** | Registry | اختبارات EditMode/PlayMode |
| `com.unity.test-framework.performance` | **3.7.0** | Registry | اختبارات أداء |
| `com.unity.localization` | **1.5.14** | Registry | عربي/إنجليزي |
| `com.unity.ide.rider` / `ide.visualstudio` | 3.1.2 / 2.0.30 | Registry | IDE |
| `com.cesium.unity` | **1.27.0** | **Scoped Registry** `https://unity.pkg.cesium.com` | Apache-2.0؛ دعم 3D Tiles |
| `com.unity.netcode.gameobjects` | **3.3.0** | Registry | **مؤجل (Phase 10+)** — لا يُضاف الآن |

> **قاعدة:** لا حزم إضافية بدون ADR. أي حزمة جديدة تحتاج تبريرًا (حجم، ترخيص، صيانة).

### 1.3 نص `Packages/manifest.json` المرجعي
```json
{
  "dependencies": {
    "com.unity.render-pipelines.universal": "17.2.0",
    "com.unity.entities": "1.5.0",
    "com.unity.entities.graphics": "1.5.0",
    "com.unity.collections": "2.7.1",
    "com.unity.mathematics": "1.3.2",
    "com.unity.ai.navigation": "2.0.17",
    "com.unity.inputsystem": "1.20.2",
    "com.unity.cinemachine": "3.1.8",
    "com.unity.addressables": "4.2.0",
    "com.unity.nuget.newtonsoft-json": "3.2.2",
    "com.unity.test-framework": "1.4.6",
    "com.unity.test-framework.performance": "3.7.0",
    "com.unity.localization": "1.5.14",
    "com.unity.ide.rider": "3.1.2",
    "com.unity.ide.visualstudio": "2.0.30",
    "com.cesium.unity": "1.27.0",
    "com.unity.modules.audio": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.terrain": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0",
    "com.unity.modules.ui": "1.0.0",
    "com.unity.modules.uielements": "1.0.0"
  },
  "scopedRegistries": [
    {
      "name": "Cesium",
      "url": "https://unity.pkg.cesium.com",
      "scopes": ["com.cesium.unity"]
    }
  ]
}
```
> **ملاحظة إصدار Unity:** إذا اخترت Unity 6.3 LTS، خفّض URP إلى 17.0.x (المطابق لـ 6.3). جدول التوافق يُحدَّث في المرحلة 1 عند الإعداد الفعلي.

---

## 2. المبادئ المعمارية (Architectural Principles)

1. **الفصل بين التعريف (Definition) والحالة (State) والسلوك (Behavior):**
   - **Definitions:** ScriptableObjects ثابتة (سلاح، وحدة، استراتيجية).
   - **State:** بيانات وقت التشغيل (ECS components / save game).
   - **Behavior:** Systems + Services. لا منطق في MonoBehaviour إلا للربط.
2. **الاتجاه الأحادي للاعتماديات:**
   ```
   Foundation ← Domain ← Simulation ← AI ← Gameplay ← UI ← Boot
   ```
   لا تعتمد طبقة على طبقة أعلى منها. (مفروض بـ asmdef).
3. **ECS للمحاكاة الكثيفة، GameObject للتفاعل:**
   - المحاكاة (2000+ جندي، رؤية، بالستيات، معنويات) → **DOTS**.
   - الكاميرا، HUD، التفاعل، الأوامر، الصوت ثلاثي الأبعاد القريب → MonoBehaviour/UI Toolkit.
   - الجسر بينهما عبر `SimulationBridge` (Facade).
4. **الأحداث هي العصب:** كل تغيير حالة مهم يُنشر على `IEventBus`. الأنظمة لا تنادي بعضها مباشرة عند الإمكان.
5. **الحتمية (Determinism):** محاكاة بخطوة ثابتة (20Hz)، عشوائية ببذور لكل نظام، سجل أحداث → Replay.
6. **العقود قبل التنفيذ:** كل خدمة خارجية (خرائط، LLM، أسرار) خلف واجهة قابلة للاستبدال.
7. **الاختبار كمواطن من الدرجة الأولى:** كل نظام له EditMode/PlayMode tests.
8. **لا سحر:** كل ثابت في ScriptableObject، كل رقم في وثيقة.

---

## 3. مخطط النظام (Runtime Topology)

### 3.1 تدفق الإقلاع (Boot Flow)
```
AppBoot (MonoBehaviour)
 ├── 1. تحميل Settings + Secrets (ISecretProvider)
 ├── 2. تحميل SimulationConfig (ScriptableObject)
 ├── 3. إنشاء ECS Worlds:  [SimulationWorld] + [PresentationWorld]
 ├── 4. تحميل العقد (Services): Map, Terrain, NavMesh, Audio, Replay, Advisor
 ├── 5. تحميل سيناريو/حفظ (IScenarioRepository)
 ├── 6. بناء Initial State (Spawner) وتوزيع الوحدات
 ├── 7. تشغيل SimulationLoop (Fixed 20Hz) + Camera/UI
 └── 8. فتح شاشة (Main Menu أو Setup)
```
- **SimulationWorld:** منفصل عن الـ Default World لتجنب اختلاط أنظمة العرض بالمحاكاة (ومنع إعادة التهيئة عند تغيير المشهد).
- **PresentationWorld:** للعرض فقط (محرك ECS Graphics).
- **Fixed Step:** `SimulationLoop.Tick(dt=0.05s)` — كل الأنظمة تعمل بمضاعفات الـ Tick. لا تستخدم `Time.deltaTime` داخل المحاكاة.

### 3.2 المشاهد (Scenes) — additive
| المشهد | الغرض |
|---|---|
| `Boot.unity` | إقلاع، خدمات، لا واجهة |
| `MainMenu.unity` | القوائم (UI Toolkit) |
| `Setup.unity` | معالج الإعداد + خريطة معاينة |
| `Battle.unity` | ساحة المعركة (Cesium/World + Terrain + Units) |
| `AAR.unity` | إعادة التشغيل والتحليل |
> نستخدم **Single Scene + Additive UI** قدر الإمكان لتجنّب أوقات تحميل طويلة.

### 3.3 دورة التحديث (Frame Pipeline)
```
Update (محرك):
  InputSystem → CameraRig → UIEvents → OrderComposer (أوامر اللاعب → OrderQueue)
FixedSimulation (20Hz):
  OrderDispatch → Movement/Steering → Vision/Detection → Combat/Ballistics
  → Damage/Medical → Morale/Cohesion → Supply/Logistics → AI (UnitBT/Utility, Commander)
  → FogOfWar → ObjectivesChecker
LateUpdate:
  SimulationBridge → Presentation (ECS Graphics + Pooling) → Audio → HUD
Every NSec:
  AdvisorService (LLM/Offline) → AdvisorRecommendations → Overlay
```

---

## 4. مخطط المجلدات (Folder Structure)

```
unity/MaaretAlNar/
├── Assets/
│   ├── _Project/
│   │   ├── Art/
│   │   │   ├── Models/{Characters,Weapons,Vehicles,Environment,Props}
│   │   │   ├── Materials/{Terrain,Units,Effects}
│   │   │   ├── Textures/{Terrain,Units,UI}
│   │   │   ├── Animations/{Humanoid,Vehicles}
│   │   │   ├── Shaders/{URP,Effects}
│   │   │   └── Icons/{NATO,UI}
│   │   ├── Audio/{Ambience,Weapons,Vehicles,Music,Voice,Radio}
│   │   ├── Data/
│   │   │   ├── Definitions/
│   │   │   │   ├── Weapons/{Light,Heavy}
│   │   │   │   ├── Units/{Templates}
│   │   │   │   ├── Armies/{USA,USSR,Egypt,Israel,...}
│   │   │   │   ├── Strategies/
│   │   │   │   ├── Weather/
│   │   │   │   └── SimulationConfig.asset
│   │   │   ├── Scenarios/{historical,custom,sandbox}
│   │   │   └── Balance/{BudgetTable.asset}
│   │   ├── Prefabs/
│   │   │   ├── Units/{Soldier,Vehicle,Drone}
│   │   │   ├── Environment/{Buildings,Props}
│   │   │   ├── Effects/{Explosion,Smoke,Tracer,MuzzleFlash}
│   │   │   └── UI/
│   │   ├── Scenes/{Boot,MainMenu,Setup,Battle,AAR}
│   │   ├── ScriptableObjects/           ← (تعريفات، نفس Data لكن مخصصة للسلوك)
│   │   ├── Settings/{URP,Rendering,Quality,Audio,Input}
│   │   └── UI/
│   │       ├── Toolkit/{UXML,USS,Themes}
│   │       └── Fonts/{NotoSansArabic,Cairo}
│   ├── Code/
│   │   ├── Foundation/                  asmdef: MaN.Foundation
│   │   │   ├── Core/{EventBus,ServiceLocator,Timers,Ids,Result}
│   │   │   ├── Math/{GeoMath,Units,Tween}
│   │   │   ├── Logging/{ILogger,UnityLogger}
│   │   │   └── Utils/{Collections,Guard}
│   │   ├── Domain/                      asmdef: MaN.Domain
│   │   │   ├── Definitions/{WeaponDefinition,UnitTemplate,ArmyStructureConfig,
│   │   │   │                StrategyDefinition,WeatherProfile,SimulationConfig,
│   │   │   │                ScenarioDefinition,BudgetTable}
│   │   │   ├── Model/{ArmyModel,BrigadeModel,...,WeaponState,PersonnelState}
│   │   │   ├── Services/{IArmyComposer,BudgetValidator,OrderModel,DoctrineModel}
│   │   │   └── Events/{DomainEvents}
│   │   ├── Simulation/                  asmdef: MaN.Simulation
│   │   │   ├── Components/{Position,Velocity,Health,Morale,Cover,Vision,...}
│   │   │   ├── Systems/{Movement,Vision,Combat,Ballistics,Damage,Morale,Supply,
│   │   │   │              FogOfWar,LOD,Orders,Spawner}
│   │   │   ├── Jobs/{LoSJob,BallisticsJob,DetectionJob,MoraleJob,UtilityJob}
│   │   │   ├── Bridge/{SimulationBridge,WorldStateSnapshot}
│   │   │   └── Debug/{SimDebugDrawers}
│   │   ├── AI/                          asmdef: MaN.AI
│   │   │   ├── BehaviorTree/{BTNode,Builders,Blackboard,Leaves,Decorators,Composites}
│   │   │   ├── Utility/{UtilityScorer,Consideration,BehaviorSelector}
│   │   │   ├── Commander/{CommanderAI,StrategicPlan,DecisionLog}
│   │   │   └── Behaviors/{MoveTo,TakeCover,FireAt,Flank,Retreat,...}
│   │   ├── Advisor/                     asmdef: MaN.Advisor
│   │   │   ├── Contracts/{IAdvisor,LLMRequest,LLMResponse,Dtos}
│   │   │   ├── Offline/{InfluenceMapAnalyzer,GapDetector,ThreatAnalyzer,
│   │   │   │             LocalAdvisor}
│   │   │   ├── Llm/{LLMClientBase,OpenAiCompatibleClient,PromptBuilder,
│   │   │   │        ResponseParser,SchemaValidator}
│   │   │   └── Integration/{AdvisorService,RecommendationToOrders}
│   │   ├── Gameplay/                    asmdef: MaN.Gameplay
│   │   │   ├── Camera/{RtsCameraRig,FieldCameraRig,CameraModeController}
│   │   │   ├── Selection/{SelectionService,UnitSelection}
│   │   │   ├── Orders/{OrderComposer,WaypointController}
│   │   │   ├── Setup/{SetupWizardController,BudgetPresenter,DeploymentController}
│   │   │   ├── Replay/{ReplayRecorder,ReplayPlayer,DeterministicRng}
│   │   │   └── Audio/{SpatialAudioService,AudioMixerController}
│   │   ├── Presentation/                asmdef: MaN.Presentation
│   │   │   ├── Rendering/{UnitRenderer,LodGroupBridge,TracerRenderer}
│   │   │   ├── Effects/{VfxSpawner,ExplosionVfx,SmokeVolume}
│   │   │   └── Environment/{DayNightCycle,WeatherController}
│   │   ├── UI/                          asmdef: MaN.UI
│   │   │   ├── Views/{MainMenuView,SetupView,BattleHudView,AdvisorView,AarView}
│   │   │   ├── ViewModels/{...}
│   │   │   ├── Components/{UnitTreeItem,NatoSymbol,Minimap,MoraleBar}
│   │   │   └── Binding/{ViewModelBinder}
│   │   ├── Map/                         asmdef: MaN.Map
│   │   │   ├── Providers/{IMapTileProvider,OpenStreetMapProvider,CesiumProvider,
│   │   │   │              GoogleTilesProvider,OfflineProvider}
│   │   │   ├── Georeference/{Wgs84ToEnu,MapAnchor,FloatingOrigin}
│   │   │   ├── Terrain/{DemImporter,HeightmapBuilder,TerrainStreamer}
│   │   │   ├── Buildings/{OsmBuildingParser,BuildingGenerator,OccupancyGrid}
│   │   │   └── Navigation/{RuntimeNavMeshBuilder,NavMeshSampler}
│   │   ├── Persistence/                 asmdef: MaN.Persistence
│   │   │   ├── SaveLoad/{SaveService,ISaveRepository,JsonSaveRepository}
│   │   │   ├── ScenarioIO/{ScenarioSerializer}
│   │   │   └── Migrations/{SaveMigrator}
│   │   ├── Editor/                      asmdef: MaN.Editor (Editor only)
│   │   │   ├── Inspectors/{WeaponDefinitionEditor,ArmyStructureEditor}
│   │   │   ├── Tools/{ScenarioBuilderWindow,BalanceReportWindow,DataValidator}
│   │   │   └── Build/{BuildScript}
│   │   └── Boot/                        asmdef: MaN.Boot
│   │       ├── AppBoot.cs
│   │       ├── ServicesInstaller.cs
│   │       └── GameClock.cs
│   ├── Tests/
│   │   ├── EditMode/                    asmdef: MaN.Tests.EditMode
│   │   ├── PlayMode/                    asmdef: MaN.Tests.PlayMode
│   │   └── Performance/                 asmdef: MaN.Tests.Perf
│   ├── StreamingAssets/
│   │   ├── Scenarios/*.json
│   │   ├── Dem/*.bin
│   │   └── Config/secrets.example.json  ← (secrets.json الحقيقي مستثنى من Git)
│   └── ThirdParty/                      أصول خارجية بتراخيص موثقة
├── Packages/manifest.json
├── ProjectSettings/
└── docs/ → (يشير إلى مستندات الجذر)
```

### 4.1 قواعد صارمة للمجلدات
- **لا سكربت في `Assets/` جذريًا** — كل كود في `Assets/Code/<Layer>`.
- **`ThirdParty/`** للأصول الخارجية فقط، مع `LICENSE` لكل أصل.
- **`Tests/`** مرآة للطبقات، كل asmdef له اختبارات.
- **لا `Resources.Load`** — استخدم Addressables أو المراجع المباشرة.

---

## 5. Assemblies (مخطط التجميع)

| Assembly | يعتمد على | الغرض |
|---|---|---|
| `MaN.Foundation` | Unity Core only | EventBus، GeoMath، Logging، Utils |
| `MaN.Domain` | Foundation | التعريفات (SO)، نماذج البيانات، الخدمات النقية، قواعد الميزانية |
| `MaN.Simulation` | Foundation, Domain, Unity.Entities, Unity.Collections, Unity.Mathematics, Unity.Burst | ECS components/systems/jobs |
| `MaN.AI` | Foundation, Domain, Simulation (read-only) | BT، Utility، Commander |
| `MaN.Advisor` | Foundation, Domain, Newtonsoft.Json | IAdvisor، Offline، LLM client |
| `MaN.Map` | Foundation, Domain, Cesium, Unity.AI.Navigation, Addressables | الخرائط، Georeference، Terrain، NavMesh |
| `MaN.Gameplay` | Foundation, Domain, Simulation, AI, Map, InputSystem, Cinemachine | كاميرات، تحديد، أوامر، Replay، صوت |
| `MaN.Presentation` | Foundation, Simulation (read), Entities.Graphics | عرض، VFX، طقس |
| `MaN.UI` | Foundation, Domain, Gameplay, Advisor, UI Toolkit | واجهة |
| `MaN.Persistence` | Foundation, Domain, Newtonsoft.Json | حفظ/تحميل/سيناريوهات |
| `MaN.Boot` | كل ما سبق | تركيب الخدمات، دورة اللعبة |
| `MaN.Editor` (Editor) | كل ما سبق | أدوات المحرر |
| `MaN.Tests.*` | كل ما سبق | اختبارات |

> **`MaN.Advisor` لا يعتمد على `MaN.Simulation` مباشرة** — يستقبل `BattleStateSnapshot` (DTO نقي). هذا يسمح باختبار المستشار مع JSON ثابت بدون فتح Unity.

### 5.1 أنماط asmdef المرجعية
```json
// Assets/Code/Foundation/MaN.Foundation.asmdef
{
  "name": "MaN.Foundation",
  "rootNamespace": "MaN.Foundation",
  "references": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```
```json
// Assets/Code/Simulation/MaN.Simulation.asmdef
{
  "name": "MaN.Simulation",
  "rootNamespace": "MaN.Simulation",
  "references": [
    "MaN.Foundation", "MaN.Domain",
    "Unity.Entities", "Unity.Collections", "Unity.Mathematics", "Unity.Burst"
  ],
  "autoReferenced": false,
  "allowUnsafeCode": false
}
```

---

## 6. الأنماط الأساسية وعقود الواجهات

### 6.1 Event Bus (مزدوج: C# + NativeQueue)
```csharp
namespace MaN.Foundation.Core
{
    public interface IEventBus
    {
        void Publish<T>(in T evt) where T : struct;
        IDisposable Subscribe<T>(Action<T> handler) where T : struct;
        void Clear();
    }

    public sealed class EventBus : IEventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new();

        public void Publish<T>(in T evt) where T : struct
        {
            if (_handlers.TryGetValue(typeof(T), out var d))
                ((Action<T>)d)?.Invoke(evt); // copy for struct-closure
        }

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct
        {
            _handlers.TryGetValue(typeof(T), out var existing);
            _handlers[typeof(T)] = existing == null
                ? handler
                : Delegate.Combine(existing, handler);
            return new Subscription(() =>
            {
                var combined = Delegate.Remove(_handlers[typeof(T)], handler);
                if (combined == null) _handlers.Remove(typeof(T));
                else _handlers[typeof(T)] = combined;
            });
        }

        public void Clear() => _handlers.Clear();

        private sealed class Subscription : IDisposable
        {
            private readonly Action _dispose;
            public Subscription(Action dispose) => _dispose = dispose;
            public void Dispose() => _dispose();
        }
    }
}
```
> **داخل ECS:** لا نستخدم `EventBus` (ليس thread-safe). بدلًا من ذلك `NativeQueue<TEvent>.ParallelWriter` لكل نظام، ويُستنزف في بداية الـ tick التالي على الـ main thread إلى `EventBus`. **قاعدة:** ECS → C# أحداث عبر `SimulationBridge` فقط.

### 6.2 الخدمات (Composition Root)
- **بدون DI framework** (لتفادي تبعية ثقيلة): تركيب يدوي في `ServicesInstaller`:
```csharp
public static class ServicesInstaller
{
    public static ServiceLocator Install(AppConfig config, ISecretProvider secrets)
    {
        var services = new ServiceLocator();
        var bus = new EventBus();
        services.Register<IEventBus>(bus);
        services.Register<ISecretProvider>(secrets);
        services.Register<IAdvisor>(config.AdvisorMode == AdvisorMode.Llm
            ? new LlmAdvisor(new OpenAiCompatibleClient(config.Llm, secrets), new PromptBuilder(), new ResponseParser())
            : new LocalAdvisor(new InfluenceMapAnalyzer()));
        // ... بقية الخدمات
        return services;
    }
}
```
- `ServiceLocator` **يُستخدم فقط في Boot وComposition Root**. الأنظمة تستقبل تبعياتها عبر constructor أو `[Inject]`-يدوي — لا `FindObjectOfType` أبدًا.

### 6.3 عقود الخدمات الخارجية
```csharp
public interface IMapTileProvider
{
    string DisplayName { get; }
    Task<Texture2D> GetSatelliteTileAsync(TileKey key, CancellationToken ct);
    Task<Texture2D> GetRoadTileAsync(TileKey key, CancellationToken ct);
}

public interface IAdvisor
{
    AdvisorMode Mode { get; }
    Task<AdvisorResponse> AnalyzeAsync(BattleStateSnapshot snapshot, CancellationToken ct);
}

public interface ILLMClient
{
    Task<string> CompleteJsonAsync(string systemPrompt, string userJson, CancellationToken ct);
}

public interface ISecretProvider
{
    string GetSecret(string key);
    bool HasSecret(string key);
}

public interface IGameClock
{
    long Tick { get; }
    float TickDelta { get; }
    double ElapsedSeconds { get; }
}
```
كل عقد له **تنفيذ إنتاجي + تنفيذ Fake للاختبار**.

### 6.4 ScriptableObject Definitions — المخططات الأساسية
| Definition | الحقول الرئيسية | المستخدم في |
|---|---|---|
| `WeaponDefinition` | Range, Damage, Accuracy, FireRate, Penetration, Weight, MuzzleVelocity, AmmoType, Suppression, ReloadTime | Simulation |
| `UnitTemplate` | Echelon, Role, Personnel, LightWeapons[], HeavyWeapons[], BaseMorale, Training, Speed | Domain/Setup |
| `ArmyStructureConfig` | Min/Max Brigades, Battalions, Companies, Platoons | Setup |
| `StrategyDefinition` | StrategyType, OrderTemplate[], UtilityWeights[], RiskProfile | AI/Commander |
| `WeatherProfile` | VisibilityMultiplier, MovementMultiplier, MoraleDelta, WindRange | Simulation |
| `BudgetTable` | CostPerItem[] | Setup |
| `SimulationConfig` | كل الثوابت (Gravity, TickRate, ...) | كل الأنظمة |
| `ScenarioDefinition` | Map, Environment, Armies[], VictoryConditions[] | Setup/Boot |

> **كل Definition يحمل `[SerializeField] int _schemaVersion`** ويُتحقق منه عند التحميل. تغيير الحقول يتطلب Migration.

### 6.5 نموذج الأوامر (Orders)
```csharp
public enum OrderType { Move, Attack, Defend, Retreat, Reinforce, Recon, Bombard, Hold }

public readonly struct Order
{
    public readonly OrderType Type;
    public readonly Entity TargetUnit;   // أو Entity.Null
    public readonly float2 TargetPositionEnu;
    public readonly FormationType Formation;
    public readonly byte Priority;
    public readonly long IssuedTick;
    public readonly long EffectiveTick;  // بعد التأخير
    public readonly Entity Issuer;
}
```
- الأوامر تُوضع في `NativeQueue<Order>` من طبقة Gameplay.
- `OrderDispatchSystem` يوزّعها على الوحدات عند بلوغ `EffectiveTick` (تحقق من الاتصال).
- كل أمر يُسجَّل في `DecisionLog` (للـ AAR).

---

## 7. بنية ECS (Simulation)

### 7.1 المكونات (مرجعية — التفاصيل في المرحلة 4/5)
| المكوّن | الحجم | الغرض |
|---|---|---|
| `UnitId` | 8B | معرف ثابت |
| `UnitEchelon` | 1B | مستوى القيادة |
| `UnitRole` | 1B | مشاة/مدرعات/... |
| `LocalTransform` (ECS) | 32B | موقع/دوران |
| `Movement` | 12B | سرعة/مسار |
| `Health` | 4B | صحة (0–100) |
| `MoraleState` | 8B | معنويات + تماسك |
| `SupplyState` | 12B | ذخيرة/وقود |
| `CombatState` | 16B | هدف/سلاح/إعادة تلقيم |
| `VisionState` | 16B | مدى/كشف |
| `CoverState` | 8B | قناع 8 اتجاهات |
| `OrderState` | 24B | أمر حالي + تبويب |
| `SimulationLevel` | 1B | L0–L3 |
| `FactionId` | 1B | ودّي/عدو |
| `FogCellIndex` | 4B | خلية ضباب الحرب |

> **الحجم مهم:** 2000 وحدة × ~150B = 300KB → يناسب Cache. نتجنّب `DynamicBuffer` إلا للضرورة.

### 7.2 مجموعات الأنظمة وترتيب التنفيذ
```
SimulationSystemGroup (FixedStep 20Hz)
├── CommandGroup
│   ├── OrderDispatchSystem         (يقرأ OrderQueue → يفعّل الأوامر)
│   └── DoctrineSystem              (أوامر افتراضية عند فقد الاتصال)
├── PerceptionGroup
│   ├── SimulationLodSystem         (يبني buckets حسب المسافة)
│   ├── VisionRangeSystem          (يحسب المدى الفعلي حسب الطقس/الليل)
│   ├── LineOfSightSystem          (DDA Jobs)
│   ├── DetectionSystem            (تراكم الكشف)
│   └── FogOfWarSystem             (تحديث شبكة الضباب)
├── DecisionGroup
│   ├── UtilityScoringSystem       (اختيار السلوك)
│   ├── BehaviorTreeTickSystem     (يشغّل BT للوحدات القريبة)
│   └── CommanderTickSystem        (كل 5 ثوانٍ)
├── ActionGroup
│   ├── MovementSystem             (Steering + NavMeshSampler)
│   ├── CombatSystem               (الأهداف، إطلاق)
│   ├── BallisticsSystem           (Projectile integration)
│   ├── ExplosionSystem            (شظايا/دوائر ضرر)
│   └── MedicalSystem              (جرحى/إخلاء)
├── SupportGroup
│   ├── MoraleSystem
│   ├── CohesionSystem
│   ├── SupplySystem
│   └── CommsSystem                (تأخير/فقدان)
└── OutputGroup
    ├── GroupStateAggregator       (يجمع حالة السرية/الكتيبة)
    ├── EventFlushSystem           (NativeQueue → EventBus)
    └── ReplayRecordSystem         (كتابة الأحداث)
```

### 7.3 ملاحظات Burst/Jobs
- **كل Job** يحمل `[BurstCompile]` ويستخدم `NativeArray` فقط.
- **LoS Job:** `IJobParallelFor` على الأهداف، DDA على heightmap.
- **Utility Job:** `IJobParallelFor` على الوحدات، يقرأ عوامل ويحسب أوزان.
- **Ballistics Job:** `IJobParallelFor` على المقذوفات، تكامل 1–4 خطوات/إطار لكل مقذوف.
- **Safety:** لا `NativeArray` مشترك بين Jobs متوازية بدون `NativeDisableParallelForRestriction` مع فصل النطاقات.
- **Chunk layout:** نستخدم `IJobEntity` (Entities 1.x) حيث ممكن لتحسين الـ chunk iteration.

### 7.4 البديل التقليدي (MonoBehaviour + Jobs + Burst)
إذا فشل DOTS لأي سبب (منحنى تعلّم، مشاكل إصدار)، البديل:
- كل **فصيل** = `MonoBehaviour` واحد يدير 30–40 جنديًا (لا واحد لكل جندي).
- الحركة والبالستيات والرؤية = `IJobParallelFor` على `NativeArray<UnitRuntime>`.
- العرض = `Graphics.DrawMeshInstanced` أو `GPU Instancer`.
- **القيود:** تكلفة `GameObject` × 2000 عالية، إدارة الذاكرة أصعب، لا يوجد `Entities Graphics`.
- **الخلاصة:** يصلح لـ ≤ 800 وحدة بجودة مقبولة. سنوثّق فرعًا بديلًا في المرحلة 4 إذا لزم. **الافتراضي: DOTS.**

### 7.5 الجسر (SimulationBridge)
```csharp
public sealed class SimulationBridge : MonoBehaviour
{
    [SerializeField] private WorldAuthoring _world;
    private EntityManager _em;
    private EntityQuery _unitQuery;

    public void Initialize(World world) { /* query setup */ }

    public WorldStateSnapshot CaptureSnapshot()
    {
        // يقرأ المكونات ويبني DTO بسيطًا لـ UI/Advisor/Replay
    }

    public void PushOrders(ReadOnlySpan<Order> orders) { /* إلى OrderQueue */ }
}
```
- **اتجاه واحد:** ECS → Snapshot → UI. الأوامر → OrderQueue → ECS.
- لا نكشف `Entity` خارج المحاكاة إلا كمعرّف (`UnitId`).

---

## 8. بنية AI

### 8.1 Behavior Tree (تنفيذ خفيف مخصص)
- **لماذا لا نستخدم مكتبة خارجية؟** تحكم كامل في الأداء، لا تبعيات، دعم Burst لاحقًا.
- العقد: `BTNode` abstract (Tick/Abort)، Composites (Selector/Sequence/Parallel)، Decorators (Cooldown/Condition/Inverter/Probability)، Leaves (Actions/Conditions).
- **Blackboard** لكل فصيل/وحدة (Dictionary خفيف + Strongly-typed facade).
- **مثال شجرة سرية مشاة (Selector):**
```
Root (Selector)
├── [Sequence] إذا (LowHealth || LowAmmo) → RetreatToCover → RequestResupply
├── [Sequence] إذا (UnderFire && NoCoverInThreatDir) → FindCover → MoveToCover
├── [Sequence] إذا (EnemyConfirmedInRange) → SuppressOrEngage → ReloadIfNeeded
├── [Sequence] إذا (OrderAttack) → AdvanceToObjective → EngageOnContact
└── [Parallel] HoldPosition + Observe + ReportContact
```

### 8.2 Utility AI
- `Consideration` = دالة (ينتج [0,1]) + Curve + Weight.
- `UtilityScorer` يحسب لكل سلوك، يختار الأعلى.
- **منع الرفرفة:** عتبة تغيير 0.15 + Cooldown 1s.

### 8.3 القائد العام
- **المدخلات:** `OperationalSnapshot` (قوة نسبية، معنويات، إمداد، تقدم).
- **المخرجات:** أوامر مستوى كتيبة/لواء + إعادة تقييم كل 30–60 ثانية.
- **جدول القرار** لكل استراتيجية (مرجعية في GDD §5).
- **DecisionLog:** كل قرار + سببه — يُستخدم في AAR.

---

## 9. مستشار LLM (Architecture)

### 9.1 المكونات
```
AdvisorService (Gameplay)
 ├── StateSummarizer: WorldStateSnapshot → BattleStateSummary (JSON مطابق للمخطط)
 ├── IAdvisor:
 │    ├── LocalAdvisor (Offline): InfluenceMapAnalyzer + GapDetector + ThreatAnalyzer
 │    └── LlmAdvisor: PromptBuilder → ILLMClient → ResponseParser → SchemaValidator
 ├── RecommendationStore: التوصيات المعلّقة + حالة القبول
 └── RecommendationToOrders: تحويل توصية مقبولة → Order[]
```

### 9.2 الأمان والموثوقية
- **Schema Validation:** استخدام `Newtonsoft.Json.Schema` (أو تحقق يدوي صارم) ضد `llm-response.schema.json`.
- **Whitelist:** `action` يجب أن يكون من القائمة؛ `units` يجب أن تكون معرفات موجودة؛ المواقع داخل حدود الخريطة.
- **Rate limiting:** حد أقصى طلب/دقيقة + احترام 429 + backoff.
- **Timeouts:** 10 ثوانٍ افتراضيًا؛ عند الفشل → LocalAdvisor.
- **لا تنفيذ تلقائي:** التوصية تحتاج قبول اللاعب (زر "نفّذ") — قرار تصميمي صارم.
- **الخصوصية:** لا نرسل سوى الحالة المشتقة؛ خيار تعطيل كامل.
- **التنسيق:** `temperature=0.2`, `response_format=json_object` حيث يدعم المزود.

### 9.3 الوضع Offline (LocalAdvisor)
- **Influence Maps:** شبكة 64×64 لكل جيش، تتراكم فيها "النفوذ" من الوحدات (وزن حسب القوة والمدى).
- **كشف الثغرات:** فجوات > 300م بين وحدات متجاورة، أجنحة بلا احتياطي، وحدات معزولة.
- **التهديدات:** مناطق تحت سيطرة نيران العدو (range × accuracy).
- **التوصيات:** قواعد if-then مصاغة بنفس البنية (VUL/REC) — تعمل بدون إنترنت.

---

## 10. الخرائط والجيومكانيكا (Map Pipeline)

### 10.1 خط الأنابيب
```
[اختيار الساحة Lat/Lon] → [CesiumGeoreference Origin] → [تحميل التضاريس (DEM)]
→ [بناء Heightmap NativeArray] → [تحميل/توليد المباني (OSM)]
→ [بناء OccupancyGrid] → [Runtime NavMesh] → [Streaming Cells]
```

### 10.2 تحويل الإحداثيات (GeoMath)
- **WGS84 → ECEF** (GeodeticToEcef).
- **ECEF → ENU** (East-North-Up) حول أصل المعركة (`MapAnchor`).
- **Unity:** `X = East`, `Y = Up (Alt)`, `Z = North`. (نستخدم نظام ENU، وليس نظام Cesium الداخلي، داخل منطق اللعبة.)
- **Floating Origin:** عند ابتعاد الكاميرا > 2 كم عن الأصل، نُعيد تمركز العالم (نقل كل الكيانات) لمنع انحراف الفاصلة العائمة.
- **الدقة:** double للإحداثيات الجغرافية، float للمواقع المحلية.

### 10.3 مزودو الخرائط خلف `IMapTileProvider`
| المزود | الاستخدام | ملاحظات |
|---|---|---|
| `OpenStreetMapProvider` | افتراضي | OSM tiles + إسناد ODbL |
| `CesiumProvider` | تضاريس/3D Tiles عبر Cesium ion | يحتاج token |
| `GoogleTilesProvider` | خيار اختياري | قيود EEA/شروط Google (وثيقة الامتثال) |
| `OfflineProvider` | بيانات محلية | DEM + صور محزّمة مسبقًا |

### 10.3.1 الساحات اليمنية (ADR-006) — إعداد MapAnchor
| الساحة | Lat | Lon | Heading | SizeKm | الطابع |
|---|---|---|---|---|---|
| **الحديدة** (افتراضي للمرحلة 1) | 14.7950 | 42.9530 | 0 | 8×8 | ساحلي/حضري، ميناء، كثبان |
| **تعز** | 13.5790 | 44.0200 | 0 | 7×7 | جبلي، مضايق، قرى |
| **مأرب/الجوف** | 15.4700 | 45.3300 | 0 | 10×10 | صحراوي، كثبان، طرق طويلة |
- **لا hardcode:** `MapAnchor` ScriptableObject/JSON يحمل (lat, lon, headingDeg, sizeKm, provider).
- **التبديل بين الساحات** = تغيير asset واحد، دون تعديل كود أو مشهد.
- **البيانات:** OSM + Copernicus DEM GLO-30. الحدود البحرية تُعالج بـ WaterMask (لا NavMesh فوق الماء).
- **لاحظ:** الحديدة ساحلية → يجب معالجة ارتفاع مستوى البحر (0m) والمدى المائي، وتعطيل الـ physics تحت الماء.

### 10.4 التضاريس
- **DEM:** Copernicus GLO-30 (30م) أو SRTM (30م). تُحمَّل كـ `.raw`/`.bin` وتُبنى `NativeArray<float>`.
- **Heightmap Unity Terrain:** تُبنى ديناميكيًا (512–2048 دقة) مع `TerrainData.SetHeightsDelayLOD`.
- **Colliders:** MeshCollider للمنطقة القريبة فقط + Heightmap collision للبعيد.
- **Streaming:** 5×5 كم مقسمة إلى 5×5 خلايا (1 كم²) — تُحمَّل حسب مسافة الكاميرا.

### 10.5 الملاحة (NavMesh)
- **Runtime NavMesh:** `NavMeshSurface.BuildNavMesh()` بعد تحميل التضاريس والمباني، في coroutine مع شاشة تحميل.
- **تحديث جزئي:** عند تدمير مباني/حفر خنادق → إعادة بناء `NavMeshSurface` للخلايا المتأثرة (NavMeshBuilder.UpdateNavMeshDataAsync).
- **مشاة:** NavMesh العادي.
- **مركبات:** NavMesh منفصل بـ agent radius أكبر + طبقات أرض (Terrain Layers) لأوزان التكلفة.
- **طيران/مروحيات:** حركة مباشرة (استيفاء) بدون NavMesh.

### 10.6 المباني من OSM
- `OsmBuildingParser`: يقرأ `.osm`/GeoJSON المباني داخل حدود المعركة.
- `BuildingGenerator`: يبني مباني إجرائية (Extruded footprint + أسطح) مع LOD (Box للبعيد، Details للقريب).
- `OccupancyGrid`: شبكة 256×256 تخزّن "مغطى/غير مغطى" وارتفاع العقبة — تُستخدم لـ LoS والغطاء بدل Raycasts.

---

## 11. الواجهة (UI Toolkit)

### 11.1 البنية
- **UIDocument** لكل شاشة + `PanelSettings` مشترك.
- **View** (MonoBehaviour) يربط UXML/USS بالبيانات.
- **ViewModel** (C# نقي) يبني الحالة من `WorldStateSnapshot` (لا منطق في View).
- **Binding:** اشتراك على EventBus + تحديث عند 10Hz (وليس كل frame) لتوفير المعالج.

### 11.2 الشاشات (UXML)
`MainMenu.uxml`، `SetupWizard.uxml`، `BattleHud.uxml`، `UnitPanel.uxml`، `AdvisorPanel.uxml`، `AarScreen.uxml`، `Settings.uxml`.

### 11.3 دعم RTL
- `PanelSettings` + USS: `direction: rtl;` عند اللغة العربية.
- **الخط:** Noto Sans Arabic (SIL OFL).
- **الأرقام:** أرقام غربية افتراضيًا (تكتيكي)، مع خيار هندية.
- **الرموز (NATO):** تُرسم كـ `VisualElement` مخصص (`NatoSymbolElement`) بـ `generateVisualContent` — ليس صورًا، بل هندسة متجهة (قابل للتكبير بدون فقدان).

### 11.4 Overlay للخريطة (التوصيات)
- **World-space markers:** `UIDocument` في `ScreenSpaceOverlay` + تحويل `WorldToScreenPoint` للأسهم.
- **مناطق مظللة:** Decal/Projector على الخريطة (ليس UI).
- **ملاحظة أداء:** لا ننشئ عنصر UI لكل جندي — فقط للوحدات المحددة/المهمة.

---

## 12. الأداء (Performance Budget)

### 12.1 ميزانية الإطار (60 FPS = 16.6ms)
| النظام | الميزانية | ملاحظات |
|---|---|---|
| Simulation (20Hz, 2000 وحدة) | 4.0 ms/إطار متوسط | 8ms لكل tick كحد أقصى |
| Rendering (Entities Graphics + Instancing) | 5.0 ms | |
| Physics (محدود: قريب فقط) | 1.5 ms | |
| AI (BT/Utility) | 1.5 ms | |
| UI + Overlays | 1.0 ms | |
| Audio | 0.5 ms | |
| احتياطي | 3.1 ms | |

### 12.2 أهداف القياس
| المقياس | الهدف |
|---|---|
| FPS (RTX 3060, 1080p, 2000 وحدة) | ≥ 60 |
| Draw Calls | < 1,500 (بـ SRP Batcher + Instancing) |
| Tris | < 6M |
| GC Alloc/frame | 0 B في الحالة المستقرة |
| الذاكرة | < 4 GB |
| وقت تحميل الخريطة (5×5 كم) | < 30 ثانية |
| زمن استجابة الأمر (بدون تأخير قيادة) | < 100 ms |

### 12.3 استراتيجيات التحسين
1. **Entities Graphics + GPU Instancing** للأفراد والمركبات.
2. **LOD هندسي** (LOD0/1/2/Impostor) + **Simulation LOD** (L0–L3).
3. **Occlusion Culling** (Baked للأصول الثابتة + Runtime للخريطة).
4. **SRP Batcher** + Material Property Blocks.
5. **Object Pooling** للمؤثرات والمقذوفات والشظايا.
6. **Burst + Jobs** في كل شيء كثيف.
7. **Streaming للخريطة** (Addressables + churn management).
8. **إدارة ذاكرة NativeArray** بمُخصصات مناسبة (`Allocator.TempJob` / `Persistent`).
9. **تقليل SetPass Calls** بمشاركة materiales.
10. **قفل الإطارات** (Frame Pacing) وتجنّب VSync غير الضروري في القياس.

### 12.4 خطة القياس (Profiling)
- **Unity Profiler** + **Profile Analyzer** + **Memory Profiler**.
- **Entities Debugger** (Window → Entities → Hierarchy) لعدد الكيانات/الأنظمة.
- **Burst Inspector** للتحقق من التجميع.
- **اختبارات أداء آلية** (`Performance` tests) على سيناريو 2000 وحدة.
- **سجلات:** نحتفظ بملفات `.raw`/تقارير في `docs/99-Production/perf/`.

---

## 13. الحفظ والإعادة (Persistence & Replay)

### 13.1 الحفظ
- **JSON** عبر Newtonsoft + `schemaVersion` + `SaveMigrator`.
- **الموقع:** `Application.persistentDataPath/Saves/<saveId>.json`.
- **محتوى:** `savegame.schema.json` (السيناريو، حالة الوحدات، اللاعب، المستشار، checksum).
- **الحماية:** checksum SHA-256 + رفض الملفات المعدّلة (اختياري). لا تشفير (ليس ضروريًا).

### 13.2 الإعادة
- **Fixed tick 20Hz** + RNG مبذور لكل نظام.
- **سجل أحداث** (`replay.schema.json`) + snapshots كل 10 ثوانٍ.
- **التحقق:** checksum كل 200 tick؛ عند الانحراف → نستخدم snapshot أقرب.
- **إعادة البناء:** `ReplayPlayer` يستهلك الأحداث ويغذّي المحاكاة بنفس الخطوات.
- **عناصر التحكم:** تشغيل/إيقاف/سرعة/تنقل/كاميرا حرة.

---

## 14. الاختبارات (Testing)

| المستوى | الأداة | أمثلة |
|---|---|---|
| **Unit (EditMode)** | NUnit | GeoMath، BudgetValidator، SchemaValidator، BT nodes |
| **Integration (PlayMode)** | NUnit + UnityTest | Spawn 100 units → tick 100 → assert no NaN, morale bounds |
| **Performance** | test-framework.performance | 2000 units < 8ms/tick |
| **Determinism** | Golden replay | نفس السيناريو + seed → نفس checksums |
| **Statistical parity** | Monte-Carlo | L2/L3 معدل خسائر ≈ L0/L1 ± 15% |
| **LLM contract** | JSON schema fixtures | ردود صحيحة/خاطئة → صحيح يمر، خاطئ يرفض |
| **UI smoke** | PlayMode | فتح كل شاشة، لا أخطاء في Console |

> **بوابة الجودة:** لا تُدمج مرحلة بدون اختبارات خضراء + تقرير أداء.

---

## 15. البناء والنشر (Build & CI)

- **IL2CPP** (x64) للـ Release. Mono للتطوير.
- **Build Profiles:** Dev (Debug symbols, Profiler) / Release (IL2CPP, LTO, stripping medium).
- **Addressables:** مجموعات `Map`, `Units`, `Audio`, `UI` — Remote (CDN) للمرحلة 10، Local الآن.
- **الإصدار:** `major.minor.patch+phase` (مثال: `0.5.0+phase5`).
- **CI (مستقبلاً):** GitHub Actions + GameCI (اختبارات + build).
- **التوقيع:** شهادة code-signing للـ Windows Release (اختياري).

---

## 16. الأمان والخصوصية

- **الأسرار:** `StreamingAssets/secrets.json` (مستثنى من Git) + `ISecretProvider` + `.gitignore`.
- **LLM:** لا مفاتيح في العميل النهائي — **وكيل خلفي (proxy)** في الإنتاج التجاري. للاستخدام الشخصي، مفتاح محلي.
- **الشبكة:** HTTPS فقط، تحقق من الشهادات.
- **الملفات:** التحقق من حجم/محتوى ملفات السيناريو قبل التحميل.

---

## 17. المخاطر والتخفيف (Risk Register)

| # | الخطر | الاحتمال | الأثر | التخفيف |
|---|---|---|---|---|
| R1 | حجب Google 3D Tiles في EEA | **مؤكد** | متوسط | المسار المفتوح افتراضي؛ Google اختياري |
| R2 | Cesium ion Community غير تجاري | مؤكد | متوسط | Self-Hosted/بيانات مفتوحة |
| R3 | تعقيد DOTS يقفز بالجدول | متوسط | عالٍ | بدء مبكر (Phase 1) + فروع تعلم + بديل Jobs |
| R4 | أداء 2000 وحدة لا يتحقق | متوسط | عالٍ | Simulation LOD + Instancing + ميزانية صارمة |
| R5 | عدم حتمية Replay | متوسط | متوسط | Fixed tick + seeds + snapshots + checksums |
| R6 | LLM غير موثوق/مكلف | متوسط | متوسط | LocalAdvisor افتراضي + schema + rate limit |
| R7 | إرهاق نطاق المشروع | عالٍ | عالٍ | مراحل صارمة، تعريف "منتهٍ" لكل مرحلة |
| R8 | أصول فنية غير مرخصة | منخفض | عالٍ | `THIRD_PARTY_NOTICES` + مراجعة قبل كل دمج |
| R9 | انحراف شاشة/إحداثيات (floating point) | متوسط | متوسط | Floating origin + double للجغرافيا |
| R10 | أداء NavMesh وقت التشغيل | متوسط | متوسط | بناء async + خلايا + caching |

---

## 18. خريطة المراحل → الأجزاء المعمارية

| المرحلة | Assemblies الرئيسية | المخرجات |
|---|---|---|
| 1 | Map, Boot | Cesium/Provider، Georeference، تحميل 5×5 كم |
| 2 | Domain, Editor | Definitions، ArmyModel، BudgetValidator، أدوات المحرر |
| 3 | Gameplay.Setup, UI | SetupWizard، BudgetPresenter، DeploymentController |
| 4 | Simulation, Gameplay | MovementSystem، NavMesh، كاميرات |
| 5 | Simulation | Vision، Ballistics، Damage، Morale، Supply، Fog |
| 6 | AI | BT، Utility، Commander |
| 7 | Advisor | LocalAdvisor، LLMClient، AdvisorView |
| 8 | UI, Presentation, Gameplay.Audio | HUD، VFX، صوت، دورة ليل/نهار |
| 9 | Gameplay.Replay, Persistence | AAR، Replay، تحسينات أداء |
| 10 | Editor.Build, Boot | Build، توثيق، حزمة |

---

## 19. تعريف "منتهٍ" (Definition of Done) لكل مرحلة
- ✅ الكود يبني بدون أخطاء/تحذيرات جديدة.
- ✅ اختبارات المرحلة خضراء (EditMode + PlayMode).
- ✅ تقرير أداء (إن انطبق) ضمن الميزانية.
- ✅ توثيق مُحدَّث (هذا المستند + GDD عند الحاجة).
- ✅ `THIRD_PARTY_NOTICES.md` محدّث (إن أُضيفت أصول).
- ✅ لا أسرار في Git.
- ✅ عرض توضيحي (Demo scene) قابل للتشغيل.

---

## 20. الملحق أ: `.gitignore` المقترح (لمشروع Unity)
```gitignore
# Unity
[Ll]ibrary/
[Tt]emp/
[Oo]bj/
[Bb]uild/
[Bb]uilds/
[Ll]ogs/
[Uu]ser[Ss]ettings/
[Mm]emoryCaptures/
*.csproj
*.unityproj
*.sln
*.suo
*.user
*.userprefs
*.pidb
*.booproj
*.svd
*.pdb
*.mdb
*.opendb
*.VC.db
sysinfo.txt
*.apk
*.aab
*.unitypackage
*.app

# Secrets
secrets.json
*.secret
.env

# OS
.DS_Store
Thumbs.db

# IDE
.vs/
.idea/
.vscode/
```

---

## 21. الملحق ب: الحزم البديلة/المؤجلة
| الحزمة | الحالة | سبب التأجيل |
|---|---|---|
| Netcode for GameObjects (3.3.0) | مؤجل | Multiplayer خارج نطاق v1 |
| Unity Physics (Havok) | مؤجل | نستخدم Physics للقريب فقط؛ DOTS Physics عند الحاجة |
| Splines (2.x) | اختياري | لمسارات الإمداد/الطيران |
| Timeline | اختياري | لمشاهد AAR السينمائية |
| ML-Agents | ❌ | ليس مناسبًا لمحاكاة حتمية واقعية |

---

## 22. الحواشي
[^u1]: Unity 6.7 LTS — إعلان الإصدار: https://unity.com/blog/unity-6.7-lts-is-now-available
[^u2]: Unity Release Support (6.3 LTS حتى ديسمبر 2027): https://unity.com/releases/unity-6
[^u3]: Needle-mirror — `com.unity.entities@1.5.0` يتطلب Unity ≥ 6000.0 (تم التحقق من package.json)
[^u4]: ECS Samples الرسمي (Unity 6000.2.10f1, entities.graphics 1.4.16, URP 17.2.0): https://github.com/Unity-Technologies/EntityComponentSystemSamples
[^u5]: Cesium for Unity v1.27.0 (2026-12-02، Apache-2.0، Unity 2022.3+): https://github.com/CesiumGS/cesium-unity/releases/tag/v1.27.0
