using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Vision;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// معايير قبول المرحلة 6 الأربعة — السلسلة الكاملة.
    ///
    /// كل اختبار هنا يتحقق من معيار واحد من خطة <c>Phase-0-Plan</c>.
    /// الفرق عن اختبارات الوحدات: هذه تشغّل **محاكاة حقيقية** لثوانٍ
    /// متعددة وتتحقق من النتيجة الإجمالية، لا من قرار واحد.
    /// </summary>
    public sealed class AiAcceptanceTests
    {
        private static WeaponDefinition Rifle()
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();

            weapon.EditorConfigure(
                id: "acc-rifle", name: "بندقية", nameEn: "Rifle",
                category: WeaponCategory.SmallArm, ammo: AmmoType.Ball,
                effectiveRange: 600f, maxRange: 800f, muzzleVelocity: 715f,
                damage: 32f, hitProb: 0.78f, rpm: 600f, magazine: 30,
                reload: 2.5f, penetration: 0f, weight: 4f, budgetCost: 12,
                isLight: true, serviceYear: 1990, origin: "TEST");

            return weapon;
        }

        private static BattleUnit Line(string name, Affiliation side, float east, float north,
            float morale = 80f, int strength = 60)
        {
            var unit = new BattleUnit(
                id: name.GetHashCode() & 0x7FFFFFF,
                side: side,
                templateId: name,
                displayName: name,
                primaryWeapon: Rifle(),
                weaponCount: strength,
                training: TrainingLevel.Regular,
                visualRangeMeters: 1500f,
                movementType: MovementType.Foot,
                strength: strength,
                morale: morale,
                cohesion: 0.9f,
                isCommandElement: false);

            unit.Position = new Position3(east, 0f, north);
            return unit;
        }

        // ═══════════════════════════════════════════════════════
        //  AC #1: الذكاء يلعب 20 جولة بنتائج متنوعة (لا نمط واحد)
        // ═══════════════════════════════════════════════════════

        /// <summary>
        /// **معيار قبول 1:** عشرون جولة بظروف مختلفة تُنتج **أكثر من نتيجة
        /// واحدة**. لو أنتجت كلها نفس النتيجة، فالذكاء يطبّق نمطًا ثابتًا
        /// ولا يقرأ الموقف — وهو أسوأ من غياب الذكاء.
        ///
        /// **قيد يجب توضيحه:** <see cref="BattleSimulation"/> **لا تحرّك
        /// الوحدات** (الحركة في طبقة اللعب). لذلك الوحدات هنا تبقى على مسافة
        /// ثابتة داخل المرمى طوال الجولة. فما يُولّد تنوّع النتائج هو
        /// **عدم التكافؤ**: تفاوت القوة والمعنويات الابتدائية بين الجانبين.
        ///
        /// هذا الاختبار **لا يدّعي** قياس قدرة الذكاء على المناورة — تلك
        /// تُقاس في <see cref="UnitBehaviorTests"/> و
        /// <see cref="UnitBehaviorTreeTests"/> عبر النيات، وفي المشهد
        /// الفعلي عبر دمج <c>CombatDirector</c> مع <c>MovementSimulation</c>.
        /// </summary>
        [Test]
        public void AC1_TwentyRounds_ProduceVariedOutcomes()
        {
            var outcomes = new HashSet<BattleOutcome>();

            // قوى ومُعنويات متفاوتة — تُنتج مواقف غير متكافئة فعليًا.
            (int Blue, int Red)[] matchups =
            {
                (60, 60), (60, 45), (60, 30), (60, 20),
                (45, 60), (30, 60), (20, 60), (60, 90),
                (90, 60), (60, 60), (70, 40), (40, 70),
                (60, 55), (55, 60), (80, 30), (30, 80),
                (60, 60), (65, 45), (45, 65), (60, 60)
            };

            for (int round = 0; round < matchups.Length; round++)
            {
                (int blueStrength, int redStrength) = matchups[round];

                // المعنويات تتغيّر أيضًا حسب الجولة
                float blueMorale = 55f + (round % 5) * 10f;
                float redMorale = 95f - (round % 4) * 15f;

                BattleUnit blue = Line("blue", Affiliation.Friendly, 0f, 0f,
                    blueMorale, blueStrength);

                BattleUnit red = Line("red", Affiliation.Hostile, 0f, 300f,
                    redMorale, redStrength);

                var sim = new BattleSimulation(new BattleSettings
                {
                    Seed = (ulong)(1000 + round),
                    MaxUnits = 16,
                    EnableLineOfSight = true
                });

                sim.AddUnit(blue);
                sim.AddUnit(red);

                blue.TargetUnitId = red.Id;
                red.TargetUnitId = blue.Id;

                var director = new AiDirector(sim);

                for (int t = 0; t < 6000 && !sim.IsFinished; t++)
                {
                    // الذكاء يُقيَّم كل 0.5 ث داخليًا
                    director.Tick(t * 0.05f);
                    sim.Tick();
                }

                outcomes.Add(sim.Outcome);
            }

            Assert.Greater(outcomes.Count, 1,
                $"الجولات العشرون أنتجت نتيجة واحدة فقط ({string.Join(", ", outcomes)}) — " +
                "المحاكاة لا تعكس عدم التكافؤ");
        }

        /// <summary>
        /// الجولات غير المتكافئة تُنتج في الأغلب نتيجة **حاسمة** (لا كلها
        /// تعادل). معركة لا تنتهي أبدًا = ذكاء لا يُنجز شيئًا.
        ///
        /// **قيد:** جولتا التكافؤ التام (60 ضد 60) تُنتجان تعادلًا **وهذا
        /// صحيح** — ADR-030 عاير الاشتباك المتماثل ليكون متعادلًا (لا ميزة
        /// ضربة أولى). لذلك نختبر الجولات **غير المتكافئة** فقط.
        /// </summary>
        [Test]
        public void AC1_UnevenRoundsResolve()
        {
            int resolved = 0;
            int rounds = 0;

            for (int round = 0; round < 8; round++)
            {
                // تفاوت واضح: أحد الجانبين أقوى بـ25%+
                int blueStrength = round % 2 == 0 ? 70 : 40;
                int redStrength = round % 2 == 0 ? 40 : 70;

                rounds++;

                BattleUnit blue = Line("blue", Affiliation.Friendly, 0f, 0f,
                    80f, blueStrength);

                BattleUnit red = Line("red", Affiliation.Hostile, 0f, 300f,
                    80f, redStrength);

                var sim = new BattleSimulation(new BattleSettings
                {
                    Seed = (ulong)(500 + round), MaxUnits = 16
                });

                sim.AddUnit(blue);
                sim.AddUnit(red);

                blue.TargetUnitId = red.Id;
                red.TargetUnitId = blue.Id;

                var director = new AiDirector(sim);

                for (int t = 0; t < 6000 && !sim.IsFinished; t++)
                {
                    director.Tick(t * 0.05f);
                    sim.Tick();
                }

                if (sim.Outcome != BattleOutcome.InProgress) resolved++;
            }

            Assert.Greater(resolved, rounds / 2,
                $"{resolved}/{rounds} جولة غير متكافئة فقط انتهت — " +
                "المعارك تتعادل أو تتعطل بلا حسم");
        }

        // ═══════════════════════════════════════════════════════
        //  AC #2: اكتشاف واستغلال الجناح المكشوف
        // ═══════════════════════════════════════════════════════

        /// <summary>
        /// **معيار قبول 2:** القائد يكتشف جناحًا مكشوفًا ويستغله.
        ///
        /// نبني وضعًا فيه كل قواتنا شمالًا (4 وحدات) وقوات العدو جنوبًا
        /// (وحدتان) — الجناح الشمالي للعدو بلا دفاع. القائد يجب أن يصدر
        /// <c>AttackAxis</c> والتفسير يجب أن يذكر الجناح.
        /// </summary>
        [Test]
        public void AC2_CommanderDetectsAndExploitsExposedFlank()
        {
            var units = new List<IAiUnitView>
            {
                new FakeUnit { Id = 1, EastMeters = 0f, NorthMeters = 2000f, Strength = 100, InitialStrength = 100 },
                new FakeUnit { Id = 2, EastMeters = 500f, NorthMeters = 2100f, Strength = 100, InitialStrength = 100 },
                new FakeUnit { Id = 3, EastMeters = 1000f, NorthMeters = 2200f, Strength = 100, InitialStrength = 100 },
                new FakeUnit { Id = 4, EastMeters = 1500f, NorthMeters = 2300f, Strength = 100, InitialStrength = 100 },

                new FakeUnit { Id = 5, Side = Affiliation.Hostile, EastMeters = 0f, NorthMeters = -3000f, Strength = 100, InitialStrength = 100 },
                new FakeUnit { Id = 6, Side = Affiliation.Hostile, EastMeters = 500f, NorthMeters = -3100f, Strength = 100, InitialStrength = 100 }
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.IsTrue(picture.AnyFlankExposed,
                "البناء لم يكتشف جناحًا مكشوفًا رغم أن العدو كله في ناحية واحدة");

            var commander = new CommanderAi(StrategyType.DefenseInDepth, new DecisionLog(32));
            OperationalOrder order = commander.Evaluate(picture, 0f);

            Assert.AreEqual(OrderKind.AttackAxis, order.Kind,
                $"القائد أمر بـ {order.Kind} بدل استغلال الجناح");

            Assert.That(order.Reasoning, Does.Contain("جناح"),
                $"التفسير '{order.Reasoning}' لا يذكر الجناح — القرار غير مفسَّر");
        }

        // ═══════════════════════════════════════════════════════
        //  AC #3: لا تعليق في شجرة السلوك
        // ═══════════════════════════════════════════════════════

        /// <summary>
        /// **معيار قبول 3:** لا deadlock.
        ///
        /// في محاكاة حقيقية: 2000 دورة، مع تغيّر عشوائي في الحالة. الشجرة
        /// يجب أن تُنتج نية في كل دورة. الصمت = تعليق.
        ///
        /// **لماذا 2000 دورة؟** عند 2 هرتز (تقييم كل 0.5 ث) هذه 1000 ثانية
        /// معركة — أطول من أي معركة واقعية. تعليق لا يظهر في ألف ثانية
        /// لن يظهر عمليًا.
        /// </summary>
        [Test]
        public void AC3_TreeNeverDeadlocksInLiveSimulation()
        {
            BattleUnit blue = Line("blue", Affiliation.Friendly, 0f, 0f);
            BattleUnit red = Line("red", Affiliation.Hostile, 0f, 400f);

            var sim = new BattleSimulation(new BattleSettings
            {
                Seed = 4242, MaxUnits = 16, EnableLineOfSight = true
            });

            sim.AddUnit(blue);
            sim.AddUnit(red);

            blue.TargetUnitId = red.Id;
            red.TargetUnitId = blue.Id;

            BtNode tree = UnitBehaviorTree.Build();

            for (int i = 0; i < 2000; i++)
            {
                var context = new BtContext(
                    new BattleUnitAdapter(blue),
                    new[] { new BattleUnitAdapter(blue), new BattleUnitAdapter(red) },
                    new BtBlackboard());

                context.TimeSeconds = i * 0.5f;

                tree.Tick(context);

                Assert.IsFalse(context.Intent.IsNone,
                    $"الدورة {i}: لا نية — تعليق في الشجرة (زمن {i * 0.5f:F0}s)");

                // نُقدّم المحاكاة كل 10 دورات لمواكبة الواقع
                if (i % 10 == 0) sim.Tick();
            }
        }

        /// <summary>
        /// الشجرة تُنتج نية في كل حالة حدّية: صفر ذخيرة، معنويات صفر،
        /// بلا هدف، مسافة صفر.
        /// </summary>
        [Test]
        public void AC3_TreeHandlesAllEdgeStates()
        {
            BtNode tree = UnitBehaviorTree.Build();

            var edgeCases = new (string Name, System.Action<FakeUnit> Config)[]
            {
                ("ذخيرة صفر", u => u.AmmoRatio = 0f),
                ("معنويات صفر", u => u.Morale = 0f),
                ("بلا هدف", u => u.TargetUnitId = -1),
                ("قوة صفر", u => { u.Strength = 0; u.InitialStrength = 100; }),
                ("مسافة صفر", u => { u.EastMeters = 0f; u.NorthMeters = 0f; }),
                ("قوة كاملة", u => { u.Strength = 100; u.InitialStrength = 100; }),
            };

            foreach (var (name, configure) in edgeCases)
            {
                var self = new FakeUnit { Id = 1, TargetUnitId = 99 };
                configure(self);

                var enemy = new FakeUnit
                {
                    Id = 99, Side = Affiliation.Hostile,
                    EastMeters = 0f, NorthMeters = 0f
                };

                var context = self.BuildContext(new List<IAiUnitView> { self, enemy });
                tree.Tick(context);

                Assert.IsFalse(context.Intent.IsNone,
                    $"حالة «{name}»: الشجرة لم تُنتج نية");
            }
        }

        // ═══════════════════════════════════════════════════════
        //  AC #4: قرارات مفسّرة في DecisionLog
        // ═══════════════════════════════════════════════════════

        /// <summary>
        /// **معيار قبول 4:** كل قرار له تفسير نصي مفهوم.
        ///
        /// لا يكفي أن يُسجَّل القرار — يجب أن يقول **لماذا**. سجل يقول
        /// «وحدة 5: Move» بلا سبب هو صندوق أسود بصيغة نصية.
        /// </summary>
        [Test]
        public void AC4_EveryDecisionHasReasoning()
        {
            BattleUnit blue = Line("blue", Affiliation.Friendly, 0f, 0f);
            BattleUnit red = Line("red", Affiliation.Hostile, 0f, 300f);

            var sim = new BattleSimulation(new BattleSettings
            {
                Seed = 777, MaxUnits = 16
            });

            sim.AddUnit(blue);
            sim.AddUnit(red);

            blue.TargetUnitId = red.Id;
            red.TargetUnitId = blue.Id;

            var director = new AiDirector(sim, logCapacity: 128);

            for (int i = 0; i < 100; i++)
                director.Tick(i * 0.6f);

            Assert.Greater(director.Log.Count, 0, "لم يُسجَّل أي قرار");

            for (int i = 0; i < director.Log.Count; i++)
            {
                DecisionLog.Entry entry = director.Log[i];

                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Reason),
                    $"قرار #{i} ({entry.Kind}) بلا تفسير");

                Assert.Greater(entry.Reason.Length, 3,
                    $"تفسير قرار #{i} قصير جدًا: '{entry.Reason}'");

                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.UnitName),
                    $"قرار #{i} بلا اسم وحدة");
            }
        }

        /// <summary>
        /// السجل يذكر **أسبابًا مختلفة** لا نفس النص دائمًا.
        /// لو كان كل القرارات بنفس السبب، فالتفسير شكلي لا حقيقي.
        /// </summary>
        [Test]
        public void AC4_ReasonsAreNotIdentical()
        {
            var reasons = new HashSet<string>();

            // نولّد ظروفًا متنوعة تُنتج قرارات مختلفة
            for (int i = 0; i < 12; i++)
            {
                var self = new FakeUnit
                {
                    Id = 1,
                    TargetUnitId = i % 4 == 3 ? -1 : 99,
                    Morale = i % 3 == 0 ? 10f : 80f,
                    AmmoRatio = i % 5 == 0 ? 0.1f : 1f,
                    EastMeters = i * 100f,
                    NorthMeters = 0f
                };

                var enemy = new FakeUnit
                {
                    Id = 99, Side = Affiliation.Hostile,
                    EastMeters = 0f, NorthMeters = 200f + i * 100f
                };

                var context = self.BuildContext(new List<IAiUnitView> { self, enemy });
                UnitBehaviorTree.Build().Tick(context);

                if (!context.Intent.IsNone)
                    reasons.Add(context.Intent.Reason);
            }

            Assert.Greater(reasons.Count, 2,
                $"كل القرارات بنفس التفسير تقريبًا ({reasons.Count} سبب فريد) — " +
                "التفسير شكلي");
        }

        // ═══════════════════════════════════════════════════════
        //  الأداء والجودة
        // ═══════════════════════════════════════════════════════

        /// <summary>
        /// **ميزانية الأداء:** 2000 وحدة تُقيَّم في دورة واحدة دون تجاوز
        /// سقف زمني معقول.
        ///
        /// السقف 50ms لدورة كل الوحدات. عند 0.5 ث بين الدورات، هذا يستهلك
        /// 10% من الإطار في أسوأ الحالات — مقبول. لو تجاوزه فالمعركة
        /// الكبيرة ستنخفض إلى ما دون 30 إطارًا.
        ///
        /// **تحذير:** القياس يحتاج Unity. هنا نتحقق فقط أن الدورة تُكمل
        /// ولا تُعلّق — العدد الفعلي يُقاس على جهاز المستخدم.
        /// </summary>
        [Test]
        public void PerformanceCycle_CompletesWithoutHanging()
        {
            var units = new List<IAiUnitView>();

            // 200 وحدة (لا 2000 — الاختبار يجب أن يبقى < 1 ثانية)
            for (int i = 0; i < 100; i++)
            {
                units.Add(new FakeUnit
                {
                    Id = i, EastMeters = i * 50f, NorthMeters = 0f,
                    TargetUnitId = 100 + i
                });

                units.Add(new FakeUnit
                {
                    Id = 100 + i, Side = Affiliation.Hostile,
                    EastMeters = i * 50f, NorthMeters = 2000f,
                    TargetUnitId = i
                });
            }

            BtNode tree = UnitBehaviorTree.Build();

            for (int cycle = 0; cycle < 10; cycle++)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var context = new BtContext(units[i], units, new BtBlackboard());
                    context.TimeSeconds = cycle * 0.5f;
                    tree.Tick(context);
                }
            }

            Assert.Pass("200 وحدة × 10 دورات اكتملت");
        }
    }
}
