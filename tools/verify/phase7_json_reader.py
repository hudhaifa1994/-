"""ترجمة حرفية لـ AdvisorJsonReader من C# إلى بايثون، ثم مقارنتها بـ json.loads."""
import json, math

class FmtError(Exception): pass

class Reader:
    def __init__(self, text): self.t=text; self.i=0
    def skip(self):
        while self.i < len(self.t) and self.t[self.i].isspace(): self.i+=1
    def parse(self):
        if self.t is None: raise FmtError("null text")
        self.i=0; self.skip()
        if self.i>=len(self.t): raise FmtError("empty")
        v=self.value(); self.skip()
        if self.i<len(self.t): raise FmtError(f"trailing at {self.i}")
        return v
    def value(self):
        self.skip()
        if self.i>=len(self.t): raise FmtError("eof in value")
        c=self.t[self.i]
        if c=='{': return self.obj()
        if c=='[': return self.arr()
        if c=='"': return self.string()
        if c=='t': return self.lit("true", True)
        if c=='f': return self.lit("false", False)
        if c=='n': return self.lit("null", None)
        if c=='-' or c.isdigit(): return self.number()
        raise FmtError(f"unexpected {c!r} at {self.i}")
    def lit(self, word, val):
        if self.t[self.i:self.i+len(word)]!=word: raise FmtError(f"bad literal at {self.i}")
        self.i+=len(word); return val
    def obj(self):
        self.i+=1; self.skip(); o={}
        if self.i<len(self.t) and self.t[self.i]=='}': self.i+=1; return o
        while True:
            self.skip()
            if self.i>=len(self.t) or self.t[self.i]!='"': raise FmtError("non-string key")
            k=self.string(); self.skip()
            if self.i>=len(self.t) or self.t[self.i]!=':': raise FmtError(f"missing ':' after {k}")
            self.i+=1
            o[k]=self.value(); self.skip()
            if self.i>=len(self.t): raise FmtError("eof in object")
            if self.t[self.i]=='}': self.i+=1; return o
            if self.t[self.i]!=',': raise FmtError(f"expected , or }} at {self.i}")
            self.i+=1
    def arr(self):
        self.i+=1; self.skip(); a=[]
        if self.i<len(self.t) and self.t[self.i]==']': self.i+=1; return a
        while True:
            a.append(self.value()); self.skip()
            if self.i>=len(self.t): raise FmtError("eof in array")
            if self.t[self.i]==']': self.i+=1; return a
            if self.t[self.i]!=',': raise FmtError(f"expected , or ] at {self.i}")
            self.i+=1
    def string(self):
        self.i+=1; b=[]
        while self.i<len(self.t):
            c=self.t[self.i]; self.i+=1
            if c=='"': return ''.join(b)
            if c!='\\':
                if c < ' ': raise FmtError(f"raw control {ord(c):#x} at {self.i-1}")
                b.append(c); continue
            if self.i>=len(self.t): raise FmtError("incomplete escape")
            e=self.t[self.i]; self.i+=1
            m={'"':'"','\\':'\\','/':'/','b':'\b','f':'\f','n':'\n','r':'\r','t':'\t'}
            if e in m: b.append(m[e])
            elif e=='u':
                if self.i+4>len(self.t): raise FmtError("incomplete \\u")
                h=self.t[self.i:self.i+4]; self.i+=4
                try: b.append(chr(int(h,16)))
                except ValueError: raise FmtError(f"bad \\u {h}")
            else: raise FmtError(f"unknown escape \\{e}")
        raise FmtError("unterminated string")
    def number(self):
        s=self.i
        if self.i<len(self.t) and self.t[self.i]=='-': self.i+=1
        if self.i<len(self.t) and self.t[self.i]=='0':
            self.i+=1
            if self.i<len(self.t) and self.t[self.i].isdigit():
                raise FmtError(f"leading zero at {s}")
        else:
            while self.i<len(self.t) and self.t[self.i].isdigit(): self.i+=1
        if self.i<len(self.t) and self.t[self.i]=='.':
            self.i+=1
            fs=self.i
            while self.i<len(self.t) and self.t[self.i].isdigit(): self.i+=1
            if self.i==fs: raise FmtError(f"bare decimal point at {s}")
        if self.i<len(self.t) and self.t[self.i] in 'eE':
            self.i+=1
            if self.i<len(self.t) and self.t[self.i] in '+-': self.i+=1
            es=self.i
            while self.i<len(self.t) and self.t[self.i].isdigit(): self.i+=1
            if self.i==es: raise FmtError(f"bare exponent at {s}")
        txt=self.t[s:self.i]
        try: return float(txt)
        except ValueError: raise FmtError(f"bad number {txt!r}")

def both_agree(text):
    """يعيد (reader_ok, reader_val, json_ok, json_val)."""
    try: rv=Reader(text).parse(); rok=True
    except FmtError: rv=None; rok=False
    try: jv=json.loads(text); jok=True
    except Exception: jv=None; jok=False
    return rok,rv,jok,jv

VALID = [
  ('{}', {}), ('[]', []), ('{"a":1}', {"a":1}), ('{"a":1.5}', {"a":1.5}),
  ('{"a":-0.25e3}', {"a":-250.0}), ('{"a":"x"}', {"a":"x"}),
  ('{"a":true,"b":false,"c":null}', {"a":True,"b":False,"c":None}),
  ('{"a":[1,2,[3,{"b":"c"}]]}', {"a":[1,2,[3,{"b":"c"}]]}),
  ('{"esc":"a\\"b\\\\c\\/d\\ne\\tf\\rg\\bh\\fi"}', None),
  ('{"u":"\\u0041\\u0627"}', {"u":"Aا"}),
  ('{"ar":"الجناح الشمالي مكشوف"}', {"ar":"الجناح الشمالي مكشوف"}),
  ('  {  "a" : 1 , "b" : [ 1 , 2 ] }  ', {"a":1,"b":[1,2]}),
  ('{"n":1e-7}', {"n":1e-7}), ('{"n":123456789012}', {"n":123456789012.0}),
  ('{"n":0}', {"n":0}), ('{"n":-0}', {"n":-0.0}),
]
INVALID = [
  '', '   ', '{', '}', '[', ']', '{"a"}', '{"a":}', '{"a":1,}', '{"a":1 "b":2}',
  '{a:1}', "{'a':1}", '{"a":1}}', '{"a":1} x', '[1,]', '[1 2]',
  '"unterminated', '{"a":"\\q"}', '{"a":"\\u12"}', '{"a":"\\uZZZZ"}',
  'tru', 'nul', '{"a":.5}', '{"a":--1}', '{"a":1.2.3}',
  '// comment\n{}', '{"a":1} // c', '{"a":01}',
]

print("═"*72); print("مدخلات صالحة"); print("═"*72)
p=f=0
for text,expect in VALID:
    rok,rv,jok,jv = both_agree(text)
    if expect is not None:
        ok = rok and rv==expect
    else:
        ok = rok and jok and rv==jv
    p+=ok; f+=(not ok)
    print(f"{'✅' if ok else '❌'} {text[:50]:52s} → {str(rv)[:34]}")

print(); print("═"*72); print("مدخلات فاسدة (يجب أن تُرفض)"); print("═"*72)
for text in INVALID:
    rok,rv,jok,jv = both_agree(text)
    ok = not rok
    p+=ok; f+=(not ok)
    print(f"{'✅' if ok else '❌'} رُفض  {text[:46]!r:48s} json.loads={'قبل' if jok else 'رفض'}")

print(); print("═"*72); print(f"{p} ناجح · {f} فاشل"); print("═"*72)
