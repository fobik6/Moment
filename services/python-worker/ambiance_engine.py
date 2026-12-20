"""Local seasonal and festival metadata. No network or locale mutation."""
import sys
import ctypes
from datetime import date, datetime, timedelta
import locale
import re

SEASONS = (
    ("winter", "冬 · 霜雪", "ocean", "#38bdf8", "#818cf8"),
    ("spring", "春 · 繁花", "rose", "#f472b6", "#34d399"),
    ("summer", "夏 · 苍翠", "grove", "#10b981", "#38bdf8"),
    ("autumn", "秋 · 琥珀", "ember", "#f59e0b", "#fb7185"),
)

# Gregorian MMDD for lunar 1/1, 5/5, 7/7, 8/15, 9/9 (ChineseLunisolarCalendar).
LUNAR = {
    2024: (210, 610, 810, 917, 1011),
    2025: (129, 531, 829, 1006, 1029),
    2026: (217, 619, 819, 925, 1018),
    2027: (206, 609, 808, 915, 1008),
    2028: (126, 528, 826, 1003, 1026),
    2029: (213, 616, 816, 922, 1016),
    2030: (203, 605, 805, 912, 1005),
    2031: (123, 624, 824, 1001, 1024),
    2032: (211, 612, 812, 919, 1012),
    2033: (131, 601, 801, 908, 1001),
    2034: (219, 620, 820, 927, 1020),
    2035: (208, 610, 810, 916, 1009),
}

CUSTOMS = {
    "spring_festival_eve": ("firecrackers", "围炉守岁", "lantern_fireworks", "守岁团圆 · 灯火迎春", ["#E11D48", "#F59E0B", "#FDE047"]),
    "spring_festival": ("palace_lantern", "岁朝悬灯", "lantern_fireworks", "辞旧迎新 · 红灯高挂、烟花贺岁", ["#E11D48", "#F59E0B", "#FDE047"]),
    "lantern_festival": ("kongming_lantern", "上元放灯", "sky_lanterns", "火树银花 · 孔明灯与花灯祈福", ["#F97316", "#FBBF24", "#EF4444"]),
    "qingming": ("willow_rain", "烟雨拂柳", "willow_rain", "细雨杏花 · 踏青寄思", ["#10B981", "#38BDF8", "#A7F3D0"]),
    "dragon_boat": ("bamboo_waves", "青竹竞渡", "bamboo_waves", "粽叶飘香 · 龙舟竞渡、艾草祈安", ["#059669", "#34D399", "#F59E0B"]),
    "qixi": ("magpie_bridge", "星河乞巧", "star_river", "银汉迢迢 · 鹊桥星河", ["#8B5CF6", "#EC4899", "#38BDF8"]),
    "mid_autumn": ("full_moon_osmanthus", "金桂望月", "osmanthus_moon", "花好月圆 · 金桂飘香、明月寄情", ["#F59E0B", "#FDE047", "#FB923C"]),
    "double_ninth": ("chrysanthemum", "登高赏菊", "autumn_chrysanthemum", "登高赏菊 · 金秋岁安", ["#EA580C", "#FACC15", "#D97706"]),
    "winter_solstice": ("plum_branch", "疏影踏雪", "plum_snow", "冬至大如年 · 踏雪寻梅、围炉暖冬", ["#E11D48", "#38BDF8", "#F59E0B"]),
    "national_day": ("festive_flags", "举国同庆", "fireworks_confetti", "华灯璀璨 · 举国同庆", ["#DC2626", "#FBBF24", "#FDE047"]),
    "new_year": ("midnight_fireworks", "烟火迎新", "fireworks_confetti", "跨年倒数 · 烟花迎新", ["#F43F5E", "#FBBF24", "#A78BFA"]),
    "jp_new_year": ("kadomatsu", "初诣祈福", "lantern_fireworks", "新年初诣 · 祈福迎春", ["#EF4444", "#FBBF24", "#FFF1F2"]),
    "hinamatsuri": ("hina_dolls", "桃花饰偶", "sakura_blizzard", "桃花盛开 · 雏偶祈福", ["#F472B6", "#FECDD3", "#86EFAC"]),
    "hanami": ("sakura", "春日赏樱", "sakura_blizzard", "樱吹雪 · 树下赏花", ["#FB7185", "#F9A8D4", "#FFE4E6"]),
    "tanabata": ("tanzaku", "竹笺许愿", "star_river", "星河许愿 · 竹枝挂短册", ["#818CF8", "#38BDF8", "#FDE047"]),
    "obon": ("floating_lanterns", "放灯寄思", "sky_lanterns", "灯笼流光 · 迎送先祖", ["#F97316", "#FBBF24", "#818CF8"]),
    "seollal": ("tteokguk", "岁拜迎春", "lantern_fireworks", "岁拜迎春 · 共品年糕汤", ["#E11D48", "#2563EB", "#FBBF24"]),
    "chuseok": ("songpyeon", "赏月尝糕", "osmanthus_moon", "满月庆丰收 · 团聚享松饼", ["#FBBF24", "#FB923C", "#FEF3C7"]),
    "valentines_day": ("red_rose", "玫瑰寄情", "star_river", "星光相伴 · 玫瑰寄情", ["#EC4899", "#FB7185", "#FBCFE8"]),
    "halloween": ("jack_o_lantern", "提灯讨糖", "sky_lanterns", "南瓜灯夜 · 讨糖巡游", ["#F97316", "#A855F7", "#FACC15"]),
    "thanksgiving": ("cornucopia", "丰收家宴", "autumn_chrysanthemum", "丰收时节 · 感恩家宴", ["#EA580C", "#FBBF24", "#B45309"]),
    "christmas": ("holly_wreath", "彩灯饰树", "christmas_snow", "冬青彩灯 · 圣诞飘雪", ["#DC2626", "#059669", "#F8FAFC"]),
}


def _custom(region, key, name):
    style = "jp_new_year" if region == "JP" and key == "new_year" else key
    motif, ritual, effect, summary, palette = CUSTOMS[style]
    return dict(id=key, name=name, motif=motif, custom_ritual=ritual,
                custom_effect=effect, custom_summary=summary, palette=palette.copy())


def _local_identity():
    try:
        name = ctypes.create_unicode_buffer(85)
        if sys.platform == "win32" and ctypes.windll.kernel32.GetUserDefaultLocaleName(name, len(name)):
            return _identity(name.value)
    except (AttributeError, OSError):
        pass
    try:
        return _identity(locale.getlocale()[0] or "")
    except (ValueError, locale.Error):
        return "zh-CN", "CN"


def _identity(name):
    parts = name.replace("_", "-").split("-")
    for i, part in enumerate(parts[1:], 1):
        if re.fullmatch("[a-zA-Z]{2}", part):
            parts[i] = part.upper()
            return "-".join(parts), parts[i]
    return "zh-CN", "CN"


def _events(year, region):
    def day(mmdd):
        return date(year, *divmod(mmdd, 100))

    # Earlier entries take priority when lunar and fixed holidays overlap.
    if region in ("CN", "HK", "TW"):
        if year in LUNAR:
            spring, dragon, qixi, moon, ninth = map(day, LUNAR[year])
            yield spring - timedelta(days=1), 1, "spring_festival_eve", "除夕", "除夕安康 · 阖家团圆", "fireworks"
            yield spring, 7, "spring_festival", "春节", "新春快乐 · 万事顺意", "lanterns"
            yield spring + timedelta(days=14), 1, "lantern_festival", "元宵节", "花好月圆", "lanterns"
            yield dragon, 1, "dragon_boat", "端午节", "端午安康", "confetti"
            yield qixi, 1, "qixi", "七夕", "七夕快乐", "petals"
            yield moon, 1, "mid_autumn", "中秋节", "明月共赏 · 阖家团圆", "lanterns"
            yield ninth, 1, "double_ninth", "重阳节", "重阳安康", "petals"
        yield day(404), 2, "qingming", "清明节", "清明寄思", "petals"
        yield day(1001), 3, "national_day", "国庆节", "国庆快乐", "fireworks"
        yield day(1221), 2, "winter_solstice", "冬至", "冬至安康", "snow_stars"
    elif region == "JP":
        yield day(303), 1, "hinamatsuri", "雏祭", "春日安好", "petals"
        yield day(401), 10, "hanami", "花见", "樱花烂漫", "petals"
        yield day(707), 1, "tanabata", "七夕", "心愿成真", "confetti"
        yield day(813), 4, "obon", "盂兰盆节", "灯火寄思", "lanterns"
    elif region == "KR":
        if year in LUNAR:
            spring, _, _, moon, _ = LUNAR[year]
            spring = {2027: 207, 2028: 127}.get(year, spring)
            yield day(spring), 1, "seollal", "설날", "새해 복 많이 받으세요", "lanterns"
            yield day(moon), 1, "chuseok", "추석", "즐거운 추석 보내세요", "lanterns"
    else:
        yield day(214), 1, "valentines_day", "情人节", "情人节快乐", "petals"
        yield day(1031), 1, "halloween", "万圣夜", "万圣夜快乐", "confetti"
        if region == "US":
            thu = day(1122) + timedelta(days=(3 - day(1122).weekday()) % 7)
            yield thu, 1, "thanksgiving", "感恩节", "感恩相伴", "confetti"
    yield day(101), 3 if region == "JP" else 1, "new_year", "元旦", "新年快乐", "fireworks"
    if region not in ("CN", "HK", "TW"):
        yield day(1224), 2 if region in ("JP", "KR") else 3, "christmas", "圣诞节", "圣诞快乐", "snow_stars"


def _festival(today, region):
    result = dict(active=False, id=None, name=None, greeting=None, effect=None, motif=None, custom_ritual=None,
                  custom_effect=None, custom_summary=None, preheat=False, preheat_festival=None,
                  palette=None, days_until=None, next_name=None, next_date=None)
    for year in range(today.year, min(today.year + 1, date.max.year) + 1):
        for start, duration, key, name, greeting, effect in _events(year, region):
            delta = (start - today).days
            if -duration < delta <= 0 and not result["active"]:
                result.update(active=True, greeting=greeting, effect=effect, **_custom(region, key, name))
            if delta > 0 and (result["days_until"] is None or delta < result["days_until"]):
                result.update(days_until=delta, next_name=name, next_date=start.isoformat())
                if delta <= 3:
                    result.update(preheat=True, preheat_festival=dict(
                        days_until=delta, **_custom(region, key, name)))
    return result


def get_ambiance(date_str=None, region_override=None):
    now = datetime.now()
    today = now.date() if date_str is None else date.fromisoformat(date_str)
    if date_str is not None and today.isoformat() != date_str:
        raise ValueError("Expected YYYY-MM-DD")
    language, region = _local_identity()
    if region_override is not None:
        if not re.fullmatch("[A-Za-z]{2}", region_override):
            raise ValueError("Expected a two-letter region")
        region = region_override.upper()
    south = region in ("AU", "NZ", "BR", "AR", "ZA", "CL")
    key, label, preset, *palette = SEASONS[(today.month // 3 + (2 if south else 0)) % 4]
    return dict(ok=True, local_date=today.isoformat(), local_time=now.strftime("%H:%M"),
                locale=language, region=region, hemisphere="south" if south else "north",
                season=dict(id=key, label=label, preset=preset, palette=palette),
                # Keep lunar previews available outside the dated lunar table.
                region_festivals=[_custom(region, event[2], event[3])
                                  for event in _events(next(iter(LUNAR)), region)],
                festival=_festival(today, region))
