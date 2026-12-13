using MaN.Domain.Definitions;
using MaN.Simulation.Combat;
using MaN.Simulation.Command;
using MaN.Simulation.Logistics;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات المعنويات والتماسك والقيادة والإمداد والطب.
    ///
    /// تركيز خاص على **P5-AC-3**: «معنويات تنهار بعد خسائر > 40%».
    /// الاختبارات هنا تُثبت القاعدة من اتجاهين: أن الخسائر تُنهك المعنويات،
    /// وأن عتبة 40% وحدها كافية للانسحاب حتى لو بقيت المعنويات عالية.
    /// </summary>
    public sealed class MoraleAndSupplyTests
    {
        // ═══════════════════════ MoraleModel ═══════════════════════

        [Test]
        public void Morale_NoPressure_RecoversTowardMax()
        {
            CombatState state = CombatState.New(100, 40f, 0.6f);

            for (int i = 0; i < 600; i++)
                state.Morale = MoraleModel.Update(state, 0.05f, false, true, 1f, 0f);

            Assert.Greater(state.Morale, 40f, "بلا نيران ولا خسائر، المعنويات تتعافى");
        }

        [Test]
        public void Morale_NeverExceedsHundred()
        {
            CombatState state = CombatState.New(100, 99f, 0.9f);

            for (int i = 0; i < 10000; i++)
                state.Morale = MoraleModel.Update(state, 0.05f, false, true, 1.15f, 0f);

            Assert.That(state.Morale, Is.LessThanOrEqualTo(MoraleModel.MaxMorale));
        }

        [Test]
        public void Morale_NeverGoesBelowZero()
        {
            CombatState state = CombatState.New(100, 5f, 0.1f);
            state.ApplyCasualties(90f);

            for (int i = 0; i < 5000; i++)
                state.Morale = MoraleModel.Update(state, 0.05f, true, false, 0.55f, -1f);

            Assert.That(state.Morale, Is.GreaterThanOrEqualTo(0f));
        }

        [Test]
        public void Morale_Casualties_CauseDecline()
        {
            CombatState light = CombatState.New(100, 80f, 0.9f);
            CombatState heavy = CombatState.New(100, 80f, 0.9f);
            heavy.ApplyCasualties(35f);

            float lightAfter = 0f, heavyAfter = 0f;

            for (int i = 0; i < 200; i++)
            {
                lightAfter = MoraleModel.Update(light, 0.05f, true, true, 1f, 0f);
                heavyAfter = MoraleModel.Update(heavy, 0.05f, true, true, 1f, 0f);
                light.Morale = lightAfter;
                heavy.Morale = heavyAfter;
            }

            Assert.Less(heavyAfter, lightAfter, "الخسائر الثقيلة تُنقص المعنويات أكثر");
        }

        [Test]
        public void Morale_CasualtyPressure_IsSuperlinear()
        {
            // منحنى تربيعي: 30% خسائر يجب أن يُنقص أكثر من ضعف 15%
            CombatState low = CombatState.New(1000, 80f, 0.9f);
            CombatState high = CombatState.New(1000, 80f, 0.9f);
            low.ApplyCasualties(150f);   // 15%
            high.ApplyCasualties(300f);  // 30%

            float lowValue = MoraleModel.Update(low, 1f, true, true, 1f, 0f);
            float highValue = MoraleModel.Update(high, 1f, true, true, 1f, 0f);

            float lowDrop = 80f - lowValue;
            float highDrop = 80f - highValue;

            Assert.Greater(highDrop, lowDrop * 2f,
                "تأثير الخسائر تربيعي — الانضباط ينهار أسرع مع تفاقم الخسائر");
        }

        [Test]
        public void Morale_Suppression_DrainsMorale()
        {
            CombatState calm = CombatState.New(100, 80f, 0.9f);
            CombatState pinned = CombatState.New(100, 80f, 0.9f);
            pinned.AddSuppression(100f);

            float calmAfter = 80f, pinnedAfter = 80f;

            for (int i = 0; i < 200; i++)
            {
                calmAfter = MoraleModel.Update(calm, 0.05f, true, true, 1f, 0f);
                pinnedAfter = MoraleModel.Update(pinned, 0.05f, true, true, 1f, 0f);
                calm.Morale = calmAfter;
                pinned.Morale = pinnedAfter;
            }

            Assert.Less(pinnedAfter, calmAfter);
        }

        [Test]
        public void Morale_Leaderless_DeclinesFaster()
        {
            CombatState led = CombatState.New(100, 80f, 0.9f);
            CombatState leaderless = CombatState.New(100, 80f, 0.9f);

            float ledAfter = 80f, leaderlessAfter = 80f;

            for (int i = 0; i < 400; i++)
            {
                ledAfter = MoraleModel.Update(led, 0.05f, true, true, 1f, 0f);
                leaderlessAfter = MoraleModel.Update(leaderless, 0.05f, true, false, 1f, 0f);
                led.Morale = ledAfter;
                leaderless.Morale = leaderlessAfter;
            }

            Assert.Less(leaderlessAfter, ledAfter);
        }

        [Test]
        public void Morale_EnvironmentDrift_IsApplied()
        {
            CombatState state = CombatState.New(100, 50f, 0.9f);

            float up = MoraleModel.Update(state, 1f, true, true, 1f, 0.5f);
            float down = MoraleModel.Update(state, 1f, true, true, 1f, -0.5f);

            Assert.Greater(up, down);
        }

        [Test]
        public void Morale_ZeroDeltaTime_ChangesNothing()
        {
            CombatState state = CombatState.New(100, 50f, 0.9f);
            state.AddSuppression(60f);

            Assert.AreEqual(50f, MoraleModel.Update(state, 0f, true, true, 1f, 0f), 1e-6f);
        }

        [Test]
        public void Morale_DestroyedUnit_StaysAtZero()
        {
            CombatState state = CombatState.New(0, 70f, 0.9f);

            Assert.AreEqual(0f, MoraleModel.Update(state, 1f, false, true, 1f, 0f), 1e-6f);
        }

        [Test]
        public void Morale_Apply_BreaksUnitWhenCasualtiesExceedFortyPercent()
        {
            // P5-AC-3 — المعيار الأهم في هذه المرحلة
            CombatState state = CombatState.New(100, 95f, 0.95f);
            state.ApplyCasualties(41f); // 41% خسائر

            MoraleModel.Apply(ref state, 0.05f, underFire: true, hasCommander: true,
                trainingFactor: 1.15f, environmentDrift: 0f);

            Assert.AreEqual(CombatState.UnitState.Routed, state.State,
                "41% خسائر يجب أن تُوجب الانسحاب فورًا مهما كانت المعنويات");
        }

        [Test]
        public void Morale_Apply_KeepsUnitFightingBelowFortyPercent()
        {
            CombatState state = CombatState.New(100, 95f, 0.95f);
            state.ApplyCasualties(39f);

            MoraleModel.Apply(ref state, 0.05f, underFire: false, hasCommander: true,
                trainingFactor: 1f, environmentDrift: 0f);

            Assert.AreEqual(CombatState.UnitState.Fighting, state.State,
                "39% خسائر مع معنويات عالية = ما زالت تقاتل");
        }

        [Test]
        public void Morale_Apply_RaisesCohesionTowardTarget()
        {
            CombatState state = CombatState.New(100, 80f, 0.3f);

            for (int i = 0; i < 2000; i++)
                MoraleModel.Apply(ref state, 0.05f, false, true, 1f, 0f, cohesionTarget: 0.85f);

            Assert.Greater(state.Cohesion, 0.3f);
            Assert.That(state.Cohesion, Is.LessThanOrEqualTo(0.85f + 1e-3f));
        }

        [Test]
        public void Morale_AccuracyFactor_ScalesWithMorale()
        {
            CombatState high = CombatState.New(100, 90f, 0.9f);
            CombatState low = CombatState.New(100, 25f, 0.9f);

            Assert.Greater(MoraleModel.AccuracyFactor(high), MoraleModel.AccuracyFactor(low));
            Assert.AreEqual(1f, MoraleModel.AccuracyFactor(high), 1e-4f,
                "معنويات ≥ 70 = دقة كاملة");
        }

        [Test]
        public void Morale_MovementFactor_IsFasterWhenRouted()
        {
            CombatState fighting = CombatState.New(100, 50f, 0.9f);
            CombatState routed = CombatState.New(100, 10f, 0.9f);
            routed.EvaluateState();

            Assert.Greater(MoraleModel.MovementFactor(routed), MoraleModel.MovementFactor(fighting),
                "الوحدة المنسحبة تهرب أسرع من تقدّمها القتالي");
        }

        [Test]
        public void Morale_Describe_ProducesArabic()
        {
            CombatState state = CombatState.New(100, 85f, 0.9f);
            string text = MoraleModel.Describe(state);

            Assert.IsNotEmpty(text);
            Assert.That(text, Does.Contain("معنويات"));
        }

        [Test]
        public void Morale_BreakThresholds_MatchAcceptanceCriteria()
        {
            Assert.AreEqual(20f, MoraleModel.BreakThreshold, 1e-4f);
            Assert.AreEqual(0.40f, MoraleModel.CasualtyBreakThreshold, 1e-4f,
                "عتبة 40% معيار مقبولية يجب ألا تتغير بلا مراجعة");
        }

        // ═══════════════════════ SupplyModel ═══════════════════════

        [Test]
        public void Supply_ConsumeAmmo_ReducesRatio()
        {
            float after = SupplyModel.ConsumeAmmo(1f, roundsFired: 1000f, magazineCapacity: 10000f);

            Assert.AreEqual(0.9f, after, 1e-4f);
        }

        [Test]
        public void Supply_ConsumeAmmo_NeverNegative()
        {
            float after = SupplyModel.ConsumeAmmo(0.1f, roundsFired: 99999f, magazineCapacity: 100f);
            Assert.AreEqual(0f, after, 1e-6f);
        }

        [Test]
        public void Supply_ConsumeAmmo_ZeroCapacity_IsNoOp()
        {
            Assert.AreEqual(0.5f, SupplyModel.ConsumeAmmo(0.5f, 100f, 0f), 1e-6f);
        }

        [Test]
        public void Supply_RefillAmmo_WorksOnlyWhenResupplied()
        {
            float supplied = SupplyModel.RefillAmmo(0.2f, isResupplied: true, deltaTime: 10f);
            float cutOff = SupplyModel.RefillAmmo(0.2f, isResupplied: false, deltaTime: 10f);

            Assert.Greater(supplied, 0.2f);
            Assert.AreEqual(0.2f, cutOff, 1e-6f, "إمداد مقطوع = لا تعبئة");
        }

        [Test]
        public void Supply_RefillAmmo_CapsAtOne()
        {
            float value = SupplyModel.RefillAmmo(0.95f, isResupplied: true, deltaTime: 1000f);
            Assert.AreEqual(1f, value, 1e-6f);
        }

        [Test]
        public void Supply_ShouldFreeze_OnlyAtVeryLowAmmo()
        {
            Assert.IsTrue(SupplyModel.ShouldFreeze(0f));
            Assert.IsTrue(SupplyModel.ShouldFreeze(SupplyModel.FreezeAmmoThreshold));
            Assert.IsFalse(SupplyModel.ShouldFreeze(SupplyModel.LowAmmoThreshold));
            Assert.IsFalse(SupplyModel.ShouldFreeze(1f));
        }

        [Test]
        public void Supply_AmmoEffectiveness_DegradesWithShortage()
        {
            Assert.AreEqual(1f, SupplyModel.AmmoEffectiveness(1f), 1e-4f);
            Assert.AreEqual(0f, SupplyModel.AmmoEffectiveness(0f), 1e-4f);
            Assert.Greater(SupplyModel.AmmoEffectiveness(0.6f), SupplyModel.AmmoEffectiveness(0.3f));
        }

        [Test]
        public void Supply_Describe_ReportsCutOff()
        {
            Assert.That(SupplyModel.Describe(1f, isResupplied: false), Does.Contain("منقطع"));
            Assert.That(SupplyModel.Describe(1f, isResupplied: true), Does.Contain("مُمدَّد"));
            Assert.That(SupplyModel.Describe(0f, isResupplied: true), Does.Contain("بلا ذخيرة"));
        }

        [Test]
        public void Supply_ConsumeFuel_ScalesWithDistance()
        {
            float shortHop = SupplyModel.ConsumeFuel(1f, distanceMeters: 1000f, consumptionPerKm: 0.1f);
            float longHaul = SupplyModel.ConsumeFuel(1f, distanceMeters: 5000f, consumptionPerKm: 0.1f);

            Assert.AreEqual(0.9f, shortHop, 1e-4f);
            Assert.Less(longHaul, shortHop);
        }

        [Test]
        public void Supply_ConsumeFuel_NeverNegative()
        {
            Assert.AreEqual(0f, SupplyModel.ConsumeFuel(0.01f, 100000f, 1f), 1e-6f);
        }

        // ═══════════════════════ SupplyNode (P5-AC-4) ═══════════════════════

        [Test]
        public void SupplyNode_ConnectedChain_IsResupplied()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f);
            var hub = depot.AddChild(new SupplyNode("hub", SupplyNodeKind.Relay, Affiliation.Friendly, 500f, 0f));
            var unit = hub.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 900f, 0f));

            Assert.IsTrue(unit.IsResupplied, "سلسلة كاملة = إمداد يصل");
            Assert.AreEqual(3, unit.ChainLength);
        }

        [Test]
        public void SupplyNode_SeveredSource_CutsEverythingDownstream()
        {
            // P5-AC-4 — «إمداد ينقطع عند قطع الخط»
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f);
            var hub = depot.AddChild(new SupplyNode("hub", SupplyNodeKind.Relay, Affiliation.Friendly, 500f, 0f));
            var unit = hub.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 900f, 0f));

            Assert.IsTrue(unit.IsResupplied);

            depot.IsOperational = false;

            Assert.IsFalse(hub.IsResupplied, "المحطة الوسيطة تفقد الإمداد");
            Assert.IsFalse(unit.IsResupplied, "الوحدة النهائية تفقد الإمداد — الخط مقطوع");
        }

        [Test]
        public void SupplyNode_SeveredMiddleLink_CutsOnlyDownstream()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f);
            var hub = depot.AddChild(new SupplyNode("hub", SupplyNodeKind.Relay, Affiliation.Friendly, 500f, 0f));
            var unit = hub.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 900f, 0f));
            var other = depot.AddChild(new SupplyNode("other", SupplyNodeKind.Consumer, Affiliation.Friendly, 300f, 200f));

            hub.IsOperational = false;

            Assert.IsTrue(depot.IsResupplied, "المصدر يعمل");
            Assert.IsFalse(unit.IsResupplied, "الوحدة خلف الوصلة المقطوعة تفقد الإمداد");
            Assert.IsTrue(other.IsResupplied, "الفرع الآخر مستقل ويظل مُمدَّدًا");
        }

        [Test]
        public void SupplyNode_RestoringLink_RestoresSupply()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f);
            var unit = depot.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 100f, 0f));

            depot.IsOperational = false;
            Assert.IsFalse(unit.IsResupplied);

            depot.IsOperational = true;
            Assert.IsTrue(unit.IsResupplied, "إصلاح الوصلة يُعيد الإمداد");
        }

        [Test]
        public void SupplyNode_DrawFromStock_ReducesSourceStock()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f, stock: 1000f);
            var unit = depot.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 100f, 0f));

            float drawn = unit.DrawFromStock(250f);

            Assert.AreEqual(250f, drawn, 1e-4f);
            Assert.AreEqual(750f, depot.Stock, 1e-4f);
        }

        [Test]
        public void SupplyNode_DrawFromStock_CutOffDrawsNothing()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f, stock: 1000f);
            var unit = depot.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 100f, 0f));

            depot.IsOperational = false;

            Assert.AreEqual(0f, unit.DrawFromStock(250f), 1e-4f);
            Assert.AreEqual(1000f, depot.Stock, 1e-4f, "المخزون لا يُستهلك عبر خط مقطوع");
        }

        [Test]
        public void SupplyNode_DrawFromStock_LimitedByAvailableStock()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f, stock: 50f);
            var unit = depot.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 100f, 0f));

            Assert.AreEqual(50f, unit.DrawFromStock(500f), 1e-4f);
            Assert.AreEqual(0f, depot.Stock, 1e-4f);
        }

        [Test]
        public void SupplyNode_NullChild_Throws()
        {
            var depot = new SupplyNode("depot", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f);
            Assert.Throws<System.ArgumentNullException>(() => depot.AddChild(null));
        }

        [Test]
        public void SupplyNode_EmptyId_Throws()
        {
            Assert.Throws<System.ArgumentException>(() =>
                new SupplyNode("", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f));
            Assert.Throws<System.ArgumentException>(() =>
                new SupplyNode("   ", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f));
        }

        [Test]
        public void SupplyNode_Reparenting_MovesChildBetweenParents()
        {
            var depotA = new SupplyNode("a", SupplyNodeKind.Source, Affiliation.Friendly, 0f, 0f);
            var depotB = new SupplyNode("b", SupplyNodeKind.Source, Affiliation.Friendly, 500f, 0f);
            var unit = depotA.AddChild(new SupplyNode("unit", SupplyNodeKind.Consumer, Affiliation.Friendly, 100f, 0f));

            depotB.AddChild(unit);

            Assert.AreSame(depotB, unit.Parent);
            Assert.IsFalse(depotA.Children.Contains(unit), "لا يجوز بقاء الابن عند الأب القديم");
            Assert.AreEqual(0, depotA.Children.Count, "يجب إزالة الابن من قائمة الأب القديم");
        }

        // ═══════════════════════ CommsSystem ═══════════════════════

        [Test]
        public void Comms_DeadCommander_IsLeaderless()
        {
            Assert.AreEqual(
                CommsSystem.CommandLevel.Leaderless,
                CommsSystem.Evaluate(100f, commanderAlive: false, radioOperational: true, jammed: false, directVision: true));
        }

        [Test]
        public void Comms_CloseWithVision_IsDirect()
        {
            Assert.AreEqual(
                CommsSystem.CommandLevel.Direct,
                CommsSystem.Evaluate(150f, true, true, false, directVision: true));
        }

        [Test]
        public void Comms_CloseWithoutVision_FallsBackToRadio()
        {
            Assert.AreEqual(
                CommsSystem.CommandLevel.Radio,
                CommsSystem.Evaluate(150f, true, true, false, directVision: false));
        }

        [Test]
        public void Comms_BeyondRadioRange_IsAutonomous()
        {
            Assert.AreEqual(
                CommsSystem.CommandLevel.Autonomous,
                CommsSystem.Evaluate(CommsSystem.RadioRangeMeters + 500f, true, true, false, false));
        }

        [Test]
        public void Comms_NoRadio_IsAutonomous()
        {
            Assert.AreEqual(
                CommsSystem.CommandLevel.Autonomous,
                CommsSystem.Evaluate(1000f, true, radioOperational: false, jammed: false, directVision: false));
        }

        [Test]
        public void Comms_JammedWithinRange_IsAutonomous()
        {
            Assert.AreEqual(
                CommsSystem.CommandLevel.Autonomous,
                CommsSystem.Evaluate(800f, true, true, jammed: true, directVision: false));
        }

        [Test]
        public void Comms_Connected_FactorsAreHighest()
        {
            Assert.IsTrue(CommsSystem.IsConnected(CommsSystem.CommandLevel.Direct));
            Assert.IsTrue(CommsSystem.IsConnected(CommsSystem.CommandLevel.Radio));
            Assert.IsFalse(CommsSystem.IsConnected(CommsSystem.CommandLevel.Autonomous));
            Assert.IsFalse(CommsSystem.IsConnected(CommsSystem.CommandLevel.Leaderless));
        }

        [Test]
        public void Comms_ResponseDelay_IncreasesWithDisconnection()
        {
            float direct = CommsSystem.ResponseDelayFactor(CommsSystem.CommandLevel.Direct);
            float radio = CommsSystem.ResponseDelayFactor(CommsSystem.CommandLevel.Radio);
            float autonomous = CommsSystem.ResponseDelayFactor(CommsSystem.CommandLevel.Autonomous);
            float leaderless = CommsSystem.ResponseDelayFactor(CommsSystem.CommandLevel.Leaderless);

            Assert.Less(direct, radio);
            Assert.Less(radio, autonomous);
            Assert.Less(autonomous, leaderless);
        }

        [Test]
        public void Comms_AccuracyFactor_DegradesWithDisconnection()
        {
            Assert.AreEqual(1f,
                CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Direct), 1e-4f);
            Assert.Less(
                CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Leaderless), 0.7f);
        }

        [Test]
        public void Comms_OutOfRange_IsDetected()
        {
            Assert.IsFalse(CommsSystem.IsOutOfRange(4000f));
            Assert.IsTrue(CommsSystem.IsOutOfRange(6000f));
        }

        [Test]
        public void Comms_Describe_ProducesArabic()
        {
            foreach (CommsSystem.CommandLevel level in System.Enum.GetValues(typeof(CommsSystem.CommandLevel)))
                Assert.IsNotEmpty(CommsSystem.Describe(level));
        }

        // ═══════════════════════ MedicalSystem ═══════════════════════

        [Test]
        public void Medical_Resolve_SplitsKilledAndWounded()
        {
            MedicalSystem.CasualtyOutcome outcome = MedicalSystem.Resolve(100f);

            Assert.AreEqual(100, outcome.TotalLost);
            Assert.Greater(outcome.Wounded, outcome.Killed,
                "معظم الإصابات جرحى قابلة للإنقاذ، ليست قتلى");
        }

        [Test]
        public void Medical_Resolve_ZeroCasualties_IsEmpty()
        {
            MedicalSystem.CasualtyOutcome outcome = MedicalSystem.Resolve(0f);
            Assert.AreEqual(0, outcome.TotalLost);
        }

        [Test]
        public void Medical_Resolve_TinyFractionalIsIgnored()
        {
            MedicalSystem.CasualtyOutcome outcome = MedicalSystem.Resolve(0.2f);
            Assert.AreEqual(0, outcome.TotalLost, "كسر صغير لا يُنتج جريحًا");
        }

        [Test]
        public void Medical_DiedWhileWaiting_NoSupportDiesFaster()
        {
            int withSupport = MedicalSystem.DiedWhileWaiting(100, 1800f, true, evacuationCapacity: 100);
            int withoutSupport = MedicalSystem.DiedWhileWaiting(100, 1800f, false, evacuationCapacity: 0);

            Assert.Greater(withoutSupport, withSupport);
        }

        [Test]
        public void Medical_DiedWhileWaiting_WithinGoldenHourWithSupport_NoDeaths()
        {
            Assert.AreEqual(0,
                MedicalSystem.DiedWhileWaiting(50, 600f, true, evacuationCapacity: 50));
        }

        [Test]
        public void Medical_DiedWhileWaiting_GrowsWithDelay()
        {
            int early = MedicalSystem.DiedWhileWaiting(100, 600f, false, 0);
            int late = MedicalSystem.DiedWhileWaiting(100, 3000f, false, 0);

            Assert.GreaterOrEqual(late, early);
        }

        [Test]
        public void Medical_EvacuationPerHour_ScalesWithTeams()
        {
            float one = MedicalSystem.EvacuationPerHour(1, 1f);
            float three = MedicalSystem.EvacuationPerHour(3, 1f);

            Assert.AreEqual(one * 3f, three, 1e-3f);
            Assert.AreEqual(0f, MedicalSystem.EvacuationPerHour(0, 1f), 1e-6f);
        }

        [Test]
        public void Medical_DescribeCasualties_ShowsRatios()
        {
            string text = MedicalSystem.DescribeCasualties(20, 40, 40, 100);

            Assert.That(text, Does.Contain("قتلى"));
            Assert.That(text, Does.Contain("جرحى"));
        }

        // ═══════════════════════ ExplosionSystem ═══════════════════════

        [Test]
        public void Explosion_CoversPoint_InsideRadiusWithoutCover()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);
            Assert.IsTrue(ExplosionSystem.CoversPoint(art, 0f, 0f, 10f, 10f, behindHardCover: false));
        }

        [Test]
        public void Explosion_DoesNotCover_OutsideRadiusOrBehindCover()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);

            Assert.IsFalse(ExplosionSystem.CoversPoint(art, 0f, 0f, 100f, 0f, false));
            Assert.IsFalse(ExplosionSystem.CoversPoint(art, 0f, 0f, 5f, 0f, behindHardCover: true));
            Assert.IsFalse(ExplosionSystem.CoversPoint(null, 0f, 0f, 5f, 0f, false));
        }

        [Test]
        public void Explosion_ResolveBlast_AssignsMoreCasualtiesNearCenter()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);

            ExplosionSystem.BlastTarget[] targets =
            {
                new ExplosionSystem.BlastTarget(0f, 0f, 0f, 150, false),
                new ExplosionSystem.BlastTarget(30f, 0f, 0f, 150, false)
            };

            float[] results = new float[2];

            ExplosionSystem.ResolveBlast(art, 0f, 0f, targets, results);

            Assert.Greater(results[0], results[1], "مركز الانفجار أخطر من الحافة");
        }

        [Test]
        public void Explosion_ResolveBlast_HardCoverReducesCasualties()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);

            ExplosionSystem.BlastTarget[] exposed =
            {
                new ExplosionSystem.BlastTarget(5f, 0f, 0f, 150, false)
            };

            ExplosionSystem.BlastTarget[] covered =
            {
                new ExplosionSystem.BlastTarget(5f, 0f, 0f, 150, true)
            };

            float[] a = new float[1];
            float[] b = new float[1];

            ExplosionSystem.ResolveBlast(art, 0f, 0f, exposed, a);
            ExplosionSystem.ResolveBlast(art, 0f, 0f, covered, b);

            Assert.Less(b[0], a[0], "الاحتماء الصلب يقلل الإصابات");
        }

        [Test]
        public void Explosion_ResolveBlast_NullWeapon_ZerosResults()
        {
            ExplosionSystem.BlastTarget[] targets =
            {
                new ExplosionSystem.BlastTarget(0f, 0f, 0f, 150, false)
            };

            float[] results = { 99f };

            ExplosionSystem.ResolveBlast(null, 0f, 0f, targets, results);

            Assert.AreEqual(0f, results[0], 1e-6f);
        }

        [Test]
        public void Explosion_ResolveBlast_ShortResultsSpan_Throws()
        {
            WeaponDefinition art = Artillery();
            ExplosionSystem.BlastTarget[] targets =
            {
                new ExplosionSystem.BlastTarget(0f, 0f, 0f, 150, false),
                new ExplosionSystem.BlastTarget(10f, 0f, 0f, 150, false)
            };

            float[] tooShort = new float[1];

            Assert.Throws<System.ArgumentException>(() =>
                ExplosionSystem.ResolveBlast(art, 0f, 0f, targets, tooShort));
        }

        [Test]
        public void Explosion_VisualIntensity_DecreasesWithDistance()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);

            Assert.AreEqual(1f, ExplosionSystem.VisualIntensity(art, 0f), 1e-4f);
            Assert.AreEqual(0f, ExplosionSystem.VisualIntensity(art, 40f), 1e-4f);
            Assert.Greater(ExplosionSystem.VisualIntensity(art, 10f),
                ExplosionSystem.VisualIntensity(art, 30f));
        }
    }
}
