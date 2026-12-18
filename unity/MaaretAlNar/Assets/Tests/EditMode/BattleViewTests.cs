using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات بناء الصورة العملياتية.
    ///
    /// الصورة هي **مدخل** القائد؛ لو كانت خاطئة، فكل قراراته خاطئة بلا
    /// أن يظهر خلل في كود القائد نفسه. لذلك تُختبر منفصلة.
    /// </summary>
    public sealed class BattleViewTests
    {
        private static FakeUnit Unit(int id, Affiliation side, float east, float north,
            int strength = 100, bool effective = true, bool routed = false) => new()
        {
            Id = id,
            Side = side,
            EastMeters = east,
            NorthMeters = north,
            Strength = strength,
            InitialStrength = 100,
            IsCombatEffective = effective,
            IsRouted = routed,
            Morale = 80f
        };

        /// <summary>القوى تُجمع بشكل صحيح لكل جانب.</summary>
        [Test]
        public void Build_SumsStrengthsPerSide()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0f, 0f, 100),
                Unit(2, Affiliation.Friendly, 0f, 100f, 150),
                Unit(3, Affiliation.Hostile, 0f, 3000f, 200)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.AreEqual(250f, picture.FriendlyStrength, 0.1f);
            Assert.AreEqual(200f, picture.HostileStrength, 0.1f);
        }

        /// <summary>المراكز تُحسب كمتوسط الموقعين.</summary>
        [Test]
        public void Build_ComputesCenters()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0f, 0f),
                Unit(2, Affiliation.Friendly, 0f, 1000f),
                Unit(3, Affiliation.Hostile, 0f, 3000f)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.AreEqual(500f, picture.FriendlyCenterNorth, 0.1f);
            Assert.AreEqual(3000f, picture.HostileCenterNorth, 0.1f);
        }

        /// <summary>الوحدات الفعّالة تُعدّ منفصلة عن الكل.</summary>
        [Test]
        public void Build_CountsEffectiveSeparately()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0f, 0f, effective: true),
                Unit(2, Affiliation.Friendly, 0f, 100f, effective: false),
                Unit(3, Affiliation.Hostile, 0f, 3000f, effective: true)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.AreEqual(2, picture.FriendlyEffective,
                "عدّ غير الفعّالة ضمن الفعّالة — القائد سيبالغ في قوته");
        }

        /// <summary>
        /// **معيار قبول:** جناح بلا دفاع يُكتشَف كمكشوف.
        ///
        /// نبني وضعًا فيه كل قواتنا شمالًا وكل قوات العدو جنوبًا:
        /// الشمال لنا بلا مقاومة ← مكشوف للاستغلال.
        /// </summary>
        [Test]
        public void Build_DetectsUnexposedEnemyFlank()
        {
            var units = new List<IAiUnitView>
            {
                // لنا: 4 وحدات شمالًا، بعيدًا جدًا
                Unit(1, Affiliation.Friendly, 0f, 2000f),
                Unit(2, Affiliation.Friendly, 500f, 2100f),
                Unit(3, Affiliation.Friendly, 1000f, 2200f),
                Unit(4, Affiliation.Friendly, 1500f, 2300f),

                // العدو: 2 وحدات جنوبًا (لا شيء شمالًا)
                Unit(5, Affiliation.Hostile, 0f, -3000f),
                Unit(6, Affiliation.Hostile, 500f, -3100f)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.IsTrue(picture.NorthFlankExposed || picture.SouthFlankExposed,
                $"لا جناح مكشوف رغم أن العدو كله في ناحية " +
                $"(مركزنا {picture.FriendlyCenterNorth:F0}، مركزهم {picture.HostileCenterNorth:F0})");
        }

        /// <summary>
        /// قوات متوازنة على الجناحين لا تُنتج «جناحًا مكشوفًا» كاذبًا.
        ///
        /// هذا الاختبار يمنع إيجابيات كاذبة: قائد يرى ثغرة في كل وضع
        /// يهاجم دائمًا بلا تفكير.
        /// </summary>
        [Test]
        public void Build_BalancedForces_NoFalseFlank()
        {
            var units = new List<IAiUnitView>();

            // جانبان متوازنان: 3 شمالًا و3 جنوبًا لكل جانب
            for (int i = 0; i < 3; i++)
            {
                units.Add(Unit(10 + i, Affiliation.Friendly, i * 100f, 1500f));
                units.Add(Unit(20 + i, Affiliation.Friendly, i * 100f, -1500f));
                units.Add(Unit(30 + i, Affiliation.Hostile, i * 100f, 2500f));
                units.Add(Unit(40 + i, Affiliation.Hostile, i * 100f, -2500f));
            }

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.IsFalse(picture.NorthFlankExposed,
                "جناح شمالي «مكشوف» رغم التوازن التام");
            Assert.IsFalse(picture.SouthFlankExposed,
                "جناح جنوبي «مكشوف» رغم التوازن التام");
        }

        /// <summary>
        /// جيشان في نفس الشريط العرضي لا يُنتج جناحًا مكشوفًا،
        /// لأن «شمال/جنوب» بلا معنى حين يتداخل التشكيلان.
        /// </summary>
        [Test]
        public void Build_OverlappingFronts_NoFlankSplit()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0f, 0f),
                Unit(2, Affiliation.Hostile, 100f, 0f)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.IsFalse(picture.NorthFlankExposed);
            Assert.IsFalse(picture.SouthFlankExposed);
        }

        /// <summary>نسبة القوة صحيحة (نسبة، لا فرق).</summary>
        [Test]
        public void Build_StrengthRatioIsRelative()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0f, 0f, 500),
                Unit(2, Affiliation.Hostile, 0f, 3000f, 1000)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Friendly);

            Assert.AreEqual(0.5f, picture.StrengthRatio, 0.01f);
            Assert.IsTrue(picture.Outnumbered);
            Assert.IsFalse(picture.Overwhelming);
        }

        /// <summary>قائمة فارغة لا تُسبب قسمة على صفر.</summary>
        [Test]
        public void Build_EmptyList_DoesNotThrow()
        {
            OperationalPicture picture =
                BattleView.Build(new List<IAiUnitView>(), Affiliation.Friendly);

            Assert.AreEqual(0f, picture.FriendlyStrength, 0.01f);
            Assert.AreEqual(1f, picture.StrengthRatio, 0.01f);
        }

        /// <summary>null يُرفض بوضوح.</summary>
        [Test]
        public void Build_Null_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(
                () => BattleView.Build(null, Affiliation.Friendly));
        }

        /// <summary>القائد يرى العدو من جانبنا (الأطراف غير مقلوبة).</summary>
        [Test]
        public void Build_FromHostilePerspective_SwapsSides()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0f, 0f, 100),
                Unit(2, Affiliation.Hostile, 0f, 3000f, 300)
            };

            OperationalPicture picture = BattleView.Build(units, Affiliation.Hostile);

            Assert.AreEqual(300f, picture.FriendlyStrength, 0.1f,
                "من منظور العدو، «قواتنا» يجب أن تكون وحدات العدو");
            Assert.AreEqual(100f, picture.HostileStrength, 0.1f);
        }
    }
}
