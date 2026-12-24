# 卡牌占位 LOGO：借用旧工程图标 + 同风格程序化补齐（GG-LF 原版风格：近黑底 + 阵营色线条符文）
# 共生圆 / 方舟方 / 观测三角 / 混沌三形编织；内芯按 CardDef.Glyph 变体。
# 用法：在工程根目录运行 python3 Tools/Art/gen_card_icons.py [旧工程占位图标目录]
# 输出 Assets/Resources/Art/Placeholder/<cardId>.png 与 cat_<category>.png（美术推翻时只换图/映射）
from PIL import Image, ImageDraw
import os, re, shutil, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OLD = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(ROOT), 'gg-lf-unity-m0', 'Assets', 'Resources', 'Art', 'Placeholder')
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Art', 'Placeholder')
os.makedirs(OUT, exist_ok=True)

# 旧工程图标 -> Canonical 卡牌 id（借用素材，改名拷贝）
REUSE = {
    'sym_amp': 'sym_amp', 'purge_spore': 'sym_purge', 'sprout': 'sym_sprout',
    'weaver': 'sym_vine', 'wood_wall': 'sym_wall',
    'ark_oil': 'ark_oil', 'ark_infantry': 'ark_infantry', 'ark_sniper': 'ark_sniper',
    'ark_amp': 'ark_elec_amp', 'ark_shieldman': 'ark_shield',
    'space_accumulator': 'obs_acc', 'observer': 'obs_marker',
    'gravity_well': 'obs_frequency', 'phase_anchor': 'obs_anchor',
}
PAL = {  # 阵营色 / 深底（源自 GG-LF data.js 色板）
    'plant': ((95, 208, 122), (22, 59, 40)),
    'human': ((98, 168, 255), (23, 43, 69)),
    'third': ((181, 140, 255), (42, 29, 69)),
    'chaos': ((242, 193, 78), (58, 42, 16)),
}

def frame(d, col, deep):
    d.rounded_rectangle([6, 6, 122, 122], 14, fill=deep, outline=col, width=3)

def faction_mark(d, faction, col):
    if faction == 'plant':
        d.ellipse([30, 30, 98, 98], outline=col, width=4)
    elif faction == 'human':
        d.rectangle([30, 30, 98, 98], outline=col, width=4)
    elif faction == 'third':
        d.polygon([(64, 24), (102, 98), (26, 98)], outline=col, width=4)
    else:  # chaos 三形编织
        d.ellipse([28, 28, 76, 76], outline=col, width=3)
        d.rectangle([52, 52, 100, 100], outline=col, width=3)
        d.polygon([(64, 34), (94, 90), (34, 90)], outline=col, width=3)

def glyph_core(d, glyph, col):
    cx = cy = 64
    if glyph in ('bolt', 'overcharge'):
        d.polygon([(70, 38), (50, 68), (62, 68), (56, 92), (80, 58), (67, 58)], fill=col)
    elif glyph in ('shield', 'aegis', 'sterile'):
        d.polygon([(64, 40), (84, 48), (84, 70), (64, 90), (44, 70), (44, 48)], outline=col, width=4)
    elif glyph in ('eye', 'target'):
        d.ellipse([42, 48, 86, 80], outline=col, width=4); d.ellipse([57, 57, 71, 71], fill=col)
    elif glyph in ('roots', 'link', 'reclaim', 'spore'):
        for dx in (-16, 0, 16):
            d.line([cx, 44, cx + dx, 88], fill=col, width=4)
            d.ellipse([cx + dx - 5, 83, cx + dx + 5, 93], fill=col)
        d.ellipse([57, 37, 71, 51], fill=col)
    elif glyph in ('gravity', 'singularity', 'nexus', 'collapse', 'curvature'):
        for r in (24, 16, 8):
            d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=col, width=3)
        d.ellipse([60, 60, 68, 68], fill=col)
    elif glyph in ('wave', 'arc', 'burst'):
        for r in (10, 18, 26):
            d.arc([cx - r, cy - r, cx + r, cy + r], 300, 60, fill=col, width=4)
        d.ellipse([59, 59, 69, 69], fill=col)
    elif glyph == 'cross':
        d.rectangle([58, 40, 70, 88], fill=col); d.rectangle([40, 58, 88, 70], fill=col)
    elif glyph == 'infinity':
        d.ellipse([38, 50, 66, 78], outline=col, width=4)
        d.ellipse([62, 50, 90, 78], outline=col, width=4)
    elif glyph == 'chrono':
        d.ellipse([40, 40, 88, 88], outline=col, width=4)
        d.line([64, 64, 64, 48], fill=col, width=4); d.line([64, 64, 76, 70], fill=col, width=4)
    elif glyph == 'anchor':
        d.line([64, 38, 64, 88], fill=col, width=4)
        d.arc([42, 52, 86, 96], 20, 160, fill=col, width=4)
        d.ellipse([57, 34, 71, 48], outline=col, width=3)
    elif glyph in ('shooter', 'rail'):
        d.line([42, 84, 84, 44], fill=col, width=5)
        d.polygon([(84, 36), (90, 52), (74, 50)], fill=col)
        d.ellipse([38, 80, 50, 92], fill=col)
    elif glyph == 'purge':
        for a in range(0, 360, 60):
            import math
            x, y = cx + 22 * math.cos(math.radians(a)), cy + 22 * math.sin(math.radians(a))
            d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=col)
        d.ellipse([58, 58, 70, 70], fill=col)
    else:  # node 等默认节点
        d.ellipse([52, 52, 76, 76], outline=col, width=4); d.ellipse([59, 59, 69, 69], fill=col)
        for x, y in ((64, 36), (64, 92), (36, 64), (92, 64)):
            d.line([64, 64, x, y], fill=col, width=3)
            d.ellipse([x - 4, y - 4, x + 4, y + 4], fill=col)

def make_icon(faction, glyph, name):
    col, deep = PAL[faction]
    im = Image.new('RGBA', (128, 128), (7, 10, 11, 255)); d = ImageDraw.Draw(im)
    frame(d, col, deep); faction_mark(d, faction, col); glyph_core(d, glyph, col)
    n = sum(name.encode()) % 5 + 2
    for i in range(n):
        x = 28 + i * 16; d.line([x, 108, x, 116], fill=col, width=3)
    return im

# 从 GameData.cs 解析全部卡牌（id/category/faction/glyph）
src = open(os.path.join(ROOT, 'Assets', 'Sim', 'GameData.cs'), encoding='utf-8').read()
cards = re.findall(
    r'\{ "([^"]+)", new CardDef \{ Id = "[^"]+", Category = "([^"]+)", Name = "[^"]+", '
    r'En = "[^"]*", Faction = "([^"]+)", Kind = "[^"]+", Role = "[^"]*", Glyph = "([^"]*)"', src)
reused = generated = 0
for cid, cat, faction, glyph in cards:
    dst = os.path.join(OUT, cid + '.png')
    old = os.path.join(OLD, REUSE.get(cid, '') + '.png') if cid in REUSE else None
    if old and os.path.exists(old):
        shutil.copyfile(old, dst); reused += 1
    else:
        make_icon(faction, glyph, cid).save(dst); generated += 1

# 分类图标：中性金线条（建筑方/战术闪电/常规圆/精英菱）
CATS = {'build': 'node', 'tactic': 'bolt', 'regular': 'shooter', 'elite': 'eye'}
for cat, glyph in CATS.items():
    col, deep = (236, 240, 244), (23, 31, 35)
    im = Image.new('RGBA', (128, 128), (7, 10, 11, 255)); d = ImageDraw.Draw(im)
    frame(d, col, deep)
    if cat == 'build': d.rectangle([34, 34, 94, 94], outline=col, width=4)
    elif cat == 'regular': d.ellipse([32, 32, 96, 96], outline=col, width=4)
    elif cat == 'elite': d.polygon([(64, 26), (98, 64), (64, 102), (30, 64)], outline=col, width=4)
    glyph_core(d, glyph, col)
    im.save(os.path.join(OUT, 'cat_' + cat + '.png'))

print(f'cards={len(cards)} reused={reused} generated={generated} categories={len(CATS)}')
