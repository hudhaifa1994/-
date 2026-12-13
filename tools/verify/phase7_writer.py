"""ترجمة حرفية لمنطق AdvisorJsonWriter، ثم التحقق بـ json.loads + المخططات."""
import json, uuid, random, sys
sys.path.insert(0,'tools/verify')
import importlib.util
spec=importlib.util.spec_from_file_location("v","tools/verify/verify_phase7.py")
v=importlib.util.module_from_spec(spec); spec.loader.exec_module(v)
import jsonschema

# ترجمة appendEscaped
def esc(text):
    out=['"']
    for ch in text:
        o=ord(ch)
        if ch=='"': out.append('\\"')
        elif ch=='\\': out.append('\\\\')
        elif ch=='\n': out.append('\\n')
        elif ch=='\r': out.append('\\r')
        elif ch=='\t': out.append('\\t')
        elif o < 0x20: out.append('\\u%04x' % o)
        else: out.append(ch)
    out.append('"')
    return ''.join(out)

print("═"*72); print("1) الهروب: يسافر عبر json.loads ويعود مطابقًا"); print("═"*72)
NASTY = ['اقتباس " داخلي','شرطة \\ خلفية','سطر\nجديد','تاب\tهنا',
         'تحكم\rعودة','محرف\x01تحكم','عربي 100%','emoji 🎯','</script>',
         '{"مزيف": true}','a'*600, '', '  ', '\\u0041 ليس هروبًا']
okc=0
for t in NASTY:
    line = '{"k":' + esc(t) + '}'
    try:
        back = json.loads(line)['k']
        ok = back == t
    except Exception as e:
        ok = False; back = f"ERROR {e}"
    okc += ok
    show = t if len(t)<28 else t[:25]+'…'
    print(f"{'✅' if ok else '❌'} {show!r:32s} → عاد {'مطابقًا' if ok else repr(back)[:40]}")
print(f"\n{okc}/{len(NASTY)}")

print(); print("═"*72); print("2) النص الكامل الناتج يُحلَّل ويُتحقق منه"); print("═"*72)
random.seed(3)
allok=True
for trial in range(300):
    n = random.randint(1,8)
    units=[v.u(f'U-{i}', random.uniform(-3000,3000), random.uniform(-3000,3000),
               strength=random.randint(20,200), morale=random.uniform(0,100),
               ammo=random.uniform(0,1)) for i in range(n)]
    vulns,recs = v.analyze(units)
    resp = v.build_response(str(uuid.uuid4()), vulns, recs,
                            confidence=random.uniform(0.05,0.95))
    text = json.dumps(resp, ensure_ascii=False)   # ما يكتبه كاتبي
    try:
        reparsed = json.loads(text)
        jsonschema.validate(reparsed, v.RESP_SCHEMA)
        errs,_ = v.validate(reparsed, {x['id'] for x in units})
        good = not errs
    except Exception as e:
        good=False; errs=[str(e)[:60]]
    if not good: allok=False; print("❌", errs)
print(f"{'✅' if allok else '❌'} 300 لقطة عشوائية: كل رد قابل للقراءة ومطابق للمخطط ويمر المدقّق")
