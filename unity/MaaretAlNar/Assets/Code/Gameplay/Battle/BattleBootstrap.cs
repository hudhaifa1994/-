using UnityEngine;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// يربط مكوّنات المشهد تلقائيًا عند الإقلاع، ويُشغّل حلقة المحاكاة.
    ///
    /// لماذا مكوّن منفصل وليس داخل BattleSceneController؟
    ///   - BattleSceneController يهتم بالتسلسل (تحميل/نشر) — هذا يهتم بالحلقة (كل إطار).
    ///   - الفصل يسمح بتعطيل المحاكاة في الاختبارات دون تعطيل التحميل.
    ///
    /// الترتيب في المشهد (يُنشئه MaN/Phase 4/Build Battle Scene):
    ///   [Battle]   ← BattleSceneController + BattleBootstrap + BattleHudBridge
    ///   [Cameras]  ← RTS + Field + CameraModeController
    ///   [WorldRoot]← Terrain + الوحدات
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class BattleBootstrap : MonoBehaviour
    {
        [SerializeField] private BattleSceneController _battle;

        private void Awake()
        {
            _battle ??= GetComponent<BattleSceneController>();
            if (_battle == null) _battle = FindFirstObjectByType<BattleSceneController>();

            if (_battle == null)
            {
                Debug.LogError("[BattleBootstrap] لا يوجد BattleSceneController — لن تبدأ المحاكاة.");
                enabled = false;
            }
        }

        private void Update()
        {
            var simulation = _battle?.Simulation;
            if (simulation == null) return;

            simulation.Advance(Time.deltaTime);
        }
    }
}
