using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Vision
{
    /// <summary>
    /// شبكة ضباب الحرب (Fog of War) — طبقتان لكل جانب:
    ///   1. **Seen** (مُستكشَفة): هل رآها الجانب في أي وقت؟ (تبقى ظاهرة كتضاريس).
    ///   2. **Visible** (مرئية الآن): هل يراها الآن؟ (تتحدث كل tick).
    ///
    /// لماذا طبقتان؟ لأن اللاعب يحتاج معرفة التضاريس (المُستكشَفة سابقًا) لكن
    /// لا يرى الوحدات المعادية التي غادرت النطاق. هذا الفرق بين «خرائط ضبابية»
    /// و«ضباب حرب» في ألعاب RTS الكلاسيكية.
    ///
    /// التمثيل: مصفوفة bit (uint64 لكل 64 خلية) — لا بايت لكل خلية.
    /// 256×256 خلية = 8KB لكل جانبه بدل 64KB لو byte. الأداء والحتمية أولًا.
    /// </summary>
    public sealed class FogOfWarGrid
    {
        private readonly ulong[] _seenBits;
        private readonly ulong[] _visibleBits;
        private readonly int _width;
        private readonly int _depth;
        private readonly float _cellSize;

        /// <summary>عدد خلايا الضباب شرقًا.</summary>
        public int Width => _width;

        /// <summary>عدد خلايا الضباب شمالًا.</summary>
        public int Depth => _depth;

        /// <summary>مقاس الخلية بالمتر (أفقي = عمودي).</summary>
        public float CellSizeMeters => _cellSize;

        /// <summary>عدد الخلايا الكلي.</summary>
        public int CellCount => _width * _depth;

        public FogOfWarGrid(float fieldWidthMeters, float fieldDepthMeters, float cellSizeMeters = 50f)
        {
            _cellSize = Math.Max(5f, cellSizeMeters);
            _width = Math.Max(1, (int)Math.Ceiling(fieldWidthMeters / _cellSize));
            _depth = Math.Max(1, (int)Math.Ceiling(fieldDepthMeters / _cellSize));

            int words = (CellCount + 63) / 64;
            _seenBits = new ulong[words];
            _visibleBits = new ulong[words];
        }

        /// <summary>معرّف الخلية من إحداثي محلي (متر).</summary>
        public int IndexOf(float eastMeters, float northMeters)
        {
            int x = ClampIndex((eastMeters + _width * _cellSize * 0.5f) / _cellSize, _width);
            int z = ClampIndex((northMeters + _depth * _cellSize * 0.5f) / _cellSize, _depth);
            return z * _width + x;
        }

        private static int ClampIndex(float value, int size)
        {
            int index = (int)value;
            if (index < 0) return 0;
            if (index >= size) return size - 1;
            return index;
        }

        /// <summary>يحوّل معرّف الخلية إلى مركزها (متر).</summary>
        public void CellCenter(int index, out float east, out float north)
        {
            int x = index % _width;
            int z = index / _width;

            east = (x + 0.5f) * _cellSize - _width * _cellSize * 0.5f;
            north = (z + 0.5f) * _cellSize - _depth * _cellSize * 0.5f;
        }

        // ── الكتابة ──

        /// <summary>يُعلّم خلية مرئية الآن + مُستكشَفة.</summary>
        public void MarkVisible(int index)
        {
            if (index < 0 || index >= CellCount) return;
            SetBit(_visibleBits, index);
            SetBit(_seenBits, index);
        }

        /// <summary>يُعلّم دائرة كاملة مرئية (نطاق رؤية وحدة).</summary>
        public void MarkCircleVisible(float east, float north, float radiusMeters)
        {
            if (radiusMeters <= 0f) return;

            int cellsRadius = (int)Math.Ceiling(radiusMeters / _cellSize);
            int centerIndex = IndexOf(east, north);
            int cx = centerIndex % _width;
            int cz = centerIndex / _width;

            float radiusSq = radiusMeters * radiusMeters;

            for (int dz = -cellsRadius; dz <= cellsRadius; dz++)
            {
                int z = cz + dz;
                if (z < 0 || z >= _depth) continue;

                for (int dx = -cellsRadius; dx <= cellsRadius; dx++)
                {
                    int x = cx + dx;
                    if (x < 0 || x >= _width) continue;

                    float cellEast = (x + 0.5f) * _cellSize - _width * _cellSize * 0.5f;
                    float cellNorth = (z + 0.5f) * _cellSize - _depth * _cellSize * 0.5f;

                    float de = cellEast - east;
                    float dn = cellNorth - north;

                    if (de * de + dn * dn <= radiusSq)
                        MarkVisible(z * _width + x);
                }
            }
        }

        /// <summary>يسحب «مرئية الآن» (يُستدعى في بداية كل دورة كشف).</summary>
        public void ClearVisible() => Array.Clear(_visibleBits, 0, _visibleBits.Length);

        // ── القراءة ──

        /// <summary>هل الخلية مرئية الآن (بالفهرس)؟</summary>
        public bool IsVisible(int index) =>
            index >= 0 && index < CellCount && GetBit(_visibleBits, index);

        /// <summary>هل اكتُشفت الخلية يومًا (بالفهرس)؟</summary>
        public bool HasBeenSeen(int index) =>
            index >= 0 && index < CellCount && GetBit(_seenBits, index);

        /// <summary>هل الموقع مرئي الآن؟</summary>
        public bool IsVisibleAt(float east, float north) => IsVisible(IndexOf(east, north));

        /// <summary>هل الموقع مُستكشَف؟</summary>
        public bool HasBeenSeenAt(float east, float north) => HasBeenSeen(IndexOf(east, north));

        /// <summary>نسبة الخلايا المُستكشَفة (للـ HUD والتقارير).</summary>
        public float SeenRatio
        {
            get
            {
                int seen = 0;
                foreach (ulong word in _seenBits)
                    seen += PopCount(word);

                return CellCount > 0 ? (float)seen / CellCount : 0f;
            }
        }

        /// <summary>نسبة الخلايا المرئية الآن.</summary>
        public float VisibleRatio
        {
            get
            {
                int visible = 0;
                foreach (ulong word in _visibleBits)
                    visible += PopCount(word);

                return CellCount > 0 ? (float)visible / CellCount : 0f;
            }
        }

        /// <summary>نسخة للقراءة فقط (للـ Minimap في المرحلة 8).</summary>
        public IReadOnlyList<ulong> SeenWords => _seenBits;

        public IReadOnlyList<ulong> VisibleWords => _visibleBits;

        // ── أدوات bit ──

        private static void SetBit(ulong[] words, int index)
        {
            words[index >> 6] |= 1UL << (index & 63);
        }

        private static bool GetBit(ulong[] words, int index)
        {
            return (words[index >> 6] & (1UL << (index & 63))) != 0;
        }

        private static int PopCount(ulong value)
        {
            int count = 0;
            while (value != 0) { value &= value - 1; count++; }
            return count;
        }

        /// <summary>يلغي كل شيء (بداية معركة جديدة).</summary>
        public void Reset()
        {
            Array.Clear(_seenBits, 0, _seenBits.Length);
            Array.Clear(_visibleBits, 0, _visibleBits.Length);
        }

        public override string ToString() =>
            $"Fog {_width}×{_depth} @ {_cellSize:F0}m · مستكشَف {SeenRatio:P0} · مرئي {VisibleRatio:P0}";
    }
}
