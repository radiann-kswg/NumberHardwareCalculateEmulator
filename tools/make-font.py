"""アプリに同梱する日本語フォントを作る。使い方: py -I tools/make-font.py <NotoSansJP-VF.ttf> <出力>

Noto Sans JP（SIL OFL 1.1）を太さ 500 に固定し、ASCII・かな・記号・JIS 第 1 水準の漢字に絞る。
"""
import sys
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

source, target = sys.argv[1:]
chars = set(range(0x20, 0x7F)) | {0x2014, 0x2212, 0x2190, 0x2191, 0x2192, 0x2193, 0x2713, 0x2715, 0x00D7}
for row in range(1, 48):  # 1〜8 区は記号・英数・かな、16〜47 区は第 1 水準
    if 9 <= row <= 15:
        continue
    for cell in range(1, 95):
        try:
            chars.add(ord(bytes([row + 0xA0, cell + 0xA0]).decode("euc_jp")))
        except UnicodeDecodeError:
            pass

font = instancer.instantiateVariableFont(TTFont(source), {"wght": 500})
options = subset.Options(layout_features=[], name_IDs=["*"], notdef_outline=True)
maker = subset.Subsetter(options)
maker.populate(unicodes=chars)
maker.subset(font)
missing = sorted(chars - set(font.getBestCmap()))
font.save(target)
print(len(font.getGlyphOrder()), "glyphs", "missing", [hex(c) for c in missing])
