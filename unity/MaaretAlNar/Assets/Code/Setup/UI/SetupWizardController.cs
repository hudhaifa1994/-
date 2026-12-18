using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Services;
using MaN.Map.Runtime;
using MaN.Setup.Model;
using MaN.Setup.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// متحكّم معالج الإعداد (UI Toolkit) — 6 خطوات + مراجعة.
    ///
    /// نمط التصميم: المتحكم **لا يحتوي منطق اللعبة**. كل القرارات تُخزَّن في
    /// <see cref="SetupState"/> عبر <see cref="SetupSession"/>، والواجهة تعرض فقط.
    /// هذا يسمح باختبار كل المنطق في EditMode بلا واجهة إطلاقًا.
    ///
    /// دورة الحياة:
    ///   Awake → Build UI → GoToStep(0)
    ///   التنقل: Next/Back/StepRail → GoToStep(i)
    ///   البدء: Review → StartBattle → SetupLauncher.EnterBattle(result)
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SetupWizardController : MonoBehaviour
    {
        [Header("المراجع")]
        [SerializeField, Tooltip("سجل الخرائط (MapRegistry) — يُبنى تلقائيًا من Assets/_Project/Data/Map إن تُرك فارغًا.")]
        private MapRegistry _mapRegistry;

        [SerializeField, Tooltip("إعداد الهيكل والميزانية.")]
        private ArmyStructureConfig _structure;

        [Header("البيانات")]
        [SerializeField, Tooltip("ملف UXML. اتركه فارغًا لاستخدام UIDocument المربوط.")]
        private VisualTreeAsset _layout;

        [Header("السلوك")]
        [SerializeField, Tooltip("التنقل التلقائي للخطوة التالية عند اكتمال الخطوة الحالية.")]
        private bool _autoAdvance = false;

        // ── الحالة ──

        private SetupSession _session;
        private int _currentStep;

        // عناصر الواجهة
        private VisualElement _root;
        private Label _subtitle;
        private Label _blueChip;
        private Label _redChip;
        private Label _validationChip;
        private Label _footerMessage;
        private Button _btnBack;
        private Button _btnNext;
        private Button _btnStart;
        private ScrollView _content;
        private readonly List<Button> _stepButtons = new();

        // الصفحات
        private readonly Dictionary<int, ISetupStepPage> _pages = new();

        // ── دورة الحياة ──

        private void Awake()
        {
            var document = GetComponent<UIDocument>();
            if (_layout != null && document != null) document.visualTreeAsset = _layout;

            _session = SetupSession.GetOrCreate();
        }

        private void Start()
        {
            EnsureBindings();
            BuildInterface();
            RegisterPages();
            GoToStep(0);
        }

        private void OnDestroy()
        {
            foreach (var page in _pages.Values)
                page.Detach();
        }

        // ── التهيئة ──

        private void EnsureBindings()
        {
#if UNITY_EDITOR
            if (_mapRegistry == null)
                _mapRegistry = UnityEditor.AssetDatabase.LoadAssetAtPath<MapRegistry>(
                    "Assets/_Project/Data/Map/MapRegistry.asset");

            if (_structure == null)
                _structure = UnityEditor.AssetDatabase.LoadAssetAtPath<ArmyStructureConfig>(
                    "Assets/_Project/Data/Domain/ArmyStructureConfig.asset");
#endif
            _session.Bind(_mapRegistry, _structure);
        }

        private void BuildInterface()
        {
            var document = GetComponent<UIDocument>();
            if (document == null)
            {
                Debug.LogError("[MaN] SetupWizardController يحتاج UIDocument على نفس GameObject.");
                enabled = false;
                return;
            }

            _root = document.rootVisualElement;
            if (_root == null)
            {
                Debug.LogError("[MaN] UIDocument بلا visual tree.");
                enabled = false;
                return;
            }

            _subtitle = _root.Q<Label>("header-subtitle");
            _blueChip = _root.Q<Label>("blue-budget-chip");
            _redChip = _root.Q<Label>("red-budget-chip");
            _validationChip = _root.Q<Label>("validation-chip");
            _footerMessage = _root.Q<Label>("footer-message");
            _btnBack = _root.Q<Button>("btn-back");
            _btnNext = _root.Q<Button>("btn-next");
            _btnStart = _root.Q<Button>("btn-start");
            _content = _root.Q<ScrollView>("content-scroll");

            _btnBack.clicked += OnBackClicked;
            _btnNext.clicked += OnNextClicked;
            _btnStart.clicked += OnStartClicked;

            _stepButtons.Clear();
            for (int i = 0; i <= SetupState.StepCount; i++)
            {
                int index = i;
                var button = _root.Q<Button>($"step-{i}");
                if (button == null) continue;
                button.clicked += () => GoToStep(index);
                _stepButtons.Add(button);
            }

            RefreshHeader();
        }

        private void RegisterPages()
        {
            _pages[0] = new BattlefieldStepPage();
            _pages[1] = new ArmiesStepPage();
            _pages[2] = new BudgetStepPage();
            _pages[3] = new StrategyStepPage();
            _pages[4] = new DeploymentStepPage();
            _pages[5] = new EnvironmentStepPage();
            _pages[6] = new ReviewStepPage();
        }

        // ── التنقل ──

        public void GoToStep(int step)
        {
            if (step < 0 || step > SetupState.StepCount) return;

            if (_pages.TryGetValue(_currentStep, out var oldPage))
                oldPage.Detach();

            _currentStep = step;

            if (_content == null) return;
            _content.Clear();

            if (!_pages.TryGetValue(step, out var page))
            {
                Debug.LogWarning($"[MaN] لا توجد صفحة للخطوة {step}.");
                return;
            }

            var context = new StepContext(this, _session, _content);
            page.Attach(context);

            RefreshHeader();
            RefreshFooter();
        }

        private void OnNextClicked()
        {
            if (!_pages.TryGetValue(_currentStep, out var page)) return;

            if (!page.CanAdvance(out string reason))
            {
                ShowMessage(reason, MessageKind.Error);
                return;
            }

            var context = new StepContext(this, _session, _content);
            page.OnLeaving(context);

            GoToStep(_currentStep + 1);
        }

        private void OnBackClicked() => GoToStep(_currentStep - 1);

        private void OnStartClicked()
        {
            var result = _session.Assemble();

            if (!result.Succeeded)
            {
                ShowMessage(result.Error ?? "تعذّر بناء السيناريو.", MessageKind.Error);
                return;
            }

            if (!string.IsNullOrEmpty(result.Warning))
                ShowMessage(result.Warning, MessageKind.Warning);

            Debug.Log($"[MaN] السيناريو جاهز: {result.Scenario.DisplayName} · " +
                      $"{result.Scenario.FriendlyArmy.PersonnelTotal:N0} ضد {result.Scenario.HostileArmy.PersonnelTotal:N0}");

            SetupLauncher.EnterBattle(result);
        }

        // ── تحديث الواجهة ──

        private void RefreshHeader()
        {
            var state = _session.State;

            if (_subtitle != null)
            {
                string title = _currentStep <= 5
                    ? StepTitle(_currentStep)
                    : "المراجعة والبدء";
                _subtitle.text = $"الخطوة {Math.Min(_currentStep + 1, SetupState.StepCount)} من {SetupState.StepCount} — {title}";
            }

            if (_blueChip != null && state.ArmiesGenerated)
                _blueChip.text = $"{state.BlueArmy.ComputedCost:N0} / {state.BlueBudget:N0}";

            if (_redChip != null && state.ArmiesGenerated)
                _redChip.text = $"{state.RedArmy.ComputedCost:N0} / {state.RedBudget:N0}";

            if (_validationChip != null)
                _validationChip.text = ValidationSummary();

            for (int i = 0; i < _stepButtons.Count; i++)
            {
                _stepButtons[i].RemoveFromClassList("is-current");
                _stepButtons[i].RemoveFromClassList("is-complete");

                if (i == _currentStep) _stepButtons[i].AddToClassList("is-current");
                else if (i < _currentStep) _stepButtons[i].AddToClassList("is-complete");
            }
        }

        private string ValidationSummary()
        {
            var state = _session.State;
            if (!state.ArmiesGenerated) return "غير مولّد";

            var report = new BudgetValidator(_session.Structure)
                .ValidateScenario(state.BlueArmy, state.RedArmy);

            if (report.HasErrors) return "أخطاء";
            return report.HasWarnings ? "تحذيرات" : "سليم ✓";
        }

        private void RefreshFooter()
        {
            if (_btnBack != null) _btnBack.SetEnabled(_currentStep > 0);

            bool isReview = _currentStep == SetupState.StepCount;
            if (_btnNext != null) _btnNext.style.display = isReview ? DisplayStyle.None : DisplayStyle.Flex;
            if (_btnStart != null) _btnStart.style.display = isReview ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static string StepTitle(int step) => step switch
        {
            0 => "الساحة",
            1 => "الجيشان",
            2 => "الميزانية",
            3 => "الاستراتيجية",
            4 => "الانتشار",
            5 => "البيئة",
            _ => "المراجعة"
        };

        public enum MessageKind
        {
            Info,
            Ok,
            Warning,
            Error
        }

        public void ShowMessage(string message, MessageKind kind = MessageKind.Info)
        {
            if (_footerMessage == null) return;

            _footerMessage.text = message ?? "";
            _footerMessage.RemoveFromClassList("is-error");
            _footerMessage.RemoveFromClassList("is-warning");
            _footerMessage.RemoveFromClassList("is-ok");

            switch (kind)
            {
                case MessageKind.Error: _footerMessage.AddToClassList("is-error"); break;
                case MessageKind.Warning: _footerMessage.AddToClassList("is-warning"); break;
                case MessageKind.Ok: _footerMessage.AddToClassList("is-ok"); break;
            }
        }

        /// <summary>تُستدعى من الصفحات بعد أي تعديل لتحديث الرؤوس.</summary>
        public void NotifyStateChanged()
        {
            RefreshHeader();
            SetupLauncher.NotifySetupChanged(_session.State);
        }

        public int CurrentStep => _currentStep;

        /// <summary>يولّد الجيشين الآن (مع رسالة خطأ واضحة).</summary>
        public bool TryGenerate()
        {
            if (_session.TryGenerateArmies()) return true;
            ShowMessage(_session.LastError, MessageKind.Error);
            return false;
        }

        // ── سياق الصفحة ──

        public sealed class StepContext
        {
            public SetupWizardController Controller { get; }
            public SetupSession Session { get; }
            public VisualElement Container { get; }

            public StepContext(SetupWizardController controller, SetupSession session, VisualElement container)
            {
                Controller = controller;
                Session = session;
                Container = container;
            }

            public void Message(string text, MessageKind kind = MessageKind.Info) =>
                Controller.ShowMessage(text, kind);

            public void Changed() => Controller.NotifyStateChanged();
        }

        // ── الصفحات ──

        public interface ISetupStepPage
        {
            void Attach(StepContext context);
            void Detach();
            bool CanAdvance(out string reason);
            void OnLeaving(StepContext context);
        }
    }
}
