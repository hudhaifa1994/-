using System;
using MaN.Domain.Definitions;
using MaN.Setup.Model;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MaN.Setup.Services
{
    /// <summary>
    /// جسر عبور من شاشة الإعداد إلى مشهد المعركة.
    ///
    /// المشكلة التي يحلها: Unity يُدمّر كل كائنات المشهد عند LoadScene،
    /// والسيناريو المُولَّد كائن ScriptableObject في الذاكرة.
    /// الحل: حاوية ثابتة (static) تحمل السيناريو + الحالة، ومستمع لحدث تحميل المشهد
    /// يُعيد بناء الجلسة في المشهد الجديد.
    ///
    /// الاستخدام من المرحلة 4:
    ///   var scenario = SetupLauncher.PendingScenario;
    ///   var blueArmy = SetupLauncher.PendingBlueArmy;
    /// </summary>
    public static class SetupLauncher
    {
        public const string DefaultBattleSceneName = "Battle";

        /// <summary>السيناريو المُولَّد الجاهز للتحميل (يمر بين المشاهد).</summary>
        public static ScenarioDefinition PendingScenario { get; private set; }

        /// <summary>حالة الإعداد الكاملة (للاحتياط/التصحيح).</summary>
        public static SetupState PendingState { get; private set; }

        /// <summary>الجيشان المُولَّدان (لا يُعاد توليدهما في المشهد التالي).</summary>
        public static MaN.Domain.Model.ArmyModel PendingBlueArmy { get; private set; }
        public static MaN.Domain.Model.ArmyModel PendingRedArmy { get; private set; }

        /// <summary>هل توجد معركة معلّقة جاهزة للتحميل؟</summary>
        public static bool HasPendingBattle => PendingScenario != null;

        /// <summary>يُرفَع عند تعديل الإعداد (للتحديث المباشر في الواجهة).</summary>
        public static event Action<SetupState> SetupChanged;

        /// <summary>يُرفَع عند بدء تحميل مشهد المعركة.</summary>
        public static event Action<ScenarioDefinition> BattleLaunching;

        private static bool _isLoading;

        /// <summary>
        /// يحوّل نتيجة المعالج إلى معركة معلّقة ويحمّل المشهد.
        /// إن كان المشهد الحالي هو المعركة (نادرًا)، يكتفي بالحفظ.
        /// </summary>
        public static void EnterBattle(ScenarioAssembler.Result result)
        {
            if (result == null || !result.Succeeded || result.Scenario == null)
            {
                Debug.LogError("[MaN] لا يمكن بدء المعركة: نتيجة البناء غير صالحة.");
                return;
            }

            var state = SetupSession.GetOrCreate().State;

            PendingScenario = result.Scenario;
            PendingState = state;
            PendingBlueArmy = state.BlueArmy;
            PendingRedArmy = state.RedArmy;

            BattleLaunching?.Invoke(PendingScenario);

            Debug.Log($"[MaN] بدء: {PendingScenario.DisplayName} — " +
                      $"{PendingScenario.FriendlyArmy.PersonnelTotal:N0} ضد {PendingScenario.HostileArmy.PersonnelTotal:N0}");

            LoadBattleScene();
        }

        /// <summary>يحمّل مشهد المعركة. يفشل بأمان إن لم يكن مضافًا إلى Build Settings.</summary>
        public static void LoadBattleScene(string sceneName = null)
        {
            if (_isLoading) return;
            _isLoading = true;

            string target = string.IsNullOrWhiteSpace(sceneName) ? DefaultBattleSceneName : sceneName;

            try
            {
                if (sceneName == null && !Application.CanStreamedLevelBeLoaded(target))
                {
                    Debug.LogWarning(
                        $"[MaN] المشهد '{target}' غير موجود في Build Settings. " +
                        "أضفه عبر File → Build Settings، أو استخدم Menu: MaN → Phase 3 → Build Setup Scene.");

                    // نواصل في نفس المشهد: المعركة معلّقة ويمكن للمرحلة 4 قراءتها
                    _isLoading = false;
                    return;
                }

                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.LoadScene(target, LoadSceneMode.Single);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MaN] فشل تحميل مشهد المعركة: {ex.Message}");
                SceneManager.sceneLoaded -= OnSceneLoaded;
                _isLoading = false;
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _isLoading = false;

            Debug.Log($"[MaN] حُمّل المشهد '{scene.name}' — المعركة المعلّقة: " +
                      (PendingScenario != null ? PendingScenario.DisplayName : "لا شيء"));
        }

        /// <summary>يُستدعى من المعالج عند أي تعديل — يمرر الحالة للمستمعين.</summary>
        public static void NotifySetupChanged(SetupState state)
        {
            SetupChanged?.Invoke(state);
        }

        /// <summary>يستهلك المعركة المعلّقة (يمنع تسريب الذاكرة بين المشاهد).</summary>
        public static ScenarioDefinition ConsumePendingScenario()
        {
            var scenario = PendingScenario;
            PendingScenario = null;
            return scenario;
        }

        /// <summary>تفريغ كامل (يُستخدم عند العودة للقائمة الرئيسية أو إعادة التشغيل).</summary>
        public static void Clear()
        {
            if (PendingScenario != null)
            {
                // السيناريو كائن مؤقت في الذاكرة (CreateInstance) — لا نُدمّره إن كان أصلًا محفوظًا
                if (string.IsNullOrEmpty(PendingScenario.name) ||
                    !PendingScenario.name.StartsWith("custom-"))
                {
                    UnityEngine.Object.Destroy(PendingScenario);
                }
            }

            PendingScenario = null;
            PendingState = null;
            PendingBlueArmy = null;
            PendingRedArmy = null;
        }

        /// <summary>يُعيد ملخصًا نصيًا للمعركة المعلّقة (للتشخيص).</summary>
        public static string DescribePending()
        {
            if (PendingScenario == null) return "لا توجد معركة معلّقة.";

            return
                $"{PendingScenario.DisplayName}\n" +
                $"الساحة: {PendingScenario.MapAnchor?.DisplayName}\n" +
                $"الزرقاء: {PendingScenario.FriendlyArmy.PersonnelTotal:N0} فرد، {PendingScenario.FriendlyArmy.Strategy}\n" +
                $"الحمراء: {PendingScenario.HostileArmy.PersonnelTotal:N0} فرد، {PendingScenario.HostileArmy.Strategy}\n" +
                $"الطقس: {PendingScenario.Weather} / {PendingScenario.TimeOfDayPreset}";
        }
    }
}
