using System;
using System.Linq;
using FireAlt.VFXForge.Data;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace FireAlt.VFXForge.Tests
{
    public class VFXTextGlyphTests
    {
        private static readonly int2 AsciiRange = new('-', '9');
        private static readonly float[] GlyphShifts = CreateGlyphShifts();

        [Test]
        public void BakeGlyphs_Text_CentersAdvancesAroundZero()
        {
            using var list = new NativeList<VFXTextGlyph>(Allocator.Temp);

            VFXTextGlyph.BakeGlyphs(AsciiRange, GlyphShifts, new FixedString32Bytes("-1"), list);

            Assert.That(GetIndices(list), Is.EqualTo(new uint[] { 0, 4 }));
            Assert.That(list.AsArray().Select(glyph => glyph.GlyphShift), Is.EqualTo(new[] { -0.375f, 0.375f }));
        }

        [Test]
        public void BakeGlyphs_NegativeNumber_OrdersGlyphsMostSignificantFirst()
        {
            using var list = new NativeList<VFXTextGlyph>(Allocator.Temp);

            VFXTextGlyph.BakeGlyphs(AsciiRange, GlyphShifts, -12, list);

            Assert.That(GetIndices(list), Is.EqualTo(new uint[] { 0, 4, 5 }));
        }

        [Test]
        public void BakeGlyphs_Number_MatchesItsText()
        {
            using var numberList = new NativeList<VFXTextGlyph>(Allocator.Temp);
            using var textList = new NativeList<VFXTextGlyph>(Allocator.Temp);

            VFXTextGlyph.BakeGlyphs(AsciiRange, GlyphShifts, -12, numberList);
            VFXTextGlyph.BakeGlyphs(AsciiRange, GlyphShifts, new FixedString32Bytes("-12"), textList);

            Assert.That(numberList.AsArray().ToArray(), Is.EqualTo(textList.AsArray().ToArray()));
        }

        [Test]
        public void BakeGlyphs_Zero_AddsSingleZeroGlyph()
        {
            using var list = new NativeList<VFXTextGlyph>(Allocator.Temp);

            VFXTextGlyph.BakeGlyphs(AsciiRange, GlyphShifts, 0, list);

            Assert.That(GetIndices(list), Is.EqualTo(new uint[] { 3 }));
        }

        [Test]
        public void BakeGlyphs_CharacterOutsideAtlas_Throws()
        {
            using var list = new NativeList<VFXTextGlyph>(Allocator.Temp);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                VFXTextGlyph.BakeGlyphs(AsciiRange, GlyphShifts, new FixedString32Bytes("1A"), list));
        }

        private static uint[] GetIndices(NativeList<VFXTextGlyph> list)
        {
            return list.AsArray().Select(glyph => glyph.GlyphIndex).ToArray();
        }

        private static float[] CreateGlyphShifts()
        {
            var shifts = Enumerable.Repeat(1f, AsciiRange.y - AsciiRange.x + 1).ToArray();
            shifts[0] = 0.5f;
            return shifts;
        }
    }
}
