using MaN.Domain.Definitions;
using MaN.Gameplay.Formations;
using UnityEngine;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// يربط <see cref="CombatGroup"/> بتمثيله في المشهد: ينقل الموقع والدوران كل إطار،
    /// ويعرض مؤشرات بسيطة (نقطة فوق المجموعة، لون الجانب).
    ///
    /// لماذا عرض منفصل عن المحاكاة؟ لأن المحاكاة في 20 هرتز، والرسم في معدل الإطارات —
    /// نستخدم interpolation بين آخر موقعين لتفادي الاهتزاز (judder).
    ///
    /// المرحلة 8 ستستبدل المكعّب بشبكة جندي/دبابة حقيقية، وهذا المكوّن يبقى كما هو.
    /// </summary>
    public sealed class CombatGroupView : MonoBehaviour
    {
        private CombatGroup _group;

        private Vector3 _lastPosition;
        private Vector3 _targetPosition;
        private float _lastHeading;
        private float _targetHeading;

        [SerializeField] private float _interpolationSpeed = 18f;

        public CombatGroup Group => _group;

        public void Bind(CombatGroup group)
        {
            _group = group;
            if (_group == null) return;

            _lastPosition = _group.Body.Position;
            _targetPosition = _lastPosition;
            _lastHeading = _group.Body.HeadingDegrees;
            _targetHeading = _lastHeading;

            Apply();
        }

        private void LateUpdate()
        {
            if (_group == null) return;

            // نتبع الحالة الحالية للمحاكاة مع تنعيم
            _targetPosition = _group.Body.Position;
            _targetHeading = _group.Body.HeadingDegrees;

            float t = 1f - Mathf.Exp(-_interpolationSpeed * Time.unscaledDeltaTime);

            transform.localPosition = Vector3.Lerp(transform.localPosition, _targetPosition, t);
            transform.localRotation = Quaternion.Slerp(
                transform.localRotation,
                Quaternion.Euler(0f, _targetHeading, 0f),
                t);
        }

        private void Apply()
        {
            transform.localPosition = _targetPosition;
            transform.localRotation = Quaternion.Euler(0f, _targetHeading, 0f);
        }

        /// <summary>لون الجانب — تُستخدم في المرحلة 8 لتلوين الرموز التكتيكية.</summary>
        public static Color ColorFor(Affiliation side) => side switch
        {
            Affiliation.Friendly => new Color(0.30f, 0.55f, 1.0f),
            Affiliation.Hostile => new Color(0.90f, 0.25f, 0.22f),
            Affiliation.Neutral => new Color(0.55f, 0.62f, 0.35f),
            _ => Color.gray
        };
    }
}
