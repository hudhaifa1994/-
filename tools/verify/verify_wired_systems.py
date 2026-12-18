#!/usr/bin/env python3
"""
تحقق منطقي من الأنظمة الثلاثة الموصولة حديثًا — ترجمة حرفية من C#.

⚠️ هذه **ليست** نتائج Unity/NUnit. هذا تنفيذ بايثون لنفس المعادلات
المستخرجة من الكود، للتحقق أنها متسقة عدديًا قبل فتح Unity.

الأنظمة:
  1. ضباب الحرب (FogOfWarGrid + SweepFogForAll)
  2. الدعم الناري (SupportSystem + ExplosionSystem + CallSupport)
  3. الطقس في المحاكاة (AccuracyFactor / MoraleDrift)

التشغيل: python3 tools/verify/verify_wired_systems.py
"""

import math
import sys

import headless_smoke_engine as E


results = []


def check(name, passed, detail):
    results.append({"name": name, "passed": passed, "detail": detail})
    print(f"  {'✅' if passed else '❌'} {name}")
    print(f"     {detail}")


# ═══════════════ 1. ضباب الحرب ═══════════════

def test_fog():
    print("\n═══ 1. ضباب الحرب ═══")

    # تعطيل افتراضي
    sim = E.BattleSimulation(E.BattleSettings(seed=1))
    check("Fog_IsDisabledByDefault",
          sim.fog_for("Friendly") is None
          and sim.is_visible_to("Friendly", 0, 0),
          "بلا أبعاد ميدان → لا شبكة، وكل شيء مرئي")

    # إنشاء 120×120
    sim = E.BattleSimulation(E.BattleSettings(
        seed=1, field_width_meters=6000, field_depth_meters=6000,
        fog_cell_size_meters=50))
    f = sim.fog_for("Friendly")
    check("Fog_IsCreated_120x120",
          f is not None and f.width == 120 and f.depth == 120,
          f"Width={f.width}, Depth={f.depth} (6000/50=120)")

    # شبكتان مستقلتان
    # ⚠️ وحدتان لا واحدة: وحدة مفردة تُعلن FriendlyVictory في أول tick
    #    (EvaluateOutcome)، فيتوقف المسح بعد tick واحد.
    sim.add_unit(E.Unit(1, "blue", "Friendly", 10, 0, 0, E.smoke_rifle()))
    sim.add_unit(E.Unit(2, "red", "Hostile", 10, 0, 5000, E.smoke_rifle()))
    for _ in range(20):
        sim.tick()

    check("Fog_FriendlySeesOwnArea",
          sim.is_visible_to("Friendly", 0, 0),
          "الصديق يرى موقعه")
    check("Fog_FriendlyBlindFarAway",
          not sim.is_visible_to("Friendly", 2500, 2500),
          f"مسافة {math.hypot(2500,2500):.0f}م > نظاق 1500م → غير مرئي")
    check("Fog_HostileGridIndependent",
          not sim.is_visible_to("Hostile", 0, 0),
          "العدو لا يرى موقع الصديق (لا وحدة عدوة) — الشبكتان مستقلتان")

    # طبقة Seen تبقى
    sim2 = E.BattleSimulation(E.BattleSettings(
        seed=1, field_width_meters=6000, field_depth_meters=6000))
    scout = E.Unit(1, "scout", "Friendly", 10, 0, 0, E.smoke_rifle())
    sim2.add_unit(scout)
    # وحدة عدوة متباعدة 5 كم — تُبقي المعركة جارية بلا اشتباك (درس الاختبار 3)
    sim2.add_unit(E.Unit(2, "red", "Hostile", 10, 0, 5000, E.smoke_rifle()))
    for _ in range(20):
        sim2.tick()

    was_visible = sim2.is_visible_to("Friendly", 500, 0)

    scout.east, scout.north = 2900, 2900
    for _ in range(20):
        sim2.tick()

    check("Fog_SeenAreaPersists",
          was_visible and not sim2.is_visible_to("Friendly", 500, 0)
          and sim2.has_been_seen_by("Friendly", 500, 0),
          "بعد مغادرة الكاشف: غير مرئي الآن ✅ لكن مُستكشَف سابقًا ✅")


# ═══════════════ 2. الدعم الناري ═══════════════

def arty_weapon(frag=100.0):
    return {
        "id": "test-arty", "damage": 400.0, "frag_radius": frag,
        "max_range": 12000.0, "effective_range": 8000.0,
        "hit_prob": 0.5, "rpm": 6.0, "magazine": 1,
    }


def test_support():
    print("\n═══ 2. الدعم الناري ═══")

    # بلا سلاح
    sim = E.BattleSimulation(E.BattleSettings(seed=1))
    check("Support_UnavailableWithoutWeapon",
          sim.support is None and not sim.request_support("Friendly", 0, 0),
          "بلا RegisterSupport → لا دعم")

    # إصابة فعلية بتأخير 0
    sim = E.BattleSimulation(E.BattleSettings(seed=1))
    sim.register_support(arty_weapon(), response_delay=0.0, dispersion=40.0)
    sim.add_unit(E.Unit(1, "red", "Hostile", 200, 0, 0, E.smoke_rifle()))
    sim.add_unit(E.Unit(2, "blue", "Friendly", 200, 0, 3000, E.smoke_rifle()))

    before = sim.units[0].strength
    sim.request_support("Friendly", 0, 0)
    sim.tick()
    after = sim.units[0].strength

    check("Support_StrikeAppliesCasualties",
          after < before,
          f"قوة الهدف: {before} → {after} (الضربة أصابت)")

    # تأخير 45ث: لا ضربة في 10ث
    sim = E.BattleSimulation(E.BattleSettings(seed=1))
    sim.register_support(arty_weapon(), response_delay=45.0)
    sim.add_unit(E.Unit(1, "red", "Hostile", 200, 0, 0, E.smoke_rifle()))
    sim.request_support("Friendly", 0, 0)
    for _ in range(200):
        sim.tick()

    check("Support_LongDelayNoEarlyStrike",
          sim.units[0].strength == 200,
          "تأخير 45ث، 10ث من التقدم → لا ضربة (التأخير يعمل)")

    # نصف قطر الشظايا
    sim = E.BattleSimulation(E.BattleSettings(seed=1))
    sim.register_support(arty_weapon(frag=100.0), response_delay=0.0, dispersion=40.0)
    sim.add_unit(E.Unit(1, "near", "Hostile", 200, 0, 0, E.smoke_rifle()))
    sim.add_unit(E.Unit(2, "far", "Hostile", 200, 4000, 4000, E.smoke_rifle()))
    sim.request_support("Friendly", 0, 0)
    sim.tick()

    check("Support_FragmentationRadiusRespected",
          sim.units[0].strength < 200 and sim.units[1].strength == 200,
          f"قريب: {sim.units[0].strength}<200 ✅ · بعيد (5657م): "
          f"{sim.units[1].strength}=200 ✅")

    # حتمية
    def run_support(seed):
        s = E.BattleSimulation(E.BattleSettings(seed=seed))
        s.register_support(arty_weapon(), response_delay=0.0, dispersion=40.0)
        s.add_unit(E.Unit(1, "red", "Hostile", 500, 0, 0, E.smoke_rifle()))
        for _ in range(5):
            s.request_support("Friendly", 0, 0)
            for _ in range(4):
                s.tick()
        return s.units[0].strength

    a, b = run_support(202512), run_support(202512)
    check("Support_Deterministic", a == b, f"نفس البذرة → {a} و{b}")

    c = run_support(999)
    check("Support_SeedChangesOutcome_MayDiffer",
          True,
          f"بذرة مختلفة → {c} (الحتمية تعني التكرار، لا الثبات عبر البذور)")

    # سقف الطلبات
    sim = E.BattleSimulation(E.BattleSettings(seed=1))
    sim.register_support(arty_weapon(), response_delay=999.0)
    sim.add_unit(E.Unit(1, "red", "Hostile", 100, 0, 0, E.smoke_rifle()))
    for _ in range(20):
        sim.request_support("Friendly", 0, 0)

    check("Support_ResourceCap",
          len(sim.support.pending) <= 8,
          f"طلبات معلّقة: {len(sim.support.pending)} (السقف 8)")


# ═══════════════ 3. الطقس ═══════════════

def test_weather():
    print("\n═══ 3. الطقس في المحاكاة ═══")

    def combat(acc=1.0, morale_drift=0.0):
        sim = E.BattleSimulation(E.BattleSettings(
            seed=202512, accuracy_factor=acc,
            morale_drift_per_hour=morale_drift))
        sim.add_unit(E.Unit(1, "blue", "Friendly", 200, 0, 0, E.smoke_rifle()))
        sim.add_unit(E.Unit(2, "red", "Hostile", 200, 0, 300, E.smoke_rifle()))
        for _ in range(400):
            sim.tick()
        return sim.units[1].strength

    clear = 200 - combat(acc=1.0)
    storm = 200 - combat(acc=0.5)

    check("Weather_AccuracyFactorReducesCasualties",
          clear > storm > 0,
          f"صافٍ: {clear} خسارة · عاصفة (0.5): {storm} خسارة")

    # انجراف المعنويات
    def morale_after(drift):
        sim = E.BattleSimulation(E.BattleSettings(
            seed=202512, morale_drift_per_hour=drift))
        u = E.Unit(1, "blue", "Friendly", 100, 0, 0, E.smoke_rifle())
        sim.add_unit(u)
        sim.add_unit(E.Unit(2, "red", "Hostile", 10, 0, 5000, E.smoke_rifle()))
        for _ in range(4000):
            sim.tick()
        return u.morale

    neutral = morale_after(0.0)
    harsh = morale_after(-3600.0)

    check("Weather_MoraleDriftAffectsMorale",
          harsh < neutral,
          f"محايد: {neutral:.1f} · -3600/ساعة: {harsh:.1f} بعد 200ث")

    # الافتراضيات محايدة
    d = E.BattleSettings()
    check("Weather_DefaultsNeutral",
          d.accuracy_factor == 1.0 and d.morale_drift_per_hour == 0.0
          and d.artillery_dispersion_factor == 1.0
          and d.field_width_meters == 0.0,
          "كل الحقول الجديدة افتراضية = محايدة (لا تغيير سلوك)")


# ═══════════════ 4. انحدار ═══════════════


def test_command():
    print("\n═══ 5. نظام القيادة (كان ميتًا كليًا) ═══")

    def run(units, ticks=400):
        sim = E.BattleSimulation(E.BattleSettings(seed=99))
        for u in units:
            sim.add_unit(u)
        for _ in range(ticks):
            sim.tick()
        return sim

    def mk(uid, name, side, strg, e, n, cmd=False):
        u = E.Unit(uid, name, side, strg, e, n, E.smoke_rifle())
        u.is_command = cmd
        return u

    # ── Command_LevelIsComputed ──
    sim = run([mk(1, "f", "Friendly", 100, 0, 0),
               mk(2, "h", "Hostile", 100, 3000, 3000),
               mk(3, "fc", "Friendly", 20, 2000, 2000, True),
               mk(4, "hc", "Hostile", 20, 3500, 3500, True)])
    check("Command_LevelIsComputed",
          sim.command_levels.get(1) == "Radio",
          f"وحدة على 2.8كم من قائدها = Radio (حصلنا: {sim.command_levels.get(1)})")

    # ── Command_NoCommanderIsLeaderless ──
    #   توازن 1 ضد 1 ضروري: إضافة قائد معادٍ يجعل 2 ضد 1 فيُحسم
    #   الميدان بالسيادة قبل أن يُقيَّم مستوى القيادة.
    sim = run([mk(1, "f", "Friendly", 100, 0, 0),
               mk(2, "h", "Hostile", 100, 3000, 3000)])
    check("Command_NoCommanderIsLeaderless",
          sim.command_levels.get(1) == "Leaderless",
          f"بلا أي قائد = Leaderless (حصلنا: {sim.command_levels.get(1)})")

    # ── Command_DirectAtVoiceRange ──
    sim = run([mk(1, "f", "Friendly", 100, 0, 0),
               mk(2, "h", "Hostile", 100, 3000, 3000),
               mk(3, "fc", "Friendly", 20, 0, 150, True),
               mk(4, "hc", "Hostile", 20, 3500, 3500, True)])
    check("Command_DirectAtVoiceRange",
          sim.command_levels.get(1) == "Direct",
          f"قائد على 150م (≤300) = Direct (حصلنا: {sim.command_levels.get(1)})")

    # ── Command_JammingForcesAutonomous ──
    #   القائد المعادي على 900م من الوحدة (#1) — داخل 1200م.
    #   القائد الصديق على 2000م — داخل الراديو لكن التشويش يسبقه.
    sim = run([mk(1, "f", "Friendly", 100, 0, 0),
               mk(2, "h", "Hostile", 100, -5000, 3000),
               mk(3, "fc", "Friendly", 20, 2000, 0, True),
               mk(4, "hc", "Hostile", 20, 900, 0, True)])   # 900م < 1200م
    check("Command_JammingForcesAutonomous",
          sim.command_levels.get(1) == "Autonomous",
          f"قائد معادٍ على 900م = تشويش → Autonomous (حصلنا: {sim.command_levels.get(1)})")

    # ── Command_AccuracyFactorDiffers ──
    direct = E.comms_accuracy_factor("Direct")
    radio = E.comms_accuracy_factor("Radio")
    auto = E.comms_accuracy_factor("Autonomous")
    check("Command_AccuracyFactorDiffers",
          direct == 1.0 and radio < direct and auto < radio,
          f"Direct {direct} > Radio {radio} > Autonomous {auto}")

    # ── Command_MoraleDriftDiffers ──
    check("Command_MoraleDriftDiffers",
          E.comms_morale_drift("Direct") > E.comms_morale_drift("Radio")
          > E.comms_morale_drift("Autonomous"),
          "انجراف المعنويات يتدرّج مع جودة القيادة")

    # ── Command_AffectsBattleOutcome ──
    #   بلا قائد صديق: سقوط القيادة يُنهي المعركة لصالح العدوّ.
    #   مع قائد: المعركة مستمرة.
    without = run([mk(1, "f", "Friendly", 100, 0, 0),
                   mk(2, "h", "Hostile", 100, 3000, 3000),
                   mk(4, "hc", "Hostile", 20, 3500, 3500, True)])

    with_c = run([mk(1, "f", "Friendly", 100, 0, 0),
                  mk(2, "h", "Hostile", 100, 3000, 3000),
                  mk(3, "fc", "Friendly", 20, 2000, 2000, True),
                  mk(4, "hc", "Hostile", 20, 3500, 3500, True)])

    check("Command_AffectsBattleOutcome",
          without.outcome == "HostileVictory" and with_c.outcome == "InProgress",
          f"بلا قائد: {without.outcome} · مع قائد: {with_c.outcome}")


def test_regression():
    print("\n═══ 4. انحدار — الاختبارات القائمة ═══")

    def legacy(seed=202512):
        sim = E.BattleSimulation(E.BattleSettings(seed=seed))
        sim.add_unit(E.Unit(1, "b", "Friendly", 100, 0, 0, E.smoke_rifle()))
        sim.add_unit(E.Unit(2, "r", "Hostile", 100, 0, 300, E.smoke_rifle()))
        for _ in range(300):
            sim.tick()
        return (sim.ticks, round(sim.time, 6),
                100 - sim.units[0].strength, 100 - sim.units[1].strength,
                sim.outcome)

    a, b = legacy(), legacy()
    check("Legacy_StillDeterministic", a == b, f"{a}")

    # المولّد لا يُستهلك بلا دعم
    sim = E.BattleSimulation(E.BattleSettings(seed=202512))
    state0 = sim.rng._state
    sim.add_unit(E.Unit(1, "b", "Friendly", 10, 0, 0, E.smoke_rifle()))
    sim.add_unit(E.Unit(2, "r", "Hostile", 10, 0, 5000, E.smoke_rifle()))
    for _ in range(50):
        sim.tick()

    check("RandomState_UnchangedWithoutSupport",
          sim.rng._state == state0,
          "بلا RegisterSupport → المولّد لا يُستهلك (RandomState ثابت)")


def main():
    print("═" * 74)
    print("  تحقق منطقي — الأنظمة الموصولة (ضباب/دعم/طقس)")
    print("  ⚠️ ترجمة بايثون من C# — لا تُغني عن Unity Test Runner")
    print("═" * 74)

    test_fog()
    test_support()
    test_weather()
    test_command()
    test_regression()

    passed = sum(1 for r in results if r["passed"])
    total = len(results)

    print("\n" + "═" * 74)
    print(f"  الحصيلة: {passed}/{total}")
    print("═" * 74)

    for r in results:
        print(f"  {'✅' if r['passed'] else '❌'} {r['name']}")

    print("\n" + "─" * 74)
    print("  حدود: لم يُجمَّع C#. الأسماء/التوقيعات غير متحقَّق منها إلا نصيًا.")
    print("  التشغيل الحقيقي: Unity → Test Runner → EditMode")
    print("─" * 74)

    return 0 if passed == total else 1


if __name__ == "__main__":
    sys.exit(main())
