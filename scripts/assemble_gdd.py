#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
assemble_gdd.py — يجمع أجزاء وثيقة GDD (docs/00-GDD/parts/*) في وثيقة واحدة.

الاستخدام:
    python3 scripts/assemble_gdd.py

المخرجات:
    docs/00-GDD/Maaret-AlNar-GDD-v1.0-ar.md

الترتيب معرّف في PARTS. الفواصل (banner comments) التي تبدأ بـ <!-- تُنظّف
من الأجزاء الداخلية، ويُضاف فهرس (TOC) في البداية.
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PARTS_DIR = ROOT / "docs" / "00-GDD" / "parts"
OUT = ROOT / "docs" / "00-GDD" / "Maaret-AlNar-GDD-v1.0-ar.md"

PARTS = [
    "01_secoes_1-3.md",
    "02_secoes_4-5.md",
    "03_secao_6.md",
    "04_secao_7.md",
    "05_secoes_8-10.md",
]

TOC = """---
title: "Ma'rakat Al-Nār — Game Design Document"
version: "1.0"
status: "Phase 0 — Approved (research/non-commercial, ADR-004)"
date: "2026-12-13"
language: "ar (RTL)"
---

> **ملاحظة محرّر:** هذه الوثيقة مُجمَّعة آليًا من `docs/00-GDD/parts/` عبر `scripts/assemble_gdd.py`.
> لا تُعدّل الملف النهائي يدويًا؛ عدّل الأجزاء ثم أعد التجميع.
> الوثائق المرافقة: [البنية التقنية](../10-Architecture/Technical-Architecture-v1.0-ar.md) · [الامتثال](../90-Reference/Licensing-and-Compliance-ar.md) · [كتالوج المعارك](../90-Reference/Historical-Battles-Catalog-ar.md) · [سجل القرارات](../90-Reference/Decision-Log-ar.md).

## فهرس المحتويات

1. الرؤية والملخص التنفيذي
2. مفاهيم اللعب الأساسية
3. الهيكل التنظيمي للجيوش (Order of Battle)
4. الحلقات الأساسية (Core Loops)
5. حلقة الاستراتيجية (Strategic Layer)
6. الذكاء الاصطناعي (AI Architecture)
7. أنظمة المعركة (Combat Systems)
8. الواجهة وتجربة المستخدم (UI/UX)
9. الصوت والموسيقى (Audio)
10. مراجعة ما بعد المعركة وإعادة التشغيل (AAR & Replay)
11. القوانين الفيزيائية المعتمدة

---

"""


def strip_batch_banners(text: str) -> str:
    """يحذف كتل التعليقات التوضيحية الخاصة بالتجميع فقط (banner HTML comments)."""
    return re.sub(r"<!--\s*═+.*?═+\s*-->\s*", "", text, flags=re.S)


def demote_heading_levels(text: str) -> str:
    """يبقي المستويات كما هي — الأجزاء مكتوبة أصلًا بمستويات متسقة."""
    return text


def main() -> int:
    if not PARTS_DIR.is_dir():
        print(f"❌ مجلد الأجزاء غير موجود: {PARTS_DIR}", file=sys.stderr)
        return 1

    missing = [p for p in PARTS if not (PARTS_DIR / p).is_file()]
    if missing:
        print("❌ أجزاء مفقودة:", ", ".join(missing), file=sys.stderr)
        return 1

    chunks = [TOC]
    for name in PARTS:
        raw = (PARTS_DIR / name).read_text(encoding="utf-8").strip()
        cleaned = strip_batch_banners(raw)
        chunks.append(cleaned)
        chunks.append("\n\n---\n\n")
        print(f"✅ دُمج: {name} ({len(cleaned)} حرفًا)")

    body = "\n".join(chunks)
    body = re.sub(r"\n{4,}", "\n\n\n", body)
    # إزالة الفاصل الزائد في النهاية
    body = re.sub(r"(\n---\n)+\s*$", "\n", body)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(body, encoding="utf-8")

    headings = re.findall(r"^## .+$", body, flags=re.M)
    print(f"\n📄 كُتب: {OUT.relative_to(ROOT)}")
    print(f"📏 الحجم: {OUT.stat().st_size / 1024:.1f} KB")
    print(f"🗂️ عدد الأقسام (##): {len(headings)}")
    for h in headings:
        print("   ", h)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
