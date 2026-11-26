using System;
using Unity.Collections;

namespace FireAlt.VFXForge.Data
{
    [Serializable]
    public class TextGlyphBaker : VFXArrayDataTypeBaker<VFXTextGlyph>
    {
        public GlyphAtlas GlyphAtlas;
        public string Text;

        public override NativeArray<VFXTextGlyph> Bake()
        {
            var list = new NativeList<VFXTextGlyph>(Allocator.Temp);
            VFXTextGlyph.BakeGlyphs(GlyphAtlas.asciiRange, GlyphAtlas.glyphShifts, Text, list);
            return list.AsArray();
        }
    }
}
