using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Combat;

namespace MaN.Simulation.Command
{
    /// <summary>
    /// نظام الاتصالات والقيادة (C2).
    ///
    /// الواقع العسكري: الوحدة التي تفقد الاتصال بقائدها **لا تتحول إلى جيش آلي** —
    /// بل تعمل بخططها الأخيرة، ببطء، وبمعنويات أقل. هذا ما يُميّزه هذا النظام:
    ///
    ///   - يحسب «تعريف القيادة»: هل الوحدة تحت قيادة مباشرة، قيادة بالراديو، أم منقطعة؟
    ///   - الأثر: الدقة، المعنويات، سرعة الاستجابة للأوامر.
    ///   - القطع حادث: تدمير مركز قيادة/تشويش/مدى يقطع الاتصال.
    /// </summary>
    public static class CommsSystem
    {
        // ── معاملات المدى (م) ──

        /// <summary>مدى الراديو الكامل (قائد → وحدة).</summary>
        public const float RadioRangeMeters = 5000f;

        /// <summary>مدى الاتصال الصوتي المباشر (قائد ميداني).</summary>
        public const float VoiceRangeMeters = 300f;

        /// <summary>مدى الراديو التشويشي (يُعطّل الاتصال).</summary>
        public const float JammedRangeMeters = 1200f;

        /// <summary>مستوى تعريف القيادة.</summary>
        public enum CommandLevel : byte
        {
            /// <summary>قائد ميداني قريب — استجابة كاملة.</summary>
            Direct = 0,

            /// <summary>قيادة بالراديو — استجابة جيدة مع تأخير.</summary>
            Radio = 1,

            /// <summary>منقطع — يعمل على آخر أمر، بلا تنسيق.</summary>
            Autonomous = 2,

            /// <summary>قيادة مركزية سقطت — كل شيء منقطع.</summary>
            Leaderless = 3
        }

        /// <summary>
        /// يحدد مستوى القيادة للوحدة.
        /// </summary>
        /// <param name="distanceToCommander">المسافة للقائد (م).</param>
        /// <param name="commanderAlive">هل القائد حي؟</param>
        /// <param name="radioOperational">هل الراديو يعمل؟</param>
        /// <param name="jammed">هل هناك تشويش؟</param>
        /// <param name="directVision">هل القائد يري الوحدة؟</param>
        public static CommandLevel Evaluate(
            float distanceToCommander,
            bool commanderAlive,
            bool radioOperational,
            bool jammed,
            bool directVision)
        {
            if (!commanderAlive) return CommandLevel.Leaderless;

            if (directVision && distanceToCommander <= VoiceRangeMeters)
                return CommandLevel.Direct;

            if (!radioOperational) return CommandLevel.Autonomous;

            if (jammed && distanceToCommander < JammedRangeMeters)
                return CommandLevel.Autonomous;

            return distanceToCommander <= RadioRangeMeters
                ? CommandLevel.Radio
                : CommandLevel.Autonomous;
        }

        /// <summary>هل الوحدة متصلة؟ (Direct أو Radio)</summary>
        public static bool IsConnected(CommandLevel level) =>
            level is CommandLevel.Direct or CommandLevel.Radio;

        /// <summary>
        /// معامل تأخير الاستجابة للأوامر (1 = فوري، 2.5 = بطيء جدًا).
        /// </summary>
        public static float ResponseDelayFactor(CommandLevel level) => level switch
        {
            CommandLevel.Direct => 1f,
            CommandLevel.Radio => 1.4f,
            CommandLevel.Autonomous => 2.2f,
            _ => 3f
        };

        /// <summary>معامل دقة النيران بسبب القيادة (توجيه النيران).</summary>
        public static float AccuracyFactor(CommandLevel level) => level switch
        {
            CommandLevel.Direct => 1f,
            CommandLevel.Radio => 0.92f,
            CommandLevel.Autonomous => 0.78f,
            _ => 0.65f
        };

        /// <summary>انحراف المعنويات اليومي بسبب القيادة (يُمرر لـ MoraleModel).</summary>
        public static float MoraleDriftPerSecond(CommandLevel level) => level switch
        {
            CommandLevel.Direct => 0.02f,
            CommandLevel.Radio => 0f,
            CommandLevel.Autonomous => -0.05f,
            _ => -0.12f
        };

        /// <summary>وصف عربي لمستوى القيادة.</summary>
        public static string Describe(CommandLevel level) => level switch
        {
            CommandLevel.Direct => "قيادة مباشرة",
            CommandLevel.Radio => "قيادة بالراديو",
            CommandLevel.Autonomous => "منقطع — ذاتي",
            _ => "بلا قيادة"
        };

        /// <summary>
        /// هل يُتوقع انقطاع الاتصال بسبب المسافة فقط؟ (للتخطيط في المرحلة 6)
        /// </summary>
        public static bool IsOutOfRange(float distanceToCommander) =>
            distanceToCommander > RadioRangeMeters;

        /// <summary>الحد الأقصى الفعّال لتشكيل بلا اتصال (م) — يضيق الطوق.</summary>
        public static float MaxOperationalRadius(CommandLevel level) =>
            level switch
            {
                CommandLevel.Direct => 600f,
                CommandLevel.Radio => 2500f,
                CommandLevel.Autonomous => 800f,
                _ => 400f
            };
    }
}
