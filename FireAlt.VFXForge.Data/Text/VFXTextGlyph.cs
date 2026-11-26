using System;
using FireAlt.Core.Extensions;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine.VFX;

namespace FireAlt.VFXForge.Data
{
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)]
    public struct VFXTextGlyph
    {
        private const int ZERO_ASCII = '0';
        private const int MINUS_ASCII = '-';
        private const int NO_ASCII = -1;

        public uint GlyphIndex;
        public float GlyphShift;

        public static void BakeGlyphs(int2 asciiRange, ReadOnlySpan<float> glyphShifts, FixedString32Bytes text,
            NativeList<VFXTextGlyph> dataList)
        {
            var prevAscii = NO_ASCII;
            var shift = 0f;
            for (var i = 0; i < text.Length; i++)
            {
                AddGlyph(asciiRange, glyphShifts, ref prevAscii, ref shift, text.Peek(i).value, dataList);
            }

            ShiftToCenter(dataList);
        }

        public static void BakeGlyphs(int2 asciiRange, ReadOnlySpan<float> glyphShifts, int number,
            NativeList<VFXTextGlyph> dataList)
        {
            var prevAscii = NO_ASCII;
            var shift = 0f;
            var num = math.abs(number);

            do
            {
                AddGlyph(asciiRange, glyphShifts, ref prevAscii, ref shift, ZERO_ASCII + num % 10, dataList);
                num /= 10;
            }
            while (num > 0);

            if (number < 0)
            {
                AddGlyph(asciiRange, glyphShifts, ref prevAscii, ref shift, MINUS_ASCII, dataList);
            }

            dataList.Reverse();
            ShiftToCenter(dataList);
        }

        private static void AddGlyph(int2 asciiRange, ReadOnlySpan<float> glyphShifts, ref int prevAscii,
            ref float shift, int ascii, NativeList<VFXTextGlyph> dataList)
        {
            if (prevAscii != NO_ASCII)
            {
                shift += CalculateNextGlyphShift(asciiRange, glyphShifts, prevAscii, ascii);
            }

            prevAscii = ascii;
            dataList.Add(new VFXTextGlyph
            {
                GlyphIndex = (uint)(ascii - asciiRange.x),
                GlyphShift = shift,
            });
        }

        private static void ShiftToCenter(NativeList<VFXTextGlyph> dataList)
        {
            if (dataList.Length <= 1)
            {
                return;
            }

            var halfTextLength = dataList[^1].GlyphShift / 2f;
            for (var i = 0; i < dataList.Length; i++)
            {
                dataList.ElementAt(i).GlyphShift -= halfTextLength;
            }
        }

        private static float CalculateNextGlyphShift(int2 asciiRange, ReadOnlySpan<float> glyphShifts,
            int currentAscii, int nextAscii)
        {
            var currentShift = GetGlyphShift(asciiRange, glyphShifts, currentAscii);
            return (currentShift + GetGlyphShift(asciiRange, glyphShifts, nextAscii)) * 0.5f;
        }

        private static float GetGlyphShift(int2 asciiRange, ReadOnlySpan<float> glyphShifts, int ascii)
        {
            if (ascii < asciiRange.x || ascii > asciiRange.y)
            {
                throw new ArgumentOutOfRangeException(nameof(ascii), ascii, "The glyph is not present in this atlas.");
            }

            return glyphShifts[ascii - asciiRange.x];
        }
    }
}
