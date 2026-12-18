using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// مصنع عناصر UI Toolkit — يُخفّض تكرار إنشاء العناصر في صفحات المعالج،
    /// ويضمن أن كل الصفحات تستخدم نفس الأنماط (USS classes) بلا تفاوت.
    ///
    /// لماذا مصنع وليس ملف UXML لكل صفحة؟ لأن محتوى الصفحات **ديناميكي** (بطاقات
    /// الساحات، قائمة القوالب، شجرة الجيش) — بناء C# أوضح وأسهل اختبارًا من UXML ثابت.
    /// القالب العام (الهيكل) في UXML، والمحتوى في C#.
    /// </summary>
    public static class SetupUiFactory
    {
        public static Label SectionTitle(string text)
        {
            var label = new Label(text);
            label.AddToClassList("section-title");
            return label;
        }

        public static Label SectionHint(string text)
        {
            var label = new Label(text);
            label.AddToClassList("section-hint");
            return label;
        }

        public static Label SubsectionTitle(string text)
        {
            var label = new Label(text);
            label.AddToClassList("subsection-title");
            return label;
        }

        public static VisualElement CardRow()
        {
            var row = new VisualElement();
            row.AddToClassList("card-row");
            return row;
        }

        public static VisualElement Card(string title, string meta, string body,
            string badge = null, bool badgeWarn = false)
        {
            var card = new VisualElement();
            card.AddToClassList("card");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("card-title");
            card.Add(titleLabel);

            if (!string.IsNullOrEmpty(meta))
            {
                var metaLabel = new Label(meta);
                metaLabel.AddToClassList("card-meta");
                card.Add(metaLabel);
            }

            if (!string.IsNullOrEmpty(body))
            {
                var bodyLabel = new Label(body);
                bodyLabel.AddToClassList("card-body");
                card.Add(bodyLabel);
            }

            if (!string.IsNullOrEmpty(badge))
            {
                var badgeLabel = new Label(badge);
                badgeLabel.AddToClassList("card-badge");
                if (badgeWarn) badgeLabel.AddToClassList("badge-warn");
                card.Add(badgeLabel);
            }

            return card;
        }

        public static VisualElement ControlRow(string label, VisualElement control, string valueText = null)
        {
            var row = new VisualElement();
            row.AddToClassList("control-row");
            row.Add(MakeLabel(label, "control-label"));

            if (control != null)
            {
                control.AddToClassList("control-field");
                row.Add(control);
            }

            if (valueText != null)
                row.Add(MakeLabel(valueText, "control-value"));

            return row;
        }

        public static VisualElement SliderRow(string label, float min, float max, float value,
            out Slider slider, string suffix = "")
        {
            var row = new VisualElement();
            row.AddToClassList("control-row");
            row.Add(MakeLabel(label, "control-label"));

            var wrapper = new VisualElement();
            wrapper.AddToClassList("slider-row");

            var s = new Slider(min, max) { value = value };
            s.AddToClassList("slider");
            slider = s;
            wrapper.Add(s);

            var valueLabel = MakeLabel(FormatValue(value, suffix), "control-value");
            wrapper.Add(valueLabel);

            s.RegisterValueChangedCallback(evt => valueLabel.text = FormatValue(evt.newValue, suffix));

            row.Add(wrapper);
            return row;
        }

        public static VisualElement StatGrid(params (string label, string value, string tone)[] stats)
        {
            var grid = new VisualElement();
            grid.AddToClassList("stat-grid");

            foreach (var (label, value, tone) in stats)
            {
                var box = new VisualElement();
                box.AddToClassList("stat-box");
                box.Add(MakeLabel(label, "stat-box-label"));

                var valueLabel = new Label(value);
                valueLabel.AddToClassList("stat-box-value");
                if (!string.IsNullOrEmpty(tone)) valueLabel.AddToClassList(tone);

                box.Add(valueLabel);
                grid.Add(box);
            }

            return grid;
        }

        public static VisualElement BudgetBar(float ratio)
        {
            var bar = new VisualElement();
            bar.AddToClassList("budget-bar");

            var fill = new VisualElement();
            fill.AddToClassList("budget-bar-fill");

            float clamped = ratio < 0f ? 0f : ratio > 1f ? 1f : ratio;
            fill.style.width = Length.Percent(clamped * 100f);

            if (ratio > 1f) fill.AddToClassList("fill-bad");
            else if (ratio > 0.95f) fill.AddToClassList("fill-warn");

            bar.Add(fill);
            return bar;
        }

        public static VisualElement CheckRow(string icon, string text, string tone)
        {
            var row = new VisualElement();
            row.AddToClassList("check-row");

            var iconLabel = new Label(icon);
            iconLabel.AddToClassList("check-icon");
            if (!string.IsNullOrEmpty(tone)) iconLabel.AddToClassList(tone);

            row.Add(iconLabel);
            row.Add(MakeLabel(text, "check-text"));
            return row;
        }

        public static Button InlineButton(string text, System.Action onClick, bool active = false)
        {
            var button = new Button(onClick) { text = text };
            button.AddToClassList("inline-button");
            if (active) button.AddToClassList("is-active");
            return button;
        }

        public static VisualElement Spacer(float height)
        {
            var spacer = new VisualElement();
            spacer.style.height = height;
            return spacer;
        }

        private static Label MakeLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        private static string FormatValue(float value, string suffix) =>
            string.IsNullOrEmpty(suffix) ? value.ToString("F0") : $"{value:F0}{suffix}";

        /// <summary>نص منسّق لعدد كبير (10,000).</summary>
        public static string Number(float value) => value.ToString("N0");
    }
}
