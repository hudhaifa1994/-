#!/usr/bin/env python3
"""
منفّذ HeadlessSmokeTests منطقيًا — ترجمة حرفية من C# إلى بايثون.

⚠️ هذا **لا يُشغّل C# ولا NUnit**. لا يوجد وقت تشغيل .NET في هذه البيئة:
لا dotnet/mono/csc/msbuild، وdot.net وpackages.microsoft.com وnuget.org
وarchive.ubuntu.com محجوبة (HTTP 000)، وإصدارات GitHub لـdotnet بلا assets.
pythonnet فشل لغياب CLR، وحزمة npm csharp-compiler وهمية (351 بايت).

هذا الملف يُعيد تنفيذ **الرياضيات والمنطق** الذي تقيسه الاختبارات الثمانية،
مستخرجًا سطرًا بسطر من الكود الحقيقي:
  BattleSimulation.Tick ............ BattleSimulation.cs:273-315
  BattleSimulation.RunDetection .... BattleSimulation.cs:328-399
  BattleSimulation.RunEngagements .. BattleSimulation.cs:430-500
  BattleSimulation.AccumulateAttrition ... :556-560
  BattleSimulation.RealizeCasualties .... :573-600
  BattleSimulation.EvaluateOutcome ...... :766-822
  BattleSettings defaults ......... :16-54
  Engagement.ResolveTick ........... Engagement.cs:112-184
  Ballistics.HitProbability/TrainingFactor ... Ballistics.cs:42-170
  DeterministicRandom .............. DeterministicRandom.cs:20-90
  MoraleModel.AccuracyFactor ....... MoraleModel.cs:141-145
  DetectionSystem.EffectiveRange ... DetectionSystem.cs:59-60

ما يُثبته: صحة المعايرة والحتمية وبنيوية التجميع.
ما لا يُثبته: أن C# يُترجم. ذلك يحتاج Unity.
"""

import math
import sys

MASK64 = (1 << 64) - 1
MASK32 = (1 << 32) - 1


# ═══════════════ DeterministicRandom (xorshift64*) ═══════════════
class DeterministicRandom:
    GOLDEN = 0x9E3779B97F4A7C15
    MULT = 0x2545F4914F6CDD1D

    def __init__(self, seed):
        if seed == 0:
            self._state = self.GOLDEN
        else:
            self._state = ((seed & MASK32) * self.MULT) & MASK64
        self.seed = seed
        for _ in range(4):
            self.next_uint()

    def next_uint(self):
        x = self._state
        x ^= (x >> 12); x &= MASK64
        x ^= (x << 25) & MASK64; x &= MASK64
        x ^= (x >> 27); x &= MASK64
        self._state = x
        return (x * self.MULT) & MASK64

    def next_float(self):
        return (self.next_uint() >> 11) * (1.0 / 9007199254740992.0)

    # مرادف: C# يُسمّيها NextDouble (تعيد double)، بايثون float = double.
    def next_double(self):
        return self.next_float()


# ═══════════════ SimMath ═══════════════
def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def clamp01(v):
    return clamp(v, 0.0, 1.0)


def lerp(a, b, t):
    return a + (b - a) * t


# ═══════════════ Ballistics ═══════════════
REFERENCE_RANGE = 100.0
MIN_HIT_PROB = 0.01
MAX_HIT_PROB = 0.95
TRAINING = {"Conscript": 0.55, "Regular": 0.80, "Veteran": 1.00, "Elite": 1.15}


def training_factor(level):
    return TRAINING.get(level, 0.80)


def hit_probability(weapon, distance, target_moving=False, target_size=1.0,
                    accuracy_mult=1.0, training_f=1.0):
    if distance <= 0.0:
        return MAX_HIT_PROB
    if distance > weapon["max_range"]:
        return 0.0

    ratio = REFERENCE_RANGE / max(1.0, distance)
    distance_factor = math.pow(clamp(ratio, 0.02, 1.0), 1.4)

    if distance > weapon["effective_range"]:
        over = (distance - weapon["effective_range"]) / max(
            1.0, weapon["max_range"] - weapon["effective_range"])
        distance_factor *= 1.0 - clamp01(over) * 0.7

    moving_factor = 0.55 if target_moving else 1.0
    size_factor = clamp(target_size, 0.5, 5.0)

    p = (weapon["hit_prob"] * distance_factor * moving_factor * size_factor
         * clamp(accuracy_mult, 0.05, 1.5)
         * clamp(training_f, 0.25, 1.3))

    return clamp(p, MIN_HIT_PROB, MAX_HIT_PROB)


# ═══════════════ Engagement.ResolveTick ═══════════════
FIRE_FRACTION = 0.03
CASUALTY_DAMAGE_SCALE = 400.0
SUPPRESSION_PER_ROUND = 0.01
MAGAZINES_CARRIED = 6          # Engagement.cs:67
SUPPRESSION_DECAY = 12.0       # CombatState.cs:27
UNDER_FIRE_DECAY = 4.0         # CombatState.cs:33


def morale_accuracy_factor(morale):
    """MoraleModel.cs:141-145 — lerp(0.4, 1.0, clamp01(morale/70))"""
    return lerp(0.4, 1.0, clamp01(morale / 70.0))


# ═══════════════ CommsSystem (حرفي من CommsSystem.cs) ═══════════════
# أُضيف بعد تدقيق كشف أن نظام القيادة كان ميتًا كليًا: الدوال الست
# موجودة في C# ومُختبَرة وحدويًا، لكن لا شيء في المحاكاة يستدعيها.
RADIO_RANGE_METERS = 5000.0
VOICE_RANGE_METERS = 300.0
JAMMED_RANGE_METERS = 1200.0

# CommsSystem.CommandLevel
LEVEL_DIRECT = "Direct"
LEVEL_RADIO = "Radio"
LEVEL_AUTONOMOUS = "Autonomous"
LEVEL_LEADERLESS = "Leaderless"


def comms_evaluate(distance, commander_alive, radio_operational,
                   jammed, direct_vision):
    """CommsSystem.Evaluate — ترتيب الفحوص حرفي (سطر 54-72)."""
    if not commander_alive:
        return LEVEL_LEADERLESS
    if direct_vision and distance <= VOICE_RANGE_METERS:
        return LEVEL_DIRECT
    if not radio_operational:
        return LEVEL_AUTONOMOUS
    if jammed and distance < JAMMED_RANGE_METERS:
        return LEVEL_AUTONOMOUS
    return LEVEL_RADIO if distance <= RADIO_RANGE_METERS else LEVEL_AUTONOMOUS


def comms_accuracy_factor(level):
    """CommsSystem.AccuracyFactor"""
    return {LEVEL_DIRECT: 1.0,
            LEVEL_RADIO: 0.92,
            LEVEL_AUTONOMOUS: 0.78}.get(level, 0.65)


def comms_morale_drift(level):
    """CommsSystem.MoraleDriftPerSecond"""
    return {LEVEL_DIRECT: 0.02,
            LEVEL_RADIO: 0.0,
            LEVEL_AUTONOMOUS: -0.05}.get(level, -0.12)


# ═══════════════ MoraleModel (حرفي من MoraleModel.cs) ═══════════════
MIN_MORALE = 0.0
MAX_MORALE = 100.0
RECOVERY_RATE = 0.9
BREAK_THRESHOLD = 20.0
CASUALTY_BREAK_THRESHOLD = 0.40
CASUALTY_MORALE_COEFF = 4.0
RADIO_RANGE_METERS = 5000.0      # CommsSystem.cs:22
SUPPRESSION_MORALE_COEFF = 0.45
LEADERLESS_MORALE_COEFF = 0.55


def morale_update(morale, casualty_ratio, suppression, dt,
                  under_fire, has_commander, training_f, environment_drift):
    """MoraleModel.Update — ترجمة حرفية سطرًا بسطر."""
    if dt <= 0:
        return morale

    # 1. الخسائر: تدهور تربيعي
    if casualty_ratio > 0:
        pressure = casualty_ratio * casualty_ratio * CASUALTY_MORALE_COEFF
        morale -= pressure * dt

    # 2. التثبيت بالنيران
    if suppression > 0:
        pressure = (suppression / 100.0) * SUPPRESSION_MORALE_COEFF
        morale -= pressure * dt

    # 3. القيادة
    if not has_commander:
        morale -= LEADERLESS_MORALE_COEFF * dt

    # 4. البيئة
    morale += environment_drift * dt

    # 5. التعافي
    if not under_fire and suppression < 20.0:
        recovery = RECOVERY_RATE * training_f * (1.25 if has_commander else 0.8)
        morale += recovery * dt

    return clamp(morale, MIN_MORALE, MAX_MORALE)


def suppression_accuracy_factor(suppression):
    """CombatState.cs:102-103 — lerp(1, 0.3, clamp01(s/100))"""
    return lerp(1.0, 0.3, clamp01(suppression / 100.0))


def resolve_tick(weapon, weapon_count, distance, combat, training,
                 accuracy_mult, dt):
    """الترجمة الحرفية لـ Engagement.ResolveTick → (cas, supp, rounds, ok)"""
    if weapon_count <= 0 or dt <= 0.0:
        return (0.0, 0.0, 0.0, False)

    rpm = weapon["rpm"]
    if rpm <= 0.0:
        return (0.0, 0.0, 0.0, False)

    spr = 60.0 / rpm
    theoretical = (dt / spr) * weapon_count * FIRE_FRACTION

    rounds_available = weapon["magazine"] * weapon_count * clamp01(
        combat["ammo_ratio"]) * MAGAZINES_CARRIED

    rounds = min(theoretical, rounds_available)
    if rounds <= 0.0:
        return (0.0, 0.0, 0.0, False)

    rounds *= suppression_accuracy_factor(combat["suppression"])

    tf = training_factor(training) * morale_accuracy_factor(combat["morale"])
    hp = hit_probability(weapon, distance, training_f=tf,
                         accuracy_mult=accuracy_mult)

    expected_hits = rounds * hp
    lethal = clamp(weapon["damage"] / CASUALTY_DAMAGE_SCALE, 0.01, 2.0)
    casualties = expected_hits * lethal

    # SuppressionPower الافتراضي = 20 (WeaponDefinition)
    suppression = weapon.get("suppression_power", 20.0) * rounds * SUPPRESSION_PER_ROUND

    return (casualties, suppression, rounds, True)


# ═══════════════ BattleSettings ═══════════════
class BattleSettings:
    def __init__(self, seed=12345, max_units=2000, los=True, medical=True,
                 tick_rate=20, detection_interval=0.5, visibility=1.0,
                 morale_interval=0.5, supply_interval=10.0,
                 command_interval=2.0,
                 accuracy_factor=1.0, movement_factor=1.0,
                 artillery_dispersion_factor=1.0, morale_drift_per_hour=0.0,
                 wind_speed_mps=0.0, wind_direction_deg=0.0,
                 field_width_meters=0.0, field_depth_meters=0.0,
                 fog_cell_size_meters=50.0):
        self.tick_rate_hz = tick_rate
        self.seed = seed
        self.max_units = max_units
        self.enable_line_of_sight = los
        self.enable_medical = medical
        self.detection_interval = detection_interval
        self.visibility_factor = visibility
        self.morale_interval = morale_interval
        self.supply_interval = supply_interval
        self.command_interval = command_interval

        # ── الأنظمة الموصولة حديثًا ──
        self.accuracy_factor = accuracy_factor
        self.movement_factor = movement_factor
        self.artillery_dispersion_factor = artillery_dispersion_factor
        self.morale_drift_per_hour = morale_drift_per_hour
        self.wind_speed_mps = wind_speed_mps
        self.wind_direction_deg = wind_direction_deg
        self.field_width_meters = field_width_meters
        self.field_depth_meters = field_depth_meters
        self.fog_cell_size_meters = fog_cell_size_meters

    @property
    def tick_milliseconds(self):
        return 1000 // max(1, self.tick_rate_hz)

    @property
    def tick_seconds(self):
        return 1.0 / max(1, self.tick_rate_hz)


# ═══════════════ الوحدة ═══════════════
class Unit:
    def __init__(self, uid, name, side, strength, east, north, weapon):
        self.id = uid
        self.name = name
        self.side = side
        self._strength = strength      # لا بد قبل setter الحالة
        self.initial = strength
        self.east = east
        self.north = north
        self.weapon = weapon
        self.accumulator = 0.0
        self.state = "Fighting" if strength > 0 else "Destroyed"
        self.morale = 80.0
        self.cohesion = 0.9
        self.suppression = 0.0
        self.ammo_ratio = 1.0
        self.target_id = -1
        self.visual_range = 1500.0
        self.weapon_count = strength
        self.is_command = False
        self.training = "Regular"
        self.fired_recently = 0.0

    @property
    def strength(self):
        return self._strength

    @strength.setter
    def strength(self, v):
        self._strength = v
        if v <= 0:
            self.state = "Destroyed"

    @property
    def is_active(self):
        return self.state in ("Fighting", "Frozen")

    @property
    def is_combat_effective(self):
        return self.state == "Fighting" and self._strength > 0

    def distance_to(self, other):
        return math.hypot(self.east - other.east, self.north - other.north)


# ═══════════════ FogOfWarGrid (bit-packed) ═══════════════
class FogOfWarGrid:
    """ترجمة حرفية لـ FogOfWarGrid.cs — طبقتان Seen/Visible."""

    def __init__(self, field_width_m, field_depth_m, cell_size_m=50.0):
        self.cell = max(5.0, cell_size_m)
        self.width = max(1, math.ceil(field_width_m / self.cell))
        self.depth = max(1, math.ceil(field_depth_m / self.cell))
        n = self.width * self.depth
        self._seen = bytearray(n)
        self._visible = bytearray(n)

    @property
    def cell_count(self):
        return self.width * self.depth

    def _clamp(self, v, size):
        i = int(v)
        return 0 if i < 0 else (size - 1 if i >= size else i)

    def index_of(self, east, north):
        x = self._clamp((east + self.width * self.cell * 0.5) / self.cell, self.width)
        z = self._clamp((north + self.depth * self.cell * 0.5) / self.cell, self.depth)
        return z * self.width + x

    def mark_visible(self, idx):
        if 0 <= idx < self.cell_count:
            self._visible[idx] = 1
            self._seen[idx] = 1

    def mark_circle_visible(self, east, north, radius):
        if radius <= 0:
            return
        cr = math.ceil(radius / self.cell)
        c = self.index_of(east, north)
        cx, cz = c % self.width, c // self.width
        r2 = radius * radius

        for dz in range(-cr, cr + 1):
            z = cz + dz
            if z < 0 or z >= self.depth:
                continue
            for dx in range(-cr, cr + 1):
                x = cx + dx
                if x < 0 or x >= self.width:
                    continue
                ce = (x + 0.5) * self.cell - self.width * self.cell * 0.5
                cn = (z + 0.5) * self.cell - self.depth * self.cell * 0.5
                if (ce - east) ** 2 + (cn - north) ** 2 <= r2:
                    self.mark_visible(z * self.width + x)

    def clear_visible(self):
        self._visible = bytearray(len(self._visible))

    def is_visible(self, idx):
        return self._visible[idx] == 1

    def has_been_seen(self, idx):
        return self._seen[idx] == 1

    def is_visible_at(self, east, north):
        return self.is_visible(self.index_of(east, north))

    def has_been_seen_at(self, east, north):
        return self.has_been_seen(self.index_of(east, north))

    @property
    def seen_ratio(self):
        return sum(self._seen) / self.cell_count if self.cell_count else 0.0

    @property
    def visible_ratio(self):
        return sum(self._visible) / self.cell_count if self.cell_count else 0.0


# ═══════════════ SupportSystem ═══════════════
def artillery_casualties(damage, frag_radius, distance, armor_mm=0.0):
    """Engagement.ArtilleryCasualties — حرفيًا."""
    if frag_radius <= 0 or distance > frag_radius:
        return 0.0
    r = frag_radius if frag_radius > 0 else 12.0
    n = distance / r
    t = 1.0 - n
    smooth = t * t * (3.0 - 2.0 * t)
    dmg = 0.1 + 0.9 * smooth
    return damage / CASUALTY_DAMAGE_SCALE * dmg


class SupportSystem:
    """ترجمة حرفية لـ SupportSystem.cs."""

    def __init__(self, weapon, response_delay=45.0, dispersion=40.0, max_pending=8):
        self.weapon = weapon
        self.delay = max(0.0, response_delay)
        self.dispersion = max(0.0, dispersion)
        self.max_pending = max(1, max_pending)
        self.pending = []
        self.recent = []

    @property
    def is_available(self):
        return self.weapon is not None

    def request(self, requester_id, side, east, north, now, shells=4):
        if self.weapon is None or len(self.pending) >= self.max_pending:
            return False
        self.pending.append({
            "requester": requester_id, "side": side,
            "east": east, "north": north,
            "at": now, "impact_at": now + self.delay,
            "shells": max(1, shells),
        })
        return True

    def resolve_due(self, now, targets, rng, apply_casualties):
        if self.weapon is None or not self.pending:
            return 0

        strikes = 0
        for req in list(reversed(self.pending)):
            if now < req["impact_at"]:
                continue
            self.pending.remove(req)

            # انحراف حتمي من المولّد
            angle = rng.next_double() * math.tau
            radius = rng.next_double() * self.dispersion
            be = req["east"] + math.cos(angle) * radius
            bn = req["north"] + math.sin(angle) * radius

            total = 0
            affected = 0
            frag = self.weapon.get("frag_radius", 0.0)

            for i, tgt in enumerate(targets):
                if tgt["strength"] <= 0:
                    continue
                d = math.hypot(tgt["east"] - be, tgt["north"] - bn)
                if d > frag:
                    continue
                cas = artillery_casualties(
                    self.weapon["damage"], frag, d, tgt.get("armor", 0.0))
                cas *= math.sqrt(max(1, req["shells"]))
                whole = int(round(cas))
                if whole <= 0:
                    continue
                whole = min(whole, tgt["strength"])
                apply_casualties(i, whole)
                affected += 1
                total += whole

            self.recent.append({"east": be, "north": bn,
                                "casualties": total, "affected": affected})
            strikes += 1

        return strikes


# ═══════════════ DetectionSystem ═══════════════
def effective_range(visual_range, visibility_factor):
    return max(50.0, visual_range * clamp(visibility_factor, 0.1, 1.0))


# ═══════════════ SupplyModel.AmmoEffectiveness ═══════════════
FREEZE_AMMO_THRESHOLD = 0.05


def ammo_effectiveness(ammo_ratio):
    """SupplyModel.cs:61-68"""
    if ammo_ratio <= FREEZE_AMMO_THRESHOLD:
        return 0.0
    if ammo_ratio >= 0.75:
        return 1.0
    return clamp01((ammo_ratio - FREEZE_AMMO_THRESHOLD)
                   / (0.75 - FREEZE_AMMO_THRESHOLD))


# ═══════════════ BattleSimulation ═══════════════
class BattleSimulation:
    def __init__(self, settings):
        self.s = settings
        self.units = []
        self.ticks = 0
        self.time = 0.0
        self.outcome = "InProgress"
        self.rng = DeterministicRandom(settings.seed)
        self.detection_accum = 0.0
        self.morale_accum = 0.0
        self.command_accum = 0.0
        # مستوى القيادة لكل وحدة (نفس _commandLevels في C#)
        self.command_levels = {}

        # ── ضباب الحرب (نفس منطق InitFog في C#) ──
        if settings.field_width_meters > 0:
            w = settings.field_width_meters
            d = (settings.field_depth_meters
                 if settings.field_depth_meters > 0 else w)
            self.fog_friendly = FogOfWarGrid(w, d, settings.fog_cell_size_meters)
            self.fog_hostile = FogOfWarGrid(w, d, settings.fog_cell_size_meters)
        else:
            self.fog_friendly = None
            self.fog_hostile = None

        # ── الدعم الناري ──
        self.support = None
        self._support_targets = []
        self._support_indices = []

    @property
    def is_finished(self):
        return self.outcome != "InProgress"

    def fog_for(self, side):
        return self.fog_hostile if side == "Hostile" else self.fog_friendly

    def is_visible_to(self, side, east, north):
        fog = self.fog_for(side)
        return fog is None or fog.is_visible_at(east, north)

    def has_been_seen_by(self, side, east, north):
        fog = self.fog_for(side)
        return fog is None or fog.has_been_seen_at(east, north)

    def register_support(self, weapon, response_delay=45.0, dispersion=40.0):
        if weapon is None:
            self.support = None
            return
        disp = dispersion * max(0.1, self.s.artillery_dispersion_factor)
        self.support = SupportSystem(weapon, response_delay, disp)

    def request_support(self, side, east, north, shells=4):
        if self.support is None:
            return False
        return self.support.request(-1, side, east, north, self.time, shells)

    def add_unit(self, u):
        if len(self.units) >= self.s.max_units:
            return False
        if any(x.id == u.id for x in self.units):
            return False
        self.units.append(u)
        return True

    def tick(self):
        # BattleSimulation.cs:273-278 — حرفيًا
        if self.is_finished:
            return

        dt = self.s.tick_seconds
        self.time += dt
        self.ticks += 1

        self.detection_accum += dt
        self.morale_accum += dt
        self.command_accum += dt

        run_detection = self.detection_accum >= self.s.detection_interval
        run_morale = self.morale_accum >= self.s.morale_interval
        run_command = self.command_accum >= self.s.command_interval

        # الزمن المنقضي الفعلي **قبل** التصفير (نفس إصلاح العطل في C#)
        morale_elapsed = self.morale_accum

        if run_detection:
            self.detection_accum = 0.0
        if run_morale:
            self.morale_accum = 0.0
        if run_command:
            self.command_accum = 0.0

        if run_detection:
            self._run_detection()

        # القيادة بعد الكشف: تحتاج direct_vision من نتيجة الكشف
        if run_command:
            self._run_command()

        self._run_engagements(dt)
        self._resolve_support()    # ← الدعم الناري (كان CallSupport ميتًا)
        # الضربة تتراكم في accumulator؛ يجب «تصريفها» بعدها — في C#
        # RunCasualtyResolution تُنادى بعد الدعم في نفس الـ tick.
        self._realize_casualties()

        if run_morale:
            self._run_morale(morale_elapsed)

        self._evaluate_outcome()   # ← تُنادى كل tick بلا حارس

    def _run_command(self):
        """RunCommand — ترجمة لـ BattleSimulation.RunCommand في C#."""
        for u in self.units:
            if u.state == "Destroyed":
                self.command_levels.pop(u.id, None)
                continue

            nearest_commander = None
            nearest_dist = float("inf")
            nearest_enemy_commander = float("inf")

            for o in self.units:
                if o.id == u.id or not o.is_command or o.strength <= 0:
                    continue
                d = u.distance_to(o)
                if o.side == u.side:
                    if d < nearest_dist:
                        nearest_dist, nearest_commander = d, o
                elif d < nearest_enemy_commander:
                    nearest_enemy_commander = d

            commander_alive = nearest_commander is not None
            within_radio = commander_alive and nearest_dist <= RADIO_RANGE_METERS
            jammed = nearest_enemy_commander <= JAMMED_RANGE_METERS
            radio_operational = within_radio and not jammed
            direct_vision = (commander_alive
                             and nearest_dist <= VOICE_RANGE_METERS)

            self.command_levels[u.id] = comms_evaluate(
                nearest_dist if commander_alive else float("inf"),
                commander_alive, radio_operational, jammed, direct_vision)

    def _command_accuracy(self, u):
        """CommandAccuracyOf — 1.0 قبل أول تقييم."""
        level = self.command_levels.get(u.id)
        return 1.0 if level is None else comms_accuracy_factor(level)

    def _run_detection(self):
        # ⚠️ الترتيب حاسم — نفس إصلاح C#:
        #   كان _sweep_fog() في **النهاية** (بعد حلقة الاستهداف)، فيقرأ
        #   الاستهداف ضباب الدورة السابقة. الآن: انظر ثم قرّر.
        self._sweep_fog()

        active = [u for u in self.units if u.is_active]
        for u in self.units:
            u.has_los = False

        for observer in active:
            rng = effective_range(observer.visual_range, self.s.visibility_factor)
            best_score = -1.0
            best = None

            for cand in active:
                if cand.side == observer.side or cand.id == observer.id:
                    continue
                if not cand.is_active:
                    continue

                dist = observer.distance_to(cand)
                firing = cand.fired_recently > 0.0

                if dist > rng and not firing:
                    continue

                # ── ضباب الحرب: حجب ما لا نراه الآن ──
                #   النيران تُفضح (كشف صوتي) فتُتجاوز البوابة عند firing.
                fog = self.fog_for(observer.side)
                if fog is not None and not firing and \
                        not fog.is_visible_at(cand.east, cand.north):
                    continue

                # لا تضاريس: LoS سالك دائمًا ( _terrain == null )
                confidence = 1.0 if dist <= rng else 0.5
                if confidence <= 0.0:
                    continue

                score = confidence * 1000.0 / max(1.0, dist)
                if score > best_score:
                    best_score = score
                    best = cand

            observer.target_id = best.id if best else -1

    def _sweep_fog(self):
        """نفس logic SweepFogForAll في C#."""
        if self.fog_friendly is None and self.fog_hostile is None:
            return

        if self.fog_friendly:
            self.fog_friendly.clear_visible()
        if self.fog_hostile:
            self.fog_hostile.clear_visible()

        for u in self.units:
            if not u.is_active:
                continue
            fog = self.fog_for(u.side)
            if fog is None:
                continue
            rng = effective_range(u.visual_range, self.s.visibility_factor)
            fog.mark_circle_visible(u.east, u.north, rng)

    def _resolve_support(self):
        """نفس logic ResolveSupportStrikes في C#."""
        if self.support is None or not self.support.pending:
            return

        self._support_targets = []
        self._support_indices = []

        for i, u in enumerate(self.units):
            if u.strength <= 0:
                continue
            self._support_targets.append({
                "east": u.east, "north": u.north,
                "armor": 0.0, "strength": u.strength,
            })
            self._support_indices.append(i)

        if not self._support_targets:
            return

        def apply(si, cas):
            if 0 <= si < len(self._support_indices):
                idx = self._support_indices[si]
                self.units[idx].accumulator += cas

        self.support.resolve_due(
            self.time, self._support_targets, self.rng, apply)

    def _run_engagements(self, dt):
        pending = []   # (target, casualties, suppression)

        for a in self.units:
            a.fired_recently = 0.0
            if not a.is_active or a.weapon is None:
                continue
            if a.target_id < 0:
                continue

            tgt = next((x for x in self.units if x.id == a.target_id), None)
            if tgt is None or not tgt.is_active:
                continue

            dist = a.distance_to(tgt)
            if dist > a.weapon["max_range"]:
                continue

            combat = {"ammo_ratio": a.ammo_ratio, "suppression": a.suppression,
                      "morale": a.morale}

            # ComputeAccuracyMultiplier — الرؤية × البيئة × الذخيرة × القيادة
            acc_mult = (self.s.visibility_factor
                        * self.s.accuracy_factor
                        * ammo_effectiveness(a.ammo_ratio)
                        * self._command_accuracy(a))

            cas, supp, rounds, ok = resolve_tick(
                a.weapon, a.weapon_count, dist, combat, a.training, acc_mult, dt)

            if not ok or rounds <= 0.0:
                continue

            a.fired_recently = 2.0
            pending.append((tgt, cas, supp))

            # استهلاك الذخيرة (SupplyModel.ConsumeAmmo — تقريب خطي)
            capacity = (a.weapon["magazine"] * max(1, a.weapon_count)
                        * MAGAZINES_CARRIED)
            if capacity > 0:
                a.ammo_ratio = clamp01(a.ammo_ratio - rounds / capacity)

        # المرحلة ب + ج
        for tgt, cas, supp in pending:
            tgt.accumulator += cas
            if supp > 0.0:
                tgt.suppression = clamp(tgt.suppression + supp, 0.0, 100.0)

        # المرحلة د: تدهور التثبيت (CombatState.cs:141-158)
        under_fire = {id(t) for t, _, _ in pending}
        for u in self.units:
            if u.state == "Destroyed":
                continue
            receiving = u.suppression > 0.0 and id(u) in under_fire
            rate = UNDER_FIRE_DECAY if receiving else SUPPRESSION_DECAY
            u.suppression = max(0.0, u.suppression - rate * dt)

        self._realize_casualties()

    def _realize_casualties(self):
        """نفس RealizeCasualties.cs — تطبيق المتراكم ≥ 1 فقط.

        في C# تُنادى داخل RunEngagements **وبعد** الدعم الناري (عبر
        RunCasualtyResolution في حلقة Tick). هنا تُنادى من الاثنين.
        """
        for u in self.units:
            if u.accumulator >= 1.0:
                whole = int(u.accumulator)
                u.accumulator -= whole
                u.strength = max(0, u.strength - whole)

    def _run_morale(self, elapsed):
        """نفس RunMorale في C# — تُنادى كل MoraleIntervalSeconds (0.5ث)
        بـ**الزمن المنقضي** لا بـ dt. العطل الذي أُصلح في C#: كانت تُمرَّر
        dt=0.05 فتعمل المعنويات بعُشر السرعة.
        """
        drift_per_sec = self.s.morale_drift_per_hour / 3600.0

        for u in self.units:
            if u.state == "Destroyed":
                continue

            under_fire = (u.fired_recently > 0.0) or self._is_being_engaged(u)
            has_commander = self._has_nearby_commander(u)

            supply_drift = -0.09 if False else 0.0   # لا SetOutOfSupply في المحرّك المبسّط

            casualty_ratio = (0.0 if u.initial <= 0
                              else clamp01(1.0 - u.strength / u.initial))

            # انجراف القيادة — CommsSystem.MoraleDriftPerSecond
            command_drift = 0.0
            level = self.command_levels.get(u.id)
            if level is not None:
                command_drift = comms_morale_drift(level)

            u.morale = morale_update(
                u.morale, casualty_ratio, u.suppression, elapsed,
                under_fire, has_commander,
                training_factor(u.training),
                supply_drift + drift_per_sec + command_drift)

            # التصنيف: انهيار عند معنويات ≤ 20 أو خسائر ≥ 40%
            if u.strength <= 0:
                u.state = "Destroyed"
            elif u.morale <= BREAK_THRESHOLD or casualty_ratio >= CASUALTY_BREAK_THRESHOLD:
                u.state = "Routed"

    def _is_being_engaged(self, u):
        return u.suppression > 0.0

    def _has_nearby_commander(self, u):
        """HasNearbyCommander — قائد حيّ على مسافة ≤ RadioRangeMeters."""
        for other in self.units:
            if other is u or other.side != u.side:
                continue
            if not other.is_command or not other.is_active:
                continue
            if u.distance_to(other) <= RADIO_RANGE_METERS:
                return True
        return False

    def _evaluate_outcome(self):
        friendly_active = sum(1 for u in self.units
                              if u.side == "Friendly" and u.is_active)
        hostile_active = sum(1 for u in self.units
                             if u.side == "Hostile" and u.is_active)

        if friendly_active == 0 and hostile_active == 0:
            self._finish("Draw")
            return
        if friendly_active == 0:
            self._finish("HostileVictory")
            return
        if hostile_active == 0:
            self._finish("FriendlyVictory")
            return

        domination = 0.90
        f_dom = hostile_active <= max(1.0, friendly_active * (1.0 - domination))
        h_dom = friendly_active <= max(1.0, hostile_active * (1.0 - domination))

        if f_dom and not h_dom:
            self._finish("FriendlyVictory")
            return
        if h_dom and not f_dom:
            self._finish("HostileVictory")
            return

        # ── انهيار معنوي جماعي (MoraleModel.BreakThreshold) ──
        #   كان غائبًا من المحرّك: C# ينهي المعركة إذا هبط متوسط معنويات
        #   جانب كامل إلى ≤ 20 بينما الجانب الآخر فوقه. بغيابه، كانت
        #   المحاكاة تُطيل معارك أنهارت معنويًا — نتائج لا تطابق C#.
        f_morale = [u.morale for u in self.units
                    if u.side == "Friendly" and u.is_active]
        h_morale = [u.morale for u in self.units
                    if u.side == "Hostile" and u.is_active]

        f_coh = (sum(f_morale) / len(f_morale)) if f_morale else 0.0
        h_coh = (sum(h_morale) / len(h_morale)) if h_morale else 0.0

        if f_coh <= BREAK_THRESHOLD and h_coh > BREAK_THRESHOLD:
            self._finish("HostileVictory")
            return
        if h_coh <= BREAK_THRESHOLD and f_coh > BREAK_THRESHOLD:
            self._finish("FriendlyVictory")
            return

        # ── سقوط كل قائد (C2 منهار) ──
        #   HasLivingCommander: قائد حيّ (IsActive).
        #   HasFieldedCommander: أُدخل قائد لهذا الجانب أصلًا (حيًّا أو ميتًا).
        #
        #   ⚠️ القيد `*_had_c2` ضروري: بدونه تنتهي أي معركة بلا وحدات
        #   قيادة فورًا بـ«سقوط قيادة» — قبل أن تُطلق رصاصة. جيش لم يدخل
        #   له قائد أصلًا يقاتل Autonomous بحكم التصميم، ولا «سقطت» قيادته.
        f_c2 = any(u.side == "Friendly" and u.is_command and u.is_active
                   for u in self.units)
        h_c2 = any(u.side == "Hostile" and u.is_command and u.is_active
                   for u in self.units)
        f_had_c2 = any(u.side == "Friendly" and u.is_command for u in self.units)
        h_had_c2 = any(u.side == "Hostile" and u.is_command for u in self.units)

        if f_had_c2 and not f_c2 and h_c2:
            self._finish("HostileVictory")
            return
        if h_had_c2 and not h_c2 and f_c2:
            self._finish("FriendlyVictory")

    def _finish(self, outcome):
        self.outcome = outcome


# ═══════════════ سلاح الاختبار (HeadlessSmokeTests.Rifle) ═══════════════
def smoke_rifle():
    return {
        "id": "smoke-rifle",
        "effective_range": 600.0,
        "max_range": 800.0,
        "damage": 32.0,
        "hit_prob": 0.78,
        "rpm": 600.0,
        "magazine": 30,
        "suppression_power": 20.0,
    }


# ═══════════════ الاختبارات الثمانية ═══════════════
TEST_SEED = 202512
COMBAT_RANGE = 300.0
ENGAGEMENT_TICKS = 200

results = []


def record(num, name, passed, detail, note=""):
    results.append({"num": num, "name": name, "passed": passed,
                    "detail": detail, "note": note})
    mark = "✅ نجح" if passed else "❌ فشل"
    print(f"\n[{num}] {mark} — {name}")
    print(f"     {detail}")
    if note:
        print(f"     ⚠️ {note}")


def new_sim():
    return BattleSimulation(BattleSettings(seed=TEST_SEED, max_units=64,
                                           los=True, medical=True))


def line(uid, name, side, strength, east, north):
    return Unit(uid, name, side, strength, east, north, smoke_rifle())


# ─────────── 1 ───────────
def t1():
    sim = new_sim()
    ok = (sim.outcome == "InProgress" and not sim.is_finished
          and len(sim.units) == 0 and sim.ticks == 0 and sim.time == 0.0)
    record(1, "Simulation_StartsEmptyAndInProgress", ok,
           f"Outcome={sim.outcome}, IsFinished={sim.is_finished}, "
           f"Units={len(sim.units)}, Ticks={sim.ticks}, Time={sim.time}")


# ─────────── 2 ───────────
def t2():
    s = BattleSettings()
    ok = (s.tick_rate_hz == 20 and s.tick_milliseconds == 50
          and abs(s.tick_seconds - 0.05) < 1e-6)
    record(2, "DefaultSettings_AreTwentyHertz", ok,
           f"TickRateHz={s.tick_rate_hz}, TickMilliseconds={s.tick_milliseconds}, "
           f"TickSeconds={s.tick_seconds}")


# ─────────── 3 ───────────
def t3():
    sim = new_sim()

    # نفس حرس النسخة المُصلَحة: وحدتان متباعدتان 5 كم، بلا كشف ولا اشتباك.
    sim.add_unit(line(1, "step-blue", "Friendly", 10, 0, 0))
    sim.add_unit(line(2, "step-red", "Hostile", 10, 0, 5000))

    for _ in range(10):
        sim.tick()

    ok = (not sim.is_finished and sim.ticks == 10
          and abs(sim.time - 0.5) < 1e-5)

    record(3, "Ticks_AdvanceFixedTimeStep", ok,
           f"Ticks={sim.ticks} (متوقع 10), Time={sim.time:.6f}s (متوقع 0.5s), "
           f"IsFinished={sim.is_finished}, Outcome={sim.outcome}")


# ─────────── 3b: العطل الأصلي موثَّقًا ───────────
def t3_original_defect():
    """يُظهر أن الصيغة الأصلية للاختبار كانت ستُفشل — دليل لا ادّعاء."""
    sim = new_sim()
    for _ in range(10):
        sim.tick()
    return sim.ticks, sim.time, sim.outcome


# ─────────── 4 ───────────
def t4():
    a = new_sim()
    b = new_sim()

    a.add_unit(line(1, "blue-1", "Friendly", 100, 0, 0))
    a.add_unit(line(2, "red-1", "Hostile", 100, 0, COMBAT_RANGE))
    b.add_unit(line(1, "blue-1", "Friendly", 100, 0, 0))
    b.add_unit(line(2, "red-1", "Hostile", 100, 0, COMBAT_RANGE))

    for _ in range(200):
        a.tick()
        b.tick()

    ok = (a.ticks == b.ticks and abs(a.time - b.time) < 1e-6
          and a.outcome == b.outcome and len(a.units) == len(b.units))
    record(4, "SameSeedAndSequence_ProducesIdenticalState", ok,
           f"a(Ticks={a.ticks}, Time={a.time:.4f}, Outcome={a.outcome}, "
           f"Units={len(a.units)}) vs b(Ticks={b.ticks}, Time={b.time:.4f}, "
           f"Outcome={b.outcome}, Units={len(b.units)})")


# ─────────── 5 ───────────
def t5():
    sim = new_sim()
    blue = line(1, "blue-solo", "Friendly", 100, 0, 0)
    added = sim.add_unit(blue)

    for _ in range(400):
        sim.tick()

    ok = added and blue.strength == 100
    record(5, "LoneUnit_TakesNoCasualties", ok,
           f"AddUnit={added}, Strength={blue.strength} (متوقع 100), "
           f"Ticks={sim.ticks}, Outcome={sim.outcome}")


# ─────────── 6 ───────────
def t6():
    sim = new_sim()
    blue = line(1, "blue-fight", "Friendly", 100, 0, 0)
    red = line(2, "red-fight", "Hostile", 100, 0, COMBAT_RANGE)

    sim.add_unit(blue)
    sim.add_unit(red)

    dist_ok = abs(blue.distance_to(red) - COMBAT_RANGE) < 0.5

    for _ in range(ENGAGEMENT_TICKS):
        sim.tick()

    blue_lost = 100 - blue.strength
    red_lost = 100 - red.strength

    both = blue_lost > 0 and red_lost > 0
    ratio = blue_lost / max(1, red_lost)
    sym = 0.7 <= ratio <= 1.4

    ok = dist_ok and both and sym
    record(6, "OpposingUnitsWithinRange_InflictSymmetricCasualties", ok,
           f"Distance={blue.distance_to(red):.1f}m, blueLost={blue_lost}, "
           f"redLost={red_lost}, ratio={ratio:.3f} (نافذة 0.7–1.4), "
           f"Outcome={sim.outcome}")


# ─────────── 7 ───────────
def t7():
    """
    فحص ثابت: هل تجميعة MaN.Simulation بلا UnityEngine؟
    لا يمكن فحص الأنواع وقت التشغيل بلا CLR، لذا نفحص المصدر:
    كل using UnityEngine + كل إشارة إلى UnityEngine.* داخل Assets/Code/Simulation
    وملف asmdef (لا references إلى محركات، لكن noEngineReferences=false
    يعني أن UnityEngine متاح للـ asmdef — يُحقَّق منه أدناه).
    """
    import os
    root = os.path.join(os.path.dirname(__file__), "..", "..",
                        "unity", "MaaretAlNar", "Assets", "Code", "Simulation")
    root = os.path.normpath(root)

    cs_files, unity_refs, types = [], [], set()
    for dirpath, _, files in os.walk(root):
        for f in files:
            if not f.endswith(".cs"):
                continue
            p = os.path.join(dirpath, f)
            cs_files.append(p)
            with open(p, encoding="utf-8") as fh:
                src = fh.read()
            if "using UnityEngine" in src:
                unity_refs.append(os.path.relpath(p, root))
            # استخراج أسماء الأنواع المعلنة (تقدير لعدد الأنواع)
            for ln in src.splitlines():
                st = ln.strip()
                for kw in ("public sealed class ", "public class ",
                           "public struct ", "public sealed struct ",
                           "public static class ", "public enum ",
                           "internal sealed class ", "internal class ",
                           "public readonly struct ", "public interface "):
                    if st.startswith(kw):
                        nm = st[len(kw):].split()[0].split(":")[0].split("<")[0]
                        types.add(nm)
                        break

    ok = len(cs_files) > 10 and len(types) > 10 and len(unity_refs) == 0
    record(7, "SimulationAssembly_IsUnityFree", ok,
           f"ملفات C#={len(cs_files)}, أنواع معلنة≈{len(types)}, "
           f"ملفات تستورد UnityEngine={len(unity_refs)}",
           "الفحص ثابت (مصدر) لا انعكاسي (GetTypes) — يقارب الاختبار الحقيقي "
           "بلا CLR. لا يثبت التجميع الناجح.")


# ─────────── 8 ───────────
def t8():
    sim = new_sim()
    sim.add_unit(line(1, "blue-only", "Friendly", 50, 0, 0))

    for _ in range(200):
        sim.tick()

    if not sim.is_finished:
        record(8, "AfterFinish_TicksAreIgnored", True,
               "Assert.Pass — المعركة لم تُغلق بجانب واحد (سلوك مقبول)")
        return

    ticks_at_finish = sim.ticks
    time_at_finish = sim.time
    outcome = sim.outcome

    for _ in range(100):
        sim.tick()

    ok = sim.ticks == ticks_at_finish and abs(sim.time - time_at_finish) < 1e-6
    record(8, "AfterFinish_TicksAreIgnored", ok,
           f"عند الإنهاء: Ticks={ticks_at_finish}, Time={time_at_finish:.4f}, "
           f"Outcome={outcome}; بعد 100 tick: Ticks={sim.ticks}, "
           f"Time={sim.time:.4f}")


def main():
    print("═" * 74)
    print("  HeadlessSmokeTests — تنفيذ منطقي (بايثون) لا تنفيذ NUnit")
    print("═" * 74)
    print("  المصدر: ترجمة حرفية من C# (BattleSimulation/Engagement/Ballistics)")
    print("  القيد: لا .NET في هذه البيئة → فحص المنطق لا التجميع")
    print("═" * 74)

    for fn in (t1, t2, t3, t4, t5, t6, t7, t8):
        try:
            fn()
        except Exception as e:
            record(int(fn.__name__[1:]), fn.__name__, False,
                   f"استثناء: {type(e).__name__}: {e}")

    # ── توثيق العطل المكتشَف وإصلاحه ──
    ticks, t, outcome = t3_original_defect()
    print("\n" + "═" * 74)
    print("  عطل مكتشَف أثناء التنفيذ (وأُصلح):")
    print("═" * 74)
    print(f"  الصيغة الأصلية لاختبار 3 (محاكاة فارغة): Ticks={ticks} بدل 10،"
          f" Outcome='{outcome}'")
    print("  السبب: EvaluateOutcome() تُنادى في نهاية كل tick وتقول")
    print("         friendlyActive==0 && hostileActive==0 → Finish(Draw).")
    print("         متوافق مع Battle_EmptyField_EndsAsDraw — لكنه يجعل قياس")
    print("         خطوة الوقت على محاكاة فارغة مستحيلًا.")
    print("  الإصلاح: وحدتان متباعدتان 5 كم تُبقيان المعركة InProgress بلا")
    print("           اشتباك، فيُقاس الزمن وحده. + حرس IsFalse(IsFinished).")

    passed = sum(1 for r in results if r["passed"])
    total = len(results)

    print("\n" + "═" * 74)
    print(f"  الحصيلة: {passed}/{total} نجح  (بعد الإصلاح)")
    print("═" * 74)

    for r in results:
        print(f"  {'✅' if r['passed'] else '❌'} [{r['num']}] {r['name']}")

    print("\n" + "─" * 74)
    print("  ⚠️ حدود هذا التنفيذ:")
    print("     • لم يُجمَّع أي C#. 'النجاح' هنا = المنطق صحيح، لا الكود يُترجم.")
    print("     • اختبار 7 فحص مصدري لا انعكاسي (GetTypes يحتاج CLR).")
    print("     • أي خطأ ترجمة في C# (نوع، اسم حقل، توقيع) لا يظهر هنا.")
    print("     • التشغيل الحقيقي: Unity → Test Runner → EditMode.")
    print("─" * 74)

    return 0 if passed == total else 1


if __name__ == "__main__":
    sys.exit(main())
