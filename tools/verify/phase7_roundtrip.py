"""
تحقق كامل من السلسلة: لقطة → محلّل → كاتب → قارئ (محاكاة حرفية) → مدقّق.
"""
import json, uuid, sys, re, math, random
sys.path.insert(0,'tools/verify')
import importlib.util
spec=importlib.util.spec_from_file_location("v","tools/verify/verify_phase7.py")
v=importlib.util.module_from_spec(spec); spec.loader.exec_module(v)
import jsonschema

src=open('tools/verify/phase7_json_reader.py').read().split('VALID = [')[0]
ns={}; exec(src,ns); Reader=ns['Reader']; FmtError=ns['FmtError']

def to_node(x):
    """يحول ناتج Reader (dict/list/float) إلى تمثيل مطابق لعقدة C#."""
    if isinstance(x,dict): return ('obj',x)
    if isinstance(x,list): return ('arr',x)
    if isinstance(x,str): return ('str',x)
    if isinstance(x,bool): return ('bool',x)
    if x is None: return ('null',None)
    return ('num',x)

def read_string(node):
    """يقرأ نصًا أو None — مطابق لـ ReadString في C#."""
    return node[1] if isinstance(node,tuple) and node[0]=='str' else None

def read_int(node, fallback):
    if isinstance(node,tuple) and node[0]=='num': return int(round(node[1]))
    return fallback

def read_float(node):
    if isinstance(node,tuple) and node[0]=='num': return node[1]
    return None

VTYPE={'exposed-flank':'ExposedFlank','unit-gap':'UnitGap','supply-shortage':'SupplyShortage',
 'bad-positioning':'BadPositioning','artillery-exposure':'ArtilleryExposure',
 'low-morale':'LowMorale','isolated-unit':'IsolatedUnit','choke-point-risk':'ChokePointRisk',
 'comms-degraded':'CommsDegraded','reserve-committed':'ReserveCommitted'}
ACT={'attack':'Attack','defend':'Defend','flank':'Flank','withdraw':'Withdraw',
 'reinforce':'Reinforce','bombard':'Bombard','recon':'Recon','regroup':'Regroup',
 'resupply':'Resupply','hold':'Hold','ambush':'Ambush','feint':'Feint'}
SEV={'low':'Low','medium':'Medium','high':'High','critical':'Critical'}
RISK={'low':'Low','medium':'Medium','high':'High'}

def parse_response(text):
    """محاكاة حرفية لـ AdvisorResponseParser.TryParse."""
    if not text or not text.strip(): return False,None,'فارغ'
    if text.strip()[0] not in '{[': return False,None,'ليس JSON'
    try: root=to_node(Reader(text).parse())
    except FmtError as e: return False,None,f'JSON غير صالح: {e}'
    if root[0]!='obj': return False,None,'الجذر ليس كائنًا'

    # تحويل قيم الكائن إلى "عقد" مطابقة لما ينتجه Reader في C#
    o={k: (to_node(val) if not isinstance(val,tuple) else val)
       for k,val in root[1].items()}

    resp=dict(schemaVersion=read_string(o.get('schemaVersion')),
              requestId=read_string(o.get('requestId')),
              summary=read_string(o.get('summary')),
              confidence=read_float(o.get('confidence')),
              vulnerabilities=[],recommendations=[],exploitEnemyWeakness=[],warnings=[])

    vu=o.get('vulnerabilities')
    if isinstance(vu,tuple) and vu[0]=='arr':
        for item in vu[1]:
            if not (isinstance(item,tuple) and item[0]=='obj'): continue
            i={k:(to_node(val) if not isinstance(val,tuple) else val)
               for k,val in item[1].items()}
            loc={'lat':float('nan'),'lon':float('nan'),'alt':0.0}
            if isinstance(i.get('location'),tuple) and i['location'][0]=='obj':
                L={k2:(to_node(v2) if not isinstance(v2,tuple) else v2)
                   for k2,v2 in i['location'][1].items()}
                loc['lat']=read_float(L.get('lat')) if read_float(L.get('lat')) is not None else float('nan')
                loc['lon']=read_float(L.get('lon')) if read_float(L.get('lon')) is not None else float('nan')
                a=read_float(L.get('altMeters')); loc['alt']=a if a is not None else 0.0
            affected=[]
            if isinstance(i.get('affectedUnitIds'),tuple) and i['affectedUnitIds'][0]=='arr':
                affected=[(x[1] if isinstance(x,tuple) else to_node(x))[1]
                          for x in i['affectedUnitIds'][1]
                          if (isinstance(x,tuple) and x[0]=='str') or isinstance(x,str)]
            resp['vulnerabilities'].append(dict(
                id=read_string(i.get('id')),
                type=VTYPE.get(read_string(i.get('type')),255),
                severity=SEV.get(read_string(i.get('severity')),255),
                description=read_string(i.get('description')),
                location=loc, affected=affected))

    ru=o.get('recommendations')
    if isinstance(ru,tuple) and ru[0]=='arr':
        for item in ru[1]:
            if not (isinstance(item,tuple) and item[0]=='obj'): continue
            i={k:(to_node(val) if not isinstance(val,tuple) else val)
               for k,val in item[1].items()}
            units=[]
            if isinstance(i.get('units'),tuple) and i['units'][0]=='arr':
                units=[x[1] if isinstance(x,tuple) else x for x in i['units'][1]
                       if isinstance(x,str) or (isinstance(x,tuple) and x[0]=='str')]
            tgt=None
            if isinstance(i.get('target'),tuple) and i['target'][0]=='obj':
                T={k2:(to_node(v2) if not isinstance(v2,tuple) else v2)
                   for k2,v2 in i['target'][1].items()}
                tgt=(read_float(T.get('lat')),read_float(T.get('lon')))
            resp['recommendations'].append(dict(
                id=read_string(i.get('id')),
                action=ACT.get(read_string(i.get('action')),255),
                units=units, target=tgt,
                reasoning=read_string(i.get('reasoning')),
                risk=RISK.get(read_string(i.get('risk')),255),
                expectedOutcome=read_string(i.get('expectedOutcome')),
                priority=read_int(i.get('priority'),3),
                exploits=read_string(i.get('exploitsVulnerabilityId'))))
    return True,resp,None

def csharp_validate(r, known):
    """محاكاة AdvisorResponseValidator.Validate الحقيقي."""
    errs=[]
    if r is None: return ["null"]
    if not r['schemaVersion']: errs.append("schemaVersion")
    elif r['schemaVersion']!="1.0.0": errs.append("schemaVersion غير مدعوم")
    if not r['requestId']: errs.append("requestId")
    if not r['summary']: errs.append("summary")
    if len(r['summary'] or '')>1200: errs.append("summary طويل")
    if len(r['vulnerabilities'])>12: errs.append("ثغرات>12")
    if len(r['recommendations'])>10: errs.append("توصيات>10")
    vids=set()
    for x in r['vulnerabilities']:
        if not re.match(r'^VUL-[0-9A-Z-]{1,20}$', x['id'] or ''): errs.append(f"vul id {x['id']}")
        if x['type']==255: errs.append("vul type")
        if x['severity']==255: errs.append("severity")
        if not x['description']: errs.append("desc")
        if len(x['description'] or '')>600: errs.append("desc طويل")
        if x['id'] in vids: errs.append("id مكرر")
        vids.add(x['id'])
        if not (-90<=x['location']['lat']<=90 and -180<=x['location']['lon']<=180):
            errs.append("location")
    for x in r['recommendations']:
        if not re.match(r'^REC-[0-9A-Z-]{1,20}$', x['id'] or ''): errs.append(f"rec id {x['id']}")
        if x['action']==255: errs.append("action")
        if x['risk']==255: errs.append("risk")
        if not x['reasoning']: errs.append("reasoning")
        if len(x['reasoning'] or '')>1200: errs.append("reasoning طويل")
        if not x['expectedOutcome']: errs.append("expectedOutcome")
        if not (1<=x['priority']<=5): errs.append("priority")
        if len(x['units'])>20: errs.append("units>20")
        for u in x['units']:
            if known is not None and u not in known: errs.append(f"وحدة مجهولة {u}")
        if x['exploits'] and x['exploits'] not in vids:
            pass  # تحذير لا خطأ
    return errs

print("═"*76)
print("دورة كاملة 500 مرة: لقطة → محلّل محلي → كاتب JSON → قارئ → مدقّق")
print("═"*76)
random.seed(99)
ok=fail=0
for t in range(500):
    n=random.randint(1,12)
    units=[v.u(f'U-{i}', random.uniform(-5000,5000), random.uniform(-5000,5000),
               strength=random.randint(10,300), morale=random.uniform(0,100),
               ammo=random.uniform(0,1)) for i in range(n)]
    vulns,recs=v.analyze(units, max_recs=random.choice([3,5,10]))
    resp_obj=v.build_response(str(uuid.uuid4()), vulns, recs,
                              confidence=random.uniform(0.05,0.95))
    # الكاتب
    text=json.dumps(resp_obj, ensure_ascii=False)
    # القارئ (محاكاة C#)
    okp, parsed, err = parse_response(text)
    if not okp:
        fail+=1; print("❌ فشل التحليل:", err); continue
    # المدقّق (محاكاة C#)
    errs=csharp_validate(parsed, {x['id'] for x in units})
    if errs:
        fail+=1; print("❌ رفض:", errs[:3], "| لقطة:", n, "وحدة"); continue
    ok+=1

print(f"{'✅' if fail==0 else '❌'} {ok} نجحت · {fail} فشلت")

print()
print("═"*76)
print("نصوص عدائية كما تُنتجها النماذج اللغوية — يجب رفضها بلا انهيار")
print("═"*76)
HOSTILE=[
 ('```json\\n{...}\\n```', "```json\n{\"schemaVersion\":\"1.0.0\"}\n```"),
 ('نص قبل JSON', 'Here is the analysis:\n{"schemaVersion":"1.0.0"}'),
 ('JSON بعد نص عربي', 'إليك التحليل:\n{"a":1}'),
 ('s</>','{"a":<1>}'),
 ('NaN','{"a":NaN}'),
 ('Infinity','{"a":Infinity}'),
 ('خط جديد داخل نص','{"s":"a\nb"}'),
 ('مفتاح بلا علامات','{schemaVersion:1}'),
 ('فاصلة أخيرة في كائن','{"a":1,}'),
 ('حقل مكرَّر بلا فاصلة','{"a":1"b":2}'),
 ('نقطتان مزدوجة','{"a"::1}'),
 ('مصفوفة غير مغلقة','{"a":[1,2}'),
 ('بايت NUL','{"a":\x00}'),
 ('BOM','\ufeff{"a":1}'),
 ('صغير جدًا','{'),
 ('ضخم مقطوع','{"a":"' + 'x'*100000),
]
for label,text in HOSTILE:
    okp,parsed,err=parse_response(text)
    status = "رُفض" if not okp else "قُبل"
    mark = "✅" if not okp else "⚠️ "
    print(f"  {mark} {status:6s} {label}")
