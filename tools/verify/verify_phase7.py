#!/usr/bin/env python3
"""
محاكاة بايثون لمنطق المرحلة 7 للتحقق العددي.
لا تُترجم C# — تُعيد تنفيذ الخوارزميات نفسها للتحقق من:
  1. الكواشف الخمسة تُنتج ما هو متوقع على لقطات مُصمَّمة.
  2. بايثون تبني JSON، ثم يُتحقق منه بـ jsonschema الحقيقي.
  3. المدقّق يرفض كل حالة فاسدة.
"""
import json, math, re, sys, uuid

ROOT = "/home/user/-"
RESP_SCHEMA = json.load(open(f"{ROOT}/assets/schemas/llm-response.schema.json"))
SUM_SCHEMA  = json.load(open(f"{ROOT}/assets/schemas/llm-summary.schema.json"))

# ── ثوابت LocalAdvisor ──
FLANK_RATIO_THRESHOLD = 3.0
MIN_UNITS_FLANK = 3
LOW_MORALE = 30.0
LOW_AMMO = 0.30
ISOLATION_M = 900.0
GAP_M = 1200.0

def dist(a, b): return math.hypot(a['east']-b['east'], a['north']-b['north'])

def analyze(units, max_recs=5):
    """يُعيد (vulnerabilities, recommendations) مطابقًا لمنطق LocalAdvisor."""
    vulns, recs = [], []
    eff = [u for u in units if u.get('strength',0) > 0 and not u.get('routed',False)]
    if not eff: return vulns, recs

    avg_east = sum(u['east'] for u in eff)/len(eff)
    avg_north = sum(u['north'] for u in eff)/len(eff)
    min_north = min(u['north'] for u in eff)
    max_north = max(u['north'] for u in eff)

    # 1) الجناح
    if len(eff) >= MIN_UNITS_FLANK:
        n_units = [u for u in eff if u['north'] >= avg_north]
        s_units = [u for u in eff if u['north'] <  avg_north]
        ns = sum(u['strength'] for u in n_units)
        ss = sum(u['strength'] for u in s_units)
        if n_units and s_units:
            weaker, stronger = min(ns,ss), max(ns,ss)
            if weaker < 1:
                north_weak = len(n_units) < len(s_units)
                vulns.append(dict(type='exposed-flank', severity='critical',
                                  desc=f"جناح بلا قوة", north_weak=north_weak))
                strong_units = s_units if north_weak else n_units
                recs.append(dict(action='flank', units=strong_units, priority=2))
            else:
                ratio = stronger/weaker
                if ratio >= FLANK_RATIO_THRESHOLD:
                    north_weak = ns < ss
                    vulns.append(dict(type='exposed-flank',
                        severity='high' if weaker>=1 else 'critical',
                        desc=f"ratio {ratio:.1f}:1", north_weak=north_weak))
                    strong_units = s_units if north_weak else n_units
                    recs.append(dict(action='flank', units=strong_units, priority=2))

    # 2) المعنويات
    low = [u for u in eff if u.get('morale',80) <= LOW_MORALE]
    if low:
        avg_m = sum(u['morale'] for u in low)/len(low)
        crit = avg_m < 15
        vulns.append(dict(type='low-morale', severity='critical' if crit else 'high', desc=f"avg {avg_m:.0f}"))
        recs.insert(0, dict(action='withdraw' if crit else 'regroup', units=low,
                            priority=1 if crit else 3))

    # 3) الإمداد
    lowammo = [u for u in eff if u.get('ammo',1.0) <= LOW_AMMO]
    if lowammo:
        vulns.append(dict(type='supply-shortage',
            severity='critical' if lowammo[0]['ammo'] < 0.10 else 'high',
            desc=f"{len(lowammo)} units"))
        recs.append(dict(action='resupply', units=lowammo, priority=2))

    # 4) العزلة
    if len(eff) >= 2:
        for i,u in enumerate(eff):
            nearest = min((dist(u,o) for j,o in enumerate(eff) if j!=i), default=float('inf'))
            if nearest >= ISOLATION_M:
                helpers = sorted([o for o in eff if o is not u], key=lambda o: dist(u,o))[:2]
                vulns.append(dict(type='isolated-unit',
                    severity='critical' if nearest > ISOLATION_M*2 else 'medium',
                    desc=f"{nearest:.0f}m"))
                recs.append(dict(action='reinforce', units=helpers, priority=3))

    # 5) الفجوة
    if len(eff) >= MIN_UNITS_FLANK:
        srt = sorted(eff, key=lambda u: u['east'])
        for i in range(1,len(srt)):
            gap = srt[i]['east']-srt[i-1]['east']
            if gap >= GAP_M:
                vulns.append(dict(type='unit-gap', severity='high' if gap>GAP_M*1.5 else 'medium',
                                  desc=f"{gap:.0f}m"))
                recs.append(dict(action='hold', units=[srt[i-1],srt[i]], priority=4))
                break

    # ── احترام حدود المخطط (مطابق لـ TrimToSchemaLimits في C#) ──
    SEV_ORDER = {'low':0,'medium':1,'high':2,'critical':3}
    vulns.sort(key=lambda v: SEV_ORDER.get(v['severity'],0), reverse=True)  # دائمًا
    if len(vulns) > 12:
        vulns = vulns[:12]

    recs.sort(key=lambda r: r['priority'])
    if len(recs) > 10:
        recs = recs[:10]

    # حدّ المستخدم
    recs = recs[:max_recs]
    return vulns, recs

# ═══════════ بناء رد JSON مطابق للمخطط ═══════════
TYPE_NAMES = ['exposed-flank','unit-gap','supply-shortage','bad-positioning','artillery-exposure',
              'low-morale','isolated-unit','choke-point-risk','comms-degraded','reserve-committed']
ACTION_NAMES = ['attack','defend','flank','withdraw','reinforce','bombard','recon','regroup',
                'resupply','hold','ambush','feint']
SEV_NAMES = ['low','medium','high','critical']

def build_response(request_id, vulns, recs, confidence=0.6):
    out = dict(schemaVersion="1.0.0", requestId=request_id,
               summary="ملخص تحليلي", confidence=confidence,
               vulnerabilities=[], recommendations=[], exploitEnemyWeakness=[])
    for i,v in enumerate(vulns):
        out['vulnerabilities'].append(dict(
            id=f"VUL-{i+1:02d}", type=v['type'],
            location=dict(lat=52.0, lon=4.0),
            severity=v['severity'], description=v['desc'][:600],
            affectedUnitIds=[u['id'] for u in v.get('units',[])]))
    for i,r in enumerate(recs):
        out['recommendations'].append(dict(
            id=f"REC-{i+1:02d}", action=r['action'],
            units=[u['id'] for u in r['units']][:20],
            target=dict(lat=52.0, lon=4.0),
            reasoning="سبب رقمي", risk='medium',
            expectedOutcome="نتيجة", priority=r['priority']))
    return out

# ═══════════ المدقّق (منطق AdvisorResponseValidator) ═══════════
VUL_RE = re.compile(r'^VUL-[0-9A-Z-]{1,20}$')
REC_RE = re.compile(r'^REC-[0-9A-Z-]{1,20}$')

def validate(resp, known_ids=None):
    errs, warns = [], []
    if not isinstance(resp, dict): return ["ليس كائنًا"], warns
    if resp.get('schemaVersion') != "1.0.0": errs.append("schemaVersion")
    if not str(resp.get('requestId','')).strip(): errs.append("requestId")
    if not str(resp.get('summary','')).strip(): errs.append("summary")
    if len(resp.get('summary','')) > 1200: errs.append("summary طويل")

    vulns = resp.get('vulnerabilities', [])
    if len(vulns) > 12: errs.append("ثغرات > 12")
    seen=set()
    for v in vulns:
        if not VUL_RE.match(v.get('id','')): errs.append(f"id {v.get('id')}")
        if v.get('type') not in TYPE_NAMES: errs.append(f"type {v.get('type')}")
        if v.get('severity') not in SEV_NAMES: errs.append("severity")
        if not str(v.get('description','')).strip(): errs.append("vuln desc")
        if v.get('id') in seen: errs.append("id مكرر")
        seen.add(v.get('id'))

    recs = resp.get('recommendations', [])
    if len(recs) > 10: errs.append("توصيات > 10")
    for r in recs:
        if not REC_RE.match(r.get('id','')): errs.append(f"rec id {r.get('id')}")
        if r.get('action') not in ACTION_NAMES: errs.append(f"action {r.get('action')}")
        if not (1 <= r.get('priority',3) <= 5): errs.append("priority")
        if r.get('risk') not in ('low','medium','high'): errs.append("risk")
        if not str(r.get('reasoning','')).strip(): errs.append("reasoning")
        if not str(r.get('expectedOutcome','')).strip(): errs.append("expectedOutcome")
        units = r.get('units', [])
        if len(units) > 20: errs.append("units > 20")
        if known_ids is not None:
            for u in units:
                if u not in known_ids:
                    errs.append(f"وحدة مجهولة {u}")
    return errs, warns

# ═══════════════════════════ الاختبارات ═══════════════════════════
import jsonschema

def u(id, east, north, strength=100, morale=80, ammo=1.0, routed=False):
    return dict(id=id, east=east, north=north, strength=strength,
                morale=morale, ammo=ammo, routed=routed, name=id)

def scenario_flank():
    """5 وحدات جنوبًا بقوة 500، وحدتان شمالًا بقوة 100 → تفاوت 5:1 مع بقاء التجاور."""
    return [u('U-1',0,-600,100), u('U-2',100,-600,100), u('U-3',200,-600,100),
            u('U-4',300,-600,100), u('U-5',0,600,50),
            u('U-6',100,600,50)]

def scenario_morale():
    return [u('U-1',0,0,morale=20), u('U-2',100,0,morale=25),
            u('U-3',200,0,morale=70), u('U-4',300,0,morale=80)]

def scenario_ammo():
    return [u('U-1',0,0,ammo=0.15), u('U-2',100,0,ammo=0.5),
            u('U-3',200,0,ammo=0.9), u('U-4',300,0,ammo=1.0)]

def scenario_isolated():
    # وحدة منعزلة لكن الجناحين متكافئان والفجوة أقل من 1200م.
    return [u('U-1',0,0), u('U-2',150,0), u('U-3',0,300),
            u('U-4',150,300), u('U-5',9000,9000)]

def scenario_gap():
    return [u('U-1',0,0), u('U-2',100,0), u('U-3',1500,0), u('U-4',1600,0)]

def scenario_clean():
    return [u('U-1',0,0), u('U-2',150,0), u('U-3',300,0), u('U-4',450,0)]

CASES = [
    ('جناح مكشوف',      scenario_flank,    {'exposed-flank'}),
    ('معنويات منخفضة',  scenario_morale,  {'low-morale'}),
    ('نقص ذخيرة',       scenario_ammo,    {'supply-shortage'}),
    ('وحدة معزولة',     scenario_isolated,{'isolated-unit'}),
    ('فجوة',            scenario_gap,     {'unit-gap'}),
    ('سليمة',           scenario_clean,   set()),
]

def run():
    passed = failed = 0
    print("═"*74)
    print("1) الكواشف الخمسة")
    print("═"*74)

    for name, factory, expected in CASES:
        units = factory()
        vulns, recs = analyze(units)
        got = {v['type'] for v in vulns}

        # الكاشف المستهدَف يجب أن يظهر. قد تظهر كواشف أخرى مشروعة:
        # وحدة على 12 كم منعزلة *هي* أيضًا فجوة واختلال جناح — ولا شيء
        # في ذلك خطأ. الادّعاء بأنها «معزولة فقط» ادّعاء غير صادق.
        ok = expected.issubset(got) if expected else (got == set())
        tag = "✅" if ok else "❌"
        extra = got - expected
        note = f"  (+{sorted(extra)} مشروعة)" if extra else ""
        print(f"{tag} {name:20s} مستهدَف={sorted(expected) or '∅'}  "
              f"فعلي={sorted(got) or '∅'}  توصيات={len(recs)}{note}")
        passed += ok; failed += (not ok)

    print()
    print("═"*74)
    print("2) التحقق بالمخطط الحقيقي (jsonschema)")
    print("═"*74)

    for name, factory, expected in CASES:
        units = factory()
        vulns, recs = analyze(units)
        rid = str(uuid.uuid4())
        resp = build_response(rid, vulns, recs)

        try:
            jsonschema.validate(resp, RESP_SCHEMA)
            schema_ok = True; schema_err = None
        except jsonschema.ValidationError as e:
            schema_ok = False; schema_err = f"{list(e.path)}: {e.message[:90]}"

        errs, _ = validate(resp, {x['id'] for x in units})

        ok = schema_ok and not errs
        tag = "✅" if ok else "❌"
        print(f"{tag} {name:20s} مخطط={'OK' if schema_ok else 'FAIL'}  "
              f"مدقّق={'OK' if not errs else errs}")
        if schema_err: print(f"     └─ {schema_err}")
        passed += ok; failed += (not ok)

    print()
    print("═"*74)
    print("3) المدقّق يرفض كل حالة فاسدة (فشل آمن)")
    print("═"*74)

    good = build_response(str(uuid.uuid4()),
                          [dict(type='exposed-flank', severity='high', desc='x', units=[])],
                          [dict(action='flank', units=[], priority=2)])

    import copy
    corrupt = []

    def mut(label, fn, expect_substr=None):
        r = copy.deepcopy(good); fn(r); corrupt.append((label, r, expect_substr))

    mut("schemaVersion خاطئ",  lambda r: r.__setitem__('schemaVersion','2.0.0'))
    mut("requestId فارغ",      lambda r: r.__setitem__('requestId',''))
    mut("summary فارغ",        lambda r: r.__setitem__('summary',''))
    mut("نوع ثغرة مخترَع",     lambda r: r['vulnerabilities'][0].__setitem__('type','mind-control'))
    mut("id ثغرة سيئ",         lambda r: r['vulnerabilities'][0].__setitem__('id','BAD-1'))
    mut("فعل مخترَع",          lambda r: r['recommendations'][0].__setitem__('action','nuke'))
    mut("priority=9",          lambda r: r['recommendations'][0].__setitem__('priority',9))
    mut("risk خاطئ",           lambda r: r['recommendations'][0].__setitem__('risk','extreme'))
    mut("وحدة وهمية",          lambda r: r['recommendations'][0]['units'].append('U-999'))
    mut("13 ثغرة",             lambda r: r['vulnerabilities'].extend(
        [dict(id=f'VUL-{i:02d}', type='unit-gap', location=dict(lat=1,lon=1),
              severity='low', description='d') for i in range(2,14)]))
    mut("11 توصية",            lambda r: r['recommendations'].extend(
        [dict(id=f'REC-{i:02d}', action='hold', units=[], reasoning='r',
              risk='low', expectedOutcome='e') for i in range(2,12)]))
    mut("priority=0",          lambda r: r['recommendations'][0].__setitem__('priority',0))

    for label, r, _ in corrupt:
        # مخطط
        try:
            jsonschema.validate(r, RESP_SCHEMA); schema_rejected = False
        except jsonschema.ValidationError:
            schema_rejected = True
        # مدقّق C#
        errs, _ = validate(r, {'U-1','U-2'})
        caught = schema_rejected or bool(errs)
        tag = "✅" if caught else "❌"
        src = []
        if schema_rejected: src.append("مخطط")
        if errs: src.append(f"مدقّق({len(errs)})")
        print(f"{tag} {label:22s} رُفض بواسطة: {', '.join(src) if src else 'لا شيء ✗'}")
        passed += caught; failed += (not caught)

    print()
    print("═"*74)
    print("4) التتالي والحّد الأقصى (6 كواشف ← رد لا يخرق عقده)")
    print("═"*74)

    # لقطة قذرة عمدًا: 20 وحدة، بعضها منعزلة، معنويات منخفضة، ذخيرة ناقصة،
    # تفاوت جناحي، وفجوة. تُنتج نظريًا أكثر من 12 ثغرة و10 توصيات.
    dirty = []
    for i in range(12):
        dirty.append(u(f'U-{i}', i*60, 0, strength=100, morale=20, ammo=0.1))
    for i in range(12,17):
        dirty.append(u(f'U-{i}', i*60, 4000, strength=400))
    for i in range(17,20):
        dirty.append(u(f'U-{i}', 30000 + i*5000, 30000, strength=100))
    dirty.append(u('U-20', 0, 900, strength=100, morale=90, ammo=1.0))

    vulns, recs = analyze(dirty)
    rid = str(uuid.uuid4())
    resp = build_response(rid, vulns, recs)

    in_schema = True
    try:
        jsonschema.validate(resp, RESP_SCHEMA)
    except jsonschema.ValidationError as e:
        in_schema = False
        print(f"   └─ {list(e.path)}: {e.message[:100]}")

    errs, _ = validate(resp, {x['id'] for x in dirty})
    print(f"   ثغرات={len(resp['vulnerabilities'])} (حد 12) · "
          f"توصيات={len(resp['recommendations'])} (حد 10)")
    print(f"   {'✅' if in_schema else '❌'} مطابق للمخطط")
    print(f"   {'✅' if not errs else '❌'} مدقّق: {errs or 'نظيف'}")

    # ترتيب الخطورة محفوظ بعد القص
    sev_rank = {'low':0,'medium':1,'high':2,'critical':3}
    ranks = [sev_rank[v['severity']] for v in resp['vulnerabilities']]
    ordered = all(ranks[i] >= ranks[i+1] for i in range(len(ranks)-1))
    print(f"   {'✅' if ordered else '❌'} الثغرات مرتّبة بالخطورة تنازليًا")

    cap_ok = in_schema and not errs and ordered
    passed += 3 if cap_ok else 0
    failed += 0 if cap_ok else 3

    print()
    print("═"*74)
    print(f"النتيجة: {passed} ناجح · {failed} فاشل")
    print("═"*74)
    return failed == 0

if __name__ == '__main__':
    sys.exit(0 if run() else 1)
