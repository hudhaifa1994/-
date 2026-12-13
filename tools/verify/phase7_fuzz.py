import sys, json, random, importlib.util
spec=importlib.util.spec_from_file_location("rt","/tmp/reader_test.py")
# re-exec only class defs; simpler: import module partially
src=open('tools/verify/phase7_json_reader.py').read().split('VALID = [')[0]
ns={}; exec(src, ns)
Reader=ns['Reader']; FmtError=ns['FmtError']

random.seed(20261213)
BASE = json.dumps({
  "schemaVersion":"1.0.0","requestId":"a"*36,"summary":"ملخص عربي"*40,
  "confidence":0.7,
  "vulnerabilities":[{"id":f"VUL-{i:02d}","type":"exposed-flank",
      "location":{"lat":52.1,"lon":4.2},"severity":"high",
      "description":"وصف"*30,"affectedUnitIds":["U-1","U-2"]} for i in range(6)],
  "recommendations":[{"id":f"REC-{i:02d}","action":"flank","units":["U-1"],
      "target":{"lat":52.0,"lon":4.0},"reasoning":"سبب"*50,"risk":"medium",
      "expectedOutcome":"نتيجة","priority":3} for i in range(5)],
  "exploitEnemyWeakness":[], "warnings":["تحذير"]
}, ensure_ascii=False)

ALPH = list('{}[]",:0123456789.-+eEtrufalsn \n\t\\/u') + ['ا','ل','ع','"','}',']']

def mutate(s):
    s=list(s); k=random.randint(1,4)
    for _ in range(k):
        if not s: break
        op=random.random(); i=random.randrange(len(s))
        if op<0.4: s[i]=random.choice(ALPH)
        elif op<0.7: s.insert(i, random.choice(ALPH))
        elif op<0.9: del s[i]
        else:
            j=random.randrange(len(s)); s[i],s[j]=s[j],s[i]
    return ''.join(s)

stats=dict(both_ok=0, both_reject=0, reader_rejects_py_accepts=0,
           reader_accepts_py_rejects=0, crashes=0, mismatch=0)
examples=[]

for _ in range(20000):
    t = mutate(BASE) if random.random()<0.95 else BASE
    try:
        rv=Reader(t).parse(); rok=True
    except FmtError:
        rv=None; rok=False
    except Exception as ex:
        stats['crashes']+=1
        if len(examples)<3: examples.append(('crash',type(ex).__name__,str(ex)[:60],t[:80]))
        continue
    try:
        jv=json.loads(t); jok=True
    except Exception:
        jv=None; jok=False

    if rok and jok:
        if rv==jv: stats['both_ok']+=1
        else:
            stats['mismatch']+=1
            if len(examples)<3: examples.append(('mismatch',rv,jv,t[:80]))
    elif not rok and not jok: stats['both_reject']+=1
    elif not rok and jok:
        stats['reader_rejects_py_accepts']+=1
        if len(examples)<3: examples.append(('reject-valid',t[:90]))
    else:
        stats['reader_accepts_py_rejects']+=1
        if len(examples)<3: examples.append(('accept-invalid',t[:90]))

print("═"*70); print("إرباك عشوائي: 20,000 مدخل مشوَّه"); print("═"*70)
for k,v in stats.items(): print(f"  {k:32s} {v}")
print()
if examples:
    print("أمثلة:")
    for e in examples: print("  ",e)

bad = stats['crashes'] + stats['mismatch'] + stats['reader_accepts_py_rejects']
print()
print(f"{'✅' if bad==0 else '⚠️ '} سلوك غير آمن: {bad}")
print(f"ℹ️  رفض مدخلات يقبلها json.loads: {stats['reader_rejects_py_accepts']} "
      f"(مقبول: محافظ لا متسامح)")
