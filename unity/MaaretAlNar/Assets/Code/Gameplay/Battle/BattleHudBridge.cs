using System.Text;
using MaN.Domain.Definitions;
using MaN.Gameplay.CameraRig;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// واجهة تجريبية فوق مشهد المعركة (IMGUI) للمرحلة 4:
    ///   - حالة التحميل والتشغيل.
    ///   - عدد المجموعات (أزرق/أحمر).
    ///   - الوقت والـ ticks ومعدل الإطارات.
    ///   - أدوات: تسريع الزمن، إيقاف، تبديل الكاميرا، أمر حركة تجريبي.
    ///
    /// لماذا IMGUI وليس UI Toolkit هنا؟
    ///   - HUD المعركة يحتاج رسمًا كل إطار فوق المشهد — IMGUI أبسط وأسرع للتحقق في المرحلة 4.
    ///   - الواجهة النهائية (المرحلة 8) ستكون UI Toolkit مع ViewModels، وهذا ملف مؤقت صريح.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHudBridge : MonoBehaviour
    {
        [SerializeField] private BattleSceneController _battle;
        [SerializeField] private CameraModeController _cameras;

        [Header("العرض")]
        [SerializeField] private bool _visible = true;
        [SerializeField] private int _fontSize = 13;

        [Header("الأدوات")]
        [SerializeField] private float[] _timeScales = { 1f, 2f, 4f, 8f };

        private int _timeScaleIndex;
        private float _fpsSmoothed = 60f;
        private string _lastOrderLog = "";

        private void Awake()
        {
            _battle ??= FindFirstObjectByType<BattleSceneController>();
            _cameras ??= FindFirstObjectByType<CameraModeController>();
        }

        private void Update()
        {
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            _fpsSmoothed = Mathf.Lerp(_fpsSmoothed, 1f / dt, 0.05f);

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // F3: إظهار/إخفاء
            if (keyboard.f3Key.wasPressedThisFrame) _visible = !_visible;

            // Tab: تبديل الكاميرا (السعة المطلوبة <100ms)
            if (keyboard.tabKey.wasPressedThisFrame && _cameras != null)
            {
                float ms = _cameras.Toggle();
                Debug.Log($"[HUD] تبديل كاميرا في {ms:F2}ms → {CameraModeController.ModeAr(_cameras.CurrentMode)}");
            }

            // مفاتيح 1..4: تسريع الزمن
            if (keyboard.digit1Key.wasPressedThisFrame) SetTimeScale(0);
            if (keyboard.digit2Key.wasPressedThisFrame) SetTimeScale(1);
            if (keyboard.digit3Key.wasPressedThisFrame) SetTimeScale(2);
            if (keyboard.digit4Key.wasPressedThisFrame) SetTimeScale(3);

            // Space: إيقاف/تشغيل
            if (keyboard.spaceKey.wasPressedThisFrame && _battle?.Simulation != null)
            {
                _battle.Simulation.IsRunning = !_battle.Simulation.IsRunning;
                _lastOrderLog = _battle.Simulation.IsRunning ? "استئناف" : "إيقاف مؤقت";
            }

            // M: أمر حركة تجريبي (1000م شمالًا)
            if (keyboard.mKey.wasPressedThisFrame && _battle != null)
            {
                _battle.IssueMoveOrder(new Vector3(1000f, 0f, 1200f), Affiliation.Friendly);
                _lastOrderLog = "أمر حركة: الزرقاء → (1000E, 1200N)";
            }
        }

        private void SetTimeScale(int index)
        {
            if (_battle?.Simulation == null) return;
            if (index < 0 || index >= _timeScales.Length) return;

            _timeScaleIndex = index;
            _battle.Simulation.TimeScale = _timeScales[index];
            _lastOrderLog = $"زمن ×{_timeScales[index]:F0}";
        }

        private void OnGUI()
        {
            if (!_visible) return;

            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = _fontSize,
                richText = true,
                alignment = TextAnchor.UpperRight,
                wordWrap = false
            };

            var sb = new StringBuilder(1024);

            sb.AppendLine("<b>[المرحلة 5] محرك القتال — رؤية · بالستيات · معنويات · إمداد</b>");

            if (_battle == null)
            {
                sb.AppendLine("BattleSceneController غير موجود.");
            }
            else
            {
                sb.AppendLine($"الحالة: {_battle.Status}");

                if (_battle.IsReady)
                {
                    var sim = _battle.Simulation;

                    sb.AppendLine($"مجموعات: <color=#6FA8FF>{CountSide(Affiliation.Friendly)}</color> / " +
                                  $"<color=#FF7B7B>{CountSide(Affiliation.Hostile)}</color>");
                    sb.AppendLine($"ticks: {sim?.TickCount ?? 0} · ×{sim?.TimeScale ?? 1f:F0} · {_fpsSmoothed:F0} FPS");
                    sb.AppendLine($"كاميرا: {(_cameras != null ? CameraModeController.ModeAr(_cameras.CurrentMode) : "—")}" +
                                  $" (تبديل {_cameras?.LastSwitchMilliseconds ?? 0f:F2}ms)");

                    // ── لوحة القتال (المرحلة 5) ──
                    if (_battle.Combat != null)
                    {
                        var summary = _battle.Combat.Summary;

                        sb.AppendLine();
                        sb.AppendLine("<b>القتال</b>");

                        sb.AppendLine($"قوة: <color=#6FA8FF>{summary.FriendlyStrength}</color> / " +
                                      $"<color=#FF7B7B>{summary.HostileStrength}</color>" +
                                      $" · خسائر {summary.FriendlyCasualties}/{summary.HostileCasualties}");

                        sb.AppendLine($"معنويات: <color=#6FA8FF>{summary.FriendlyMorale:F0}</color> / " +
                                      $"<color=#FF7B7B>{summary.HostileMorale:F0}</color>");

                        sb.AppendLine($"وحدات منسحبة: {_battle.Combat.Battle.FriendlyRouted} / " +
                                      $"{_battle.Combat.Battle.HostileRouted}");

                        if (_battle.Combat.IsFinished)
                            sb.AppendLine($"<color=#FFC864><b>{_battle.Combat.StatusLine}</b></color>");
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("<i>Tab كاميرا · 1-4 سرعة · Space إيقاف · M أمر · F3 إخفاء</i>");

            if (!string.IsNullOrEmpty(_lastOrderLog))
                sb.AppendLine($"<color=#FFC864>{_lastOrderLog}</color>");

            string text = sb.ToString();

            var rect = new Rect(
                Screen.width - 520f - 12f,
                12f,
                520f,
                style.CalcHeight(new GUIContent(text), 520f) + 12f);

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            style.normal.textColor = new Color(0.92f, 0.92f, 0.88f);
            GUI.Label(new Rect(rect.x + 8f, rect.y + 4f, rect.width - 16f, rect.height - 8f), text, style);
        }

        private int CountSide(Affiliation side)
        {
            if (_battle == null) return 0;

            int count = 0;
            foreach (var group in _battle.AllGroups)
                if (group != null && group.Side == side) count++;

            return count;
        }
    }
}
