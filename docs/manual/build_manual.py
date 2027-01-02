# -*- coding: utf-8 -*-
"""Build the user-facing Music Toppin manual."""
import os

VERSION = "1.12.10"
DATE_DISPLAY = "2027 年 1 月"
DATE_ISO = "2027-01-02"
PAGE_VERSION = 31  # 与 src/MusicToppin/OverlayServer.cs 的 OverlayState.PageVersion 保持一致
from docx import Document
from docx.shared import Cm, Pt, RGBColor, Emu
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.section import WD_SECTION
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.enum.text import WD_LINE_SPACING

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SHOTS = os.path.join(ROOT, "docs", "screenshots")
MANUAL_ASSETS = os.path.join(ROOT, "docs", "manual", "assets")
os.makedirs(MANUAL_ASSETS, exist_ok=True)
try:
    from PIL import Image
    src = Image.open(os.path.join(SHOTS, "installer.png")).convert("RGB")
    src.save(os.path.join(MANUAL_ASSETS, "installer-crop.png"))  # 新深色安装器整窗干净截图，不裁底部按钮区
    src = Image.open(os.path.join(SHOTS, "hud-green.png")).convert("RGB")
    src.crop((25, 24, src.width - 25, max(1, src.height - 30))).save(os.path.join(MANUAL_ASSETS, "hud-green-crop.png"))
    src = Image.open(os.path.join(SHOTS, "hud-killfeed.png")).convert("RGB")
    # 精确裁到卡片外沿（避开左侧/顶部网页文字与右侧白边），含当前卡与完整上一首灰卡
    src.crop((32, 20, 436, 270)).save(os.path.join(MANUAL_ASSETS, "hud-killfeed-crop.png"))
    src = Image.open(os.path.join(SHOTS, "hud-neon.png")).convert("RGB")
    src.crop((21, 20, 425, 201)).save(os.path.join(MANUAL_ASSETS, "hud-neon-crop.png"))
except Exception:
    pass
OUT_DOCX = os.path.join(ROOT, "docs", "直播点歌机使用说明_v" + VERSION + ".docx")
def _size_kb(path):
    return ("%.1f" % (os.path.getsize(path) / 1024.0)).rstrip("0").rstrip(".")
# 体积在手册生成时直接读取最终 build.ps1 产物，杜绝手填过期数字
SETUP_KB = _size_kb(os.path.join(ROOT, "build", "MusicToppin-Setup.exe"))
APP_KB = _size_kb(os.path.join(ROOT, "build", "app", "MusicToppin.exe"))

NAVY = RGBColor(0x14, 0x21, 0x3D)
TEAL = RGBColor(0x2A, 0x6F, 0x6B)
CORAL = RGBColor(0xC9, 0x5A, 0x3B)
GRAY = RGBColor(0x5B, 0x64, 0x70)
LIGHT_GRAY = RGBColor(0x8A, 0x94, 0xA1)
WHITE = RGBColor(0xFF, 0xFF, 0xFF)
BODY = RGBColor(0x33, 0x38, 0x40)

FONT_CN = "Microsoft YaHei"
FONT_EN = "Segoe UI"

doc = Document()

# ---------- page setup ----------
sec = doc.sections[0]
sec.page_width = Cm(21)
sec.page_height = Cm(29.7)
sec.left_margin = Cm(2.0)
sec.right_margin = Cm(2.0)
sec.top_margin = Cm(1.9)
sec.bottom_margin = Cm(1.8)
sec.header_distance = Cm(0.9)
sec.footer_distance = Cm(0.8)
sec.different_first_page_header_footer = True

# ---------- base styles ----------
styles = doc.styles
normal = styles["Normal"]
normal.font.name = FONT_EN
normal.font.size = Pt(10.5)
normal.font.color.rgb = BODY
normal.paragraph_format.line_spacing = 1.42
normal.paragraph_format.space_after = Pt(4)
normal._element.rPr.rFonts.set(qn("w:eastAsia"), FONT_CN)

for name, size, color, before, after in [
    ("Heading 1", 20, NAVY, 4, 6),
    ("Heading 2", 14, TEAL, 12, 5),
    ("Heading 3", 11.5, NAVY, 10, 4),
]:
    st = styles[name]
    st.font.name = FONT_EN
    st.font.size = Pt(size)
    st.font.bold = True
    st.font.color.rgb = color
    st.paragraph_format.space_before = Pt(4 if name == "Heading 1" else before)
    st.paragraph_format.space_after = Pt(after)
    st.paragraph_format.keep_with_next = True
    if name == "Heading 1":
        st.paragraph_format.page_break_before = True  # 每章固定另起一页（page_break() 为空实现，避免双重分页）
    st._element.rPr.rFonts.set(qn("w:eastAsia"), FONT_CN)

for name in ["List Bullet", "List Number"]:
    st = styles[name]
    st.font.name = FONT_EN
    st.font.size = Pt(10.5)
    st.font.color.rgb = BODY
    st.paragraph_format.line_spacing = 1.38
    st.paragraph_format.space_after = Pt(3.5)
    st._element.rPr.rFonts.set(qn("w:eastAsia"), FONT_CN)

# ---------- helpers ----------
def set_run(run, size=10.5, bold=False, color=BODY, italic=False, font_cn=FONT_CN):
    run.font.name = FONT_EN
    run.font.size = Pt(size)
    run.font.bold = bold
    run.font.italic = italic
    run.font.color.rgb = color
    run._element.rPr.rFonts.set(qn("w:eastAsia"), font_cn)

def para(text="", style=None, size=10.5, bold=False, color=BODY, align=None,
         before=None, after=None, line=None, indent=None):
    p = doc.add_paragraph(style=style)
    if text:
        r = p.add_run(text)
        set_run(r, size=size, bold=bold, color=color)
    if align is not None:
        p.alignment = align
    if before is not None:
        p.paragraph_format.space_before = Pt(before)
    if after is not None:
        p.paragraph_format.space_after = Pt(after)
    if line is not None:
        p.paragraph_format.line_spacing = line
    if indent is not None:
        p.paragraph_format.left_indent = Cm(indent)
    return p

def rich(parts, style=None, size=10.5, after=None, before=None, align=None, line=None):
    p = doc.add_paragraph(style=style)
    for item in parts:
        if isinstance(item, str):
            text, bold, color = item, False, BODY
        else:
            text = item[0]
            bold = item[1] if len(item) > 1 else False
            color = item[2] if len(item) > 2 else BODY
        r = p.add_run(text)
        set_run(r, size=size, bold=bold, color=color)
    if after is not None: p.paragraph_format.space_after = Pt(after)
    if before is not None: p.paragraph_format.space_before = Pt(before)
    if align is not None: p.alignment = align
    if line is not None: p.paragraph_format.line_spacing = line
    return p

def shade(cell, fill):
    tcPr = cell._tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), fill)
    tcPr.append(shd)

def cell_margins(cell, top=120, bottom=120, left=180, right=180):
    tcPr = cell._tc.get_or_add_tcPr()
    mar = OxmlElement("w:tcMar")
    for tag, value in (("top", top), ("bottom", bottom), ("start", left), ("end", right)):
        el = OxmlElement("w:" + tag)
        el.set(qn("w:w"), str(value))
        el.set(qn("w:type"), "dxa")
        mar.append(el)
    tcPr.append(mar)

def set_table_borders(table, color="D9E2E0", size=6):
    tblPr = table._tbl.tblPr
    borders = OxmlElement("w:tblBorders")
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        el = OxmlElement("w:" + edge)
        el.set(qn("w:val"), "single")
        el.set(qn("w:sz"), str(size))
        el.set(qn("w:space"), "0")
        el.set(qn("w:color"), color)
        borders.append(el)
    tblPr.append(borders)

def no_borders(table):
    tblPr = table._tbl.tblPr
    borders = OxmlElement("w:tblBorders")
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        el = OxmlElement("w:" + edge)
        el.set(qn("w:val"), "nil")
        borders.append(el)
    tblPr.append(borders)

def spacer(points=6):
    p = doc.add_paragraph()
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    p.paragraph_format.line_spacing = Pt(points)  # Length 触发 exact 行距，避免空段落默认占一整行 24pt
    return p

def prevent_row_split(table):
    for row in table.rows:
        trPr = row._tr.get_or_add_trPr()
        if trPr.find(qn("w:cantSplit")) is None:
            trPr.append(OxmlElement("w:cantSplit"))

def callout(title, lines, fill="EAF4F2", bar="2A6F6B", title_color=TEAL):
    t = doc.add_table(rows=1, cols=1)
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    t.autofit = False
    t.columns[0].width = Cm(16.6)
    no_borders(t)
    prevent_row_split(t)  # 提示框整体不跨页拆断
    cell = t.cell(0, 0)
    cell.width = Cm(16.6)
    shade(cell, fill)
    cell_margins(cell, top=130, bottom=130, left=220, right=200)
    # left accent bar
    tcPr = cell._tc.get_or_add_tcPr()
    b = OxmlElement("w:tcBorders")
    left = OxmlElement("w:left")
    left.set(qn("w:val"), "single"); left.set(qn("w:sz"), "24")
    left.set(qn("w:space"), "0"); left.set(qn("w:color"), bar)
    b.append(left)
    tcPr.append(b)
    p = cell.paragraphs[0]
    p.paragraph_format.space_after = Pt(2)
    r = p.add_run(title)
    set_run(r, size=10, bold=True, color=title_color)
    for line in lines:
        q = cell.add_paragraph()
        q.paragraph_format.space_after = Pt(1.5)
        q.paragraph_format.line_spacing = 1.3
        for item in line:
            if isinstance(item, str):
                text, bold, color = item, False, BODY
            else:
                text = item[0]; bold = item[1] if len(item) > 1 else False
                color = item[2] if len(item) > 2 else BODY
            rr = q.add_run(text)
            set_run(rr, size=9.5, bold=bold, color=color)
    spacer(6)

def bullet(text, bold_prefix=None, style="List Bullet"):
    p = doc.add_paragraph(style=style)
    if bold_prefix:
        r = p.add_run(bold_prefix)
        set_run(r, size=10.5, bold=True, color=NAVY)
    r = p.add_run(text)
    set_run(r, size=10.5)

def numbered(text, bold_prefix=None):
    _num_counter[0] += 1
    p = doc.add_paragraph()
    p.paragraph_format.left_indent = Cm(0.85)
    p.paragraph_format.first_line_indent = Cm(-0.85)
    p.paragraph_format.space_after = Pt(3.5)
    p.paragraph_format.line_spacing = 1.35
    r = p.add_run(str(_num_counter[0]) + ".  ")
    set_run(r, size=10.5, bold=True, color=TEAL)
    if bold_prefix:
        r = p.add_run(bold_prefix)
        set_run(r, size=10.5, bold=True, color=NAVY)
    r = p.add_run(text)
    set_run(r, size=10.5)

def image(name, width_cm=12, caption=None):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Pt(6)
    p.paragraph_format.space_after = Pt(2)
    if caption:
        p.paragraph_format.keep_with_next = True  # 图与图注不跨页分离
    p.add_run().add_picture(os.path.join(MANUAL_ASSETS if os.path.exists(os.path.join(MANUAL_ASSETS, name)) else SHOTS, name), width=Cm(width_cm))
    if caption:
        c = doc.add_paragraph()
        c.alignment = WD_ALIGN_PARAGRAPH.CENTER
        c.paragraph_format.space_after = Pt(8)
        r = c.add_run(caption)
        set_run(r, size=8.5, color=LIGHT_GRAY)

def page_break():
    # 章标题由 Heading 1 的 page_break_before 自动分页，这里保留空实现兼容旧调用
    return

_num_counter = [0]
def H(text, level=1):
    _num_counter[0] = 0
    return doc.add_heading(text, level=level)

def data_table(headers, rows, widths=None, font=9.5):
    t = doc.add_table(rows=1, cols=len(headers))
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    t.autofit = False
    set_table_borders(t)
    if widths:
        for i, w in enumerate(widths):
            t.columns[i].width = Cm(w)
    hdr = t.rows[0]
    for i, h in enumerate(headers):
        c = hdr.cells[i]
        if widths: c.width = Cm(widths[i])
        shade(c, "14213D")
        cell_margins(c, top=85, bottom=85)
        p = c.paragraphs[0]
        p.paragraph_format.space_after = Pt(0)
        r = p.add_run(h)
        set_run(r, size=font, bold=True, color=WHITE)
    for ri, row in enumerate(rows):
        cells = t.add_row().cells
        for i, val in enumerate(row):
            c = cells[i]
            if widths: c.width = Cm(widths[i])
            if ri % 2 == 1: shade(c, "F5F8F7")
            cell_margins(c, top=75, bottom=75)
            p = c.paragraphs[0]
            p.paragraph_format.space_after = Pt(0)
            p.paragraph_format.line_spacing = 1.25
            r = p.add_run(str(val))
            set_run(r, size=font, bold=(i == 0 and len(headers) > 2 and False))
    # 单行不拆断；长表仅表头与首行保持同页（跨页重复表头），短表（≤4 行）整表保持同页避免拆成两行孤零零一页
    prevent_row_split(t)
    hdrPr = t.rows[0]._tr.get_or_add_trPr()
    hdrPr.append(OxmlElement("w:tblHeader"))
    rows_to_keep = t.rows if len(t.rows) <= 4 else t.rows[:1]
    for row in rows_to_keep:
        for cell in row.cells:
            for p in cell.paragraphs:
                p.paragraph_format.keep_with_next = True
    if len(t.rows) <= 4:
        # 连同紧邻的前导说明段/标题一起保持（跳过中间 spacer 段落）
        body_children = list(doc.element.body)
        for idx in range(len(body_children) - 2, max(-1, len(body_children) - 5), -1):
            el = body_children[idx]
            if el.tag == qn("w:p"):
                from docx.text.paragraph import Paragraph
                Paragraph(el, doc._body).paragraph_format.keep_with_next = True
    spacer(6)
    return t

# header / footer
hdr = sec.header
hp = hdr.paragraphs[0]
hp.alignment = WD_ALIGN_PARAGRAPH.RIGHT
r = hp.add_run("Music Toppin 使用手册  ·  v" + VERSION)
set_run(r, size=8.5, color=LIGHT_GRAY)

ftr = sec.footer
fp = ftr.paragraphs[0]
fp.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = fp.add_run("第 ")
set_run(r, size=9, color=LIGHT_GRAY)
fld1 = OxmlElement("w:fldChar"); fld1.set(qn("w:fldCharType"), "begin")
instr = OxmlElement("w:instrText"); instr.set(qn("xml:space"), "preserve"); instr.text = " PAGE "
fld2 = OxmlElement("w:fldChar"); fld2.set(qn("w:fldCharType"), "end")
run = fp.add_run(); run._r.append(fld1)
run = fp.add_run(); run._r.append(instr)
run = fp.add_run(); run._r.append(fld2)
r = fp.add_run(" 页")
set_run(r, size=9, color=LIGHT_GRAY)

# =====================================================================
# COVER
# =====================================================================
p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(32)
p.paragraph_format.space_after = Pt(4)
r = p.add_run("MUSIC TOPPIN  /  直播点歌机")
set_run(r, size=10, bold=True, color=TEAL)

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(0)
p.paragraph_format.space_after = Pt(2)
r = p.add_run("直播点歌机")
set_run(r, size=34, bold=True, color=NAVY)

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(0)
p.paragraph_format.space_after = Pt(10)
r = p.add_run("使用手册")
set_run(r, size=34, bold=True, color=NAVY)

p = doc.add_paragraph()
p.paragraph_format.space_after = Pt(30)
r = p.add_run("让观众点歌，像发一条弹幕一样简单。")
set_run(r, size=14, color=TEAL)

# version pill
t = doc.add_table(rows=1, cols=1)
t.alignment = WD_TABLE_ALIGNMENT.LEFT
no_borders(t)
t.columns[0].width = Cm(7.2)
c = t.cell(0, 0)
c.width = Cm(7.2)
shade(c, "14213D")
cell_margins(c, top=120, bottom=120, left=220, right=220)
p = c.paragraphs[0]
p.paragraph_format.space_after = Pt(0)
r = p.add_run("v" + VERSION + "   ·   " + DATE_DISPLAY)
set_run(r, size=9.5, bold=True, color=WHITE)

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(22)
p.paragraph_format.space_after = Pt(2)
r = p.add_run("适用：OBS / 哔哩哔哩直播姬 / 抖音直播伴侣")
set_run(r, size=9.5, color=GRAY)

p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(0)
r = p.add_run("本手册写给主播和直播间管理员，不需要任何编程基础。")
set_run(r, size=9.5, color=GRAY)

image("design-killfeed.png", 14.2, "Music Toppin 的击杀播报样式（示意）")

# =====================================================================
# WELCOME / QUICK START
# =====================================================================
page_break()
H("欢迎使用", level=1)
rich([("Music Toppin 是一个“把正在播放的音乐，变成直播间画面”的小工具。", True, NAVY)])
para("你可以把它理解成一个安静的音乐助理：它不会抢你的鼠标，也不会改变系统音量；只负责把歌名、歌手、进度和下一首，漂亮地放到直播画面里。")
para("如果观众想点歌，只要在 B 站直播间发一条「点歌 歌名」的弹幕，歌曲就会进入队列，按顺序播放。")
callout("你可以先只做这一件事", [
    [("打开 OBS，在「来源」里加一个浏览器源，粘贴应用自动复制的地址。", False)],
    [("就这么简单。其他功能可以等你有需要时再翻。", False)],
])

H("3 分钟上手", level=2)
steps = [
    ("安装并启动", "双击 MusicToppin-Setup.exe，按提示完成安装。启动后，图标会出现在任务栏右下角的托盘区。"),
    ("把画面放进直播间", "右键托盘图标 →「直播叠加层（OBS 浏览器源）」，地址会自动复制；在 OBS 里添加「浏览器」源并粘贴。"),
    ("发一条弹幕试试", "在直播间发「点歌 起风了」。第一首会自动开播，后面再点的歌会排队。"),
]
for i, (title, desc) in enumerate(steps, 1):
    t = doc.add_table(rows=1, cols=2)
    no_borders(t)
    t.autofit = False
    t.columns[0].width = Cm(1.4)
    t.columns[1].width = Cm(15.2)
    left, right = t.rows[0].cells
    left.width = Cm(1.4); right.width = Cm(15.2)
    cell_margins(left, top=110, bottom=110, left=80, right=80)
    cell_margins(right, top=110, bottom=110, left=120, right=120)
    p = left.paragraphs[0]; p.alignment = WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_after = Pt(0)
    r = p.add_run(str(i)); set_run(r, size=17, bold=True, color=TEAL)
    p = right.paragraphs[0]; p.paragraph_format.space_after = Pt(1)
    r = p.add_run(title); set_run(r, size=10.5, bold=True, color=NAVY)
    q = right.add_paragraph(); q.paragraph_format.space_after = Pt(0); q.paragraph_format.line_spacing = 1.35
    r = q.add_run(desc); set_run(r, size=9.5, color=BODY)
    prevent_row_split(t)
    spacer(6)

callout("第一次启动时", [
    [("Windows 可能弹出 SmartScreen 提示：点「更多信息」→「仍要运行」。这是新软件常见的系统提示。", False)],
    [("应用默认不会开机自启，需要的话可在托盘菜单里打开。", False)],
], fill="FFF7E8", bar="C95A3B", title_color=CORAL)

# =====================================================================
# TOC
# =====================================================================
page_break()
H("目录", level=1)
para("按你当前的需求挑一章看就行，不必从头读到尾。", color=GRAY)
toc_rows = [
    ("01  先认识一下", "它能在直播里帮你做什么，三种上屏方式怎么选"),
    ("02  安装与第一次启动", "下载、安装、托盘图标、第一次向导"),
    ("03  让观众看到画面", "OBS 浏览器源 / 直播姬 / 窗口采集 / 绿幕"),
    ("04  日常操作", "锁定与拖动、13 款播放器样式与配色边界、黑胶封面斜探、位置"),
    ("05  弹幕点歌", "观众怎么点、单曲时长上限、响度均衡、黑名单与点歌历史、点歌数据统计与 AI 报告、送礼/SC 插队、下播 10 套风格与幕布、手机遥控"),
    ("06  默认歌单与视频点歌", "三档轮播（含时间权重随机）/定时换歌单、BV 视频小窗、画质与独立音量"),
    ("07  更新与断点恢复", "检查更新、升级时正在播的歌怎么办"),
    ("08  快捷键与音量", "切歌、上/下一首、13 款样式循环热键、点歌音量与 BV 视频音量"),
    ("09  常见问题", "黑屏、没声音、时长被拒、送礼插队、下播风格/幕布/视频背景、点歌统计与 CSV 导出、输出设备、OW 样式空白"),
    ("10  性能、数据与卸载", "占用多少资源、数据存在哪、怎么卸载"),
]
# simple two-col table
t = doc.add_table(rows=0, cols=2)
no_borders(t)
t.autofit = False
t.columns[0].width = Cm(5.3)
t.columns[1].width = Cm(11.3)
for no, desc in toc_rows:
    cells = t.add_row().cells
    cells[0].width = Cm(5.3); cells[1].width = Cm(11.3)
    cell_margins(cells[0], top=85, bottom=85, left=60, right=80)
    cell_margins(cells[1], top=85, bottom=85, left=80, right=60)
    p = cells[0].paragraphs[0]; p.paragraph_format.space_after = Pt(0)
    r = p.add_run(no); set_run(r, size=10.5, bold=True, color=TEAL)
    p = cells[1].paragraphs[0]; p.paragraph_format.space_after = Pt(0); p.paragraph_format.line_spacing = 1.3
    r = p.add_run(desc); set_run(r, size=9.5, color=BODY)

callout("只想马上上屏？", [[("直接翻到第 3 章「让观众看到画面」，那里有 OBS 的三步设置。", False)]], fill="EEF3F8", bar="14213D", title_color=NAVY)

H("开始之前，你只需要", level=2)
for title, desc in [
    ("一台 Windows 10 / 11 电脑", "普通配置即可；纯显示模式很轻，不打游戏时也不会占资源。"),
    ("OBS、直播姬或直播伴侣", "有一个能上屏的直播软件；OBS 的浏览器源体验最好。"),
    ("一个 B 站直播间（可选）", "想用弹幕点歌就填直播间号；只想显示本机音乐，不填也能用。"),
]:
    rich([(title, True, NAVY), ("：" + desc, False, BODY)])

# =====================================================================
# 01 先认识一下
# =====================================================================
page_break()
H("01  先认识一下", level=1)
H("它是什么", level=2)
para("Music Toppin 会在你的直播画面上显示一张“正在播放”的卡片：歌名、歌手、进度、上一首、下一首。播放器样式共 13 款（编号 0–12）：既有击杀播报、极简、环状毛玻璃、带宠物互动的守望先锋模式和黑胶卡片，也有液态玻璃、灵动岛、电影字幕、杂志侧标、逐字流光歌词、LED 点阵、GameBoy 与 Hi-Fi 荧光管功放屏。")
para("它自己也可以当播放器：观众点的歌、默认歌单、B 站视频，都由它来播放，声音直接进入 OBS。")
H("三种使用方式，选一个就好", level=2)
data_table(
    ["你想怎么用", "适合谁", "主播自己能看到吗"],
    [
        ("直播叠加层（浏览器源）", "OBS 用户；想画面干净、不在自己屏幕上挡视线", "看不到（推荐）"),
        ("窗口采集 / 绿幕", "直播姬、抖音直播伴侣等只能用窗口采集的软件", "能看到，可锁成鼠标穿透"),
        ("守望先锋样式", "想要游戏 HUD 风格、宠物互动和歌词", "只在浏览器源里显示"),
    ],
    widths=[4.2, 8.6, 4.0],
)
callout("别被“守望先锋”这个名字吓到", [
    [("它不是游戏辅助，也不会读取游戏内存。只是把卡片做成类似游戏 HUD 的样式，并加上宠物动画。", False)],
    [("如果你只是想让观众看到歌名，用默认的「击杀播报」或「极简」就够了。", False)],
])

H("你会经常打交道的几个词", level=2)
for term, meaning in [
    ("托盘", "任务栏右下角、时钟旁边的小图标。右键它会出现主菜单；如果没看到，点一下 ^ 展开。"),
    ("浏览器源", "OBS / 直播姬里的一种来源，用来显示网页。叠加层就是通过它上屏的。"),
    ("叠加层", "只出现在直播画面里的那一层，主播桌面默认看不到。"),
    ("点歌队列", "观众点的、还没轮到的歌。最多 20 首，先点先放。"),
]:
    rich([(term, True, NAVY), ("：" + meaning, False, BODY)])

# =====================================================================
# 02 安装与启动
# =====================================================================
page_break()
H("02  安装与第一次启动", level=1)
H("下载与安装", level=2)
numbered("打开 GitHub Releases 页面，下载最新版的 MusicToppin-Setup.exe。（同一 Release 页面还附带图文使用手册 PDF / DOCX 和离线文档包 MusicToppin-Docs 压缩包，内含 README、CHANGELOG 与 docs 使用文档及截图，方便离线查阅。）")
numbered("双击安装包。安装位置可以自己改，默认装在当前用户目录，不需要管理员权限。")
numbered("如果选到 Program Files、Windows 这类系统目录，安装器会拒绝；换一个普通目录即可，比如 D:\\MusicToppin。")
numbered("安装完成后，勾选启动，或者从开始菜单打开 Music Toppin。")
image("installer-crop.png", 10.5, "深色安装界面：可以点「浏览…」换安装位置；安装过程与确认提示也统一深色显示")
callout("关于杀毒软件 / SmartScreen", [
    [("应用没有购买商业签名证书，Windows 可能提示“未知发布者”。点「更多信息」→「仍要运行」即可。", False)],
    [("如果杀毒软件误报，请把安装目录加入信任；应用不会注入游戏，也不需要管理员权限。", False)],
], fill="FFF7E8", bar="C95A3B", title_color=CORAL)

H("第一次启动", level=2)
para("启动后，先看任务栏右下角：会出现一个 Music Toppin 的小图标（v1.12.0 起换装全新 Liquid Glass 玻璃圆环图标，托盘、安装包、卸载器和开始菜单统一使用）。右键它，就是主菜单。")
image("app-icon-new.png", 2.5, "全新应用图标：深色玻璃方砖 + 霓虹圆环")
para("第一次会弹出上屏向导，帮你检查 OBS / 直播姬是否准备好。向导分为「快速上屏 / 弹幕点歌 / 全部功能 / 常见问题」四个标签页；可以跟着点，也可以先关掉，按本手册第 3 章自己设置。日常需要重新打开时，托盘里点「上屏向导…」即可。")
image("wizard.png", 9.5, "第一次启动的向导（深色界面）：可以一键检查上屏环境")
para("点「一键应用推荐配置」后按钮会短暂变成「✓ 已应用推荐配置」、状态文字变绿，确认配置已生效。", color=GRAY)
callout("找不到托盘图标？", [
    [("点任务栏右下角的 ^ 展开隐藏图标，把 Music Toppin 拖到外面固定住。", False)],
    [("也可以按键盘上的 Win 键，搜索 Music Toppin 重新打开。", False)],
])

# =====================================================================
# 03 让观众看到画面
# =====================================================================
page_break()
H("03  让观众看到画面", level=1)
para("下面三种方式选一种即可。第一次用，强烈建议先看 OBS 浏览器源；它最稳、画面最干净。")

H("方式 A：OBS 浏览器源（推荐）", level=2)
numbered("右键托盘图标 →「直播叠加层（OBS 浏览器源）」。应用会自动启动本地服务，并把地址复制到剪贴板。")
numbered("在 OBS 的「来源」面板点 + →「浏览器」。")
numbered("名称随便写，比如 Music Toppin；在 URL 里粘贴刚才复制的地址（通常是 http://127.0.0.1:4681/）。")
numbered("按当前样式设置源宽高：样式 0/1/2（击杀播报/极简/环状）建议 400 × 320；样式 3（守望先锋）必须 1920 × 1080；样式 4（黑胶卡片）建议 440 × 240；样式 5–12 纯卡片建议 480 × 240（开启点歌列表时小源会自动采用紧凑列表与卡片避让），需要同时看清大字号点歌列表或同屏 SC 时建议 1920 × 1080。背景都是透明的，直接叠在画面上。")
numbered("把「显示浮窗」关掉，主播桌面就干净了，观众端照常显示。")
image("overlay.png", 7.2, "OBS 浏览器源里的叠加层（普通样式）")
callout("如果你用的是守望先锋样式", [
    [("它只走浏览器源，而且必须用 1920 × 1080 的源，否则整个画面会被缩得很小。", False)],
    [("对不齐游戏 HUD 时，用托盘「样式 → 守望先锋对位微调」上下移动或放大缩小，改完即生效。", False)],
])
data_table(
    ["样式编号 / 名称", "浏览器源建议宽高", "说明"],
    [
        ("0 击杀播报 / 1 极简 / 2 环状毛玻璃", "400 × 320", "卡片在上部，下方可带歌词；也可按喜好拉大源"),
        ("3 守望先锋模式（仅浏览器源）", "1920 × 1080", "铺满 16:9 画布与游戏 HUD 对位；紧凑源可用 ?ow=compact（900×320）"),
        ("4 黑胶卡片", "440 × 240", "黑胶斜探构图默认尺寸"),
        ("5–12 新样式：只放歌曲卡片", "480 × 240", "卡片居中显示、内置歌词；体积小巧好摆放"),
        ("5–12 新样式：卡片 + SC / 点歌列表", "1920 × 1080", "默认卡片居中、SC 在底部、点歌列表在四角；也可选开启位置同步跟随桌面浮窗（见下方说明）"),
    ],
    widths=[5.0, 3.4, 7.6],
    font=9.0,
)
image("obs-ext-style5-sc-queue.png", 13.8, "样式 5–12 在 1920×1080 源中的同屏示例：歌曲卡片居中、SC 在底部、点歌列表在右上角（画面底色仅为示意，实际浏览器源完全透明）")
callout("5–12 用浏览器源时的注意事项", [
    [("默认布局不变（位置同步默认关闭）：5–12 卡片在源内默认居中显示。如果用 1920×1080 大源只放一张卡片并铺满画布，默认会落在正中央——请优先用 480×240 小源在 OBS 里拖到侧边/角落（或改源位置/裁剪）避开准星；想让它跟随桌面浮窗位置，可手动开启下方「位置同步」。", True)],
    [("5–12 用主地址 /：一般不需要加 ?ow=compact（那是样式 3 的紧凑参数；v1.12.9 起 ?ow=compact 只对样式 3 隐藏点歌列表，样式 5–12 误带该参数也会正常显示点歌列表）。小高度源（≤340px）下遇到 SC 或点歌提示时卡片会自动缩放避让；「?sc=top」会把 SC 放顶部、提示条放底部。", False)],
    [("升级自动刷新：从旧版升级后已添加的 OBS 源会自动刷新一次（当前叠加层页面版本为 v" + str(PAGE_VERSION) + "），源地址与原有参数（含 ?sc、?syncPos 等）均保留。", False)],
], fill="FFF7E8", bar="C95A3B", title_color=CORAL)

H("位置同步：桌面 HUD 跟随拖动到大画布浏览器源（默认关闭，v1.12.7 新增）", level=3)
bullet("默认关闭、老用户零位移：托盘「样式 → 同步桌面浮窗位置到大画布源（守望先锋除外）」是持久化勾选开关，对应注册表 DWORD OverlayHudPosSync（0 关 / 1 开，默认 0）。从 v1.12.6 及更早版本覆盖升级后该键缺失自动视为 0，所有现有浏览器源卡片位置保持原位或居中不变（0 像素位移）。只有主动勾选该开关，或在某个浏览器源地址后显式加 ?syncPos=1，才会开启位置同步。")
bullet("开启后怎么拖动定位：开启后浏览器源卡片跟随桌面浮窗所在工作区的相对位置（桌面位置按比例映射到源内可移动范围，四周留 20px 安全边距）。拖动时请在托盘勾选「显示浮窗」并关闭「锁定浮窗（鼠标穿透）」，解锁后在桌面拖动浮窗，浏览器源约每 80ms 节流平滑跟随、松手立即对齐最终位置。若浮窗隐藏时点了解锁，桌面轻提示会写明「已解锁桌面浮窗，但浮窗当前隐藏」，引导你勾选「显示浮窗」；隐藏期间不会空跑 12 秒自动回锁计时，重新显示浮窗时会重置这 12 秒。")
bullet("自动开启的视口门槛与排除项：全局开关开启时，只有横向大画布源（宽 ≥1024、高 ≥600 且宽大于高，即 1024×600 及以上横向源，如 1280×720、1920×1080）自动跟随；800×600（直播姬/OBS 默认源框尺寸）、640×360、竖屏源和 480×240 / 440×240 / 400×320 小卡片源均不自动开启，保持原有布局。守望先锋样式 3（须锚定游戏大招圆环）永不参与位置同步；下播感谢模式期间或普通卡片不显示（show=false）时也自动停用，退出下播/恢复显示后按最新规则恢复。")
bullet("单源 URL 参数 ?syncPos=0 与 ?syncPos=1（优先级高于全局开关）：地址加 ?syncPos=0 是最高优先级的强制关闭——即便托盘全局开关已开启，带此参数的源也保持原位（适合多源场景只想固定某一个源）。地址加 ?syncPos=1 是单源强制开启——即便全局开关未开也能只让这一个源跟随（要求视口 ≥640×360 才生效，避免小源缩放样式冲突；样式 3 始终拒绝）。不加快捷参数时使用托盘全局开关与上述 1024×600 横向大画布门槛。")
bullet("开启位置同步后的自动避让规则：内置布局计算会把主卡片（样式 0–2 连同可见上一首灰卡与内部提示条的整叠高度）、全局歌词、SC 横幅、四角点歌列表与提示 toast 一起考虑：歌词优先放在卡片堆栈下方，下方不够放上方，空间实在不够时宁可暂时隐藏全局外部歌词也不压卡片；SC 未加 ?sc 参数时自动选不遮卡片和歌词的一侧（顶部或底部），显式 ?sc=top / ?sc=bottom 仍然优先；点歌列表优先用你设置的角，冲突时自动换到无重叠的角，关闭同步或进入下播立即还原你设置的首选角；toast 位置独立避让，不会随 SC 出现/消失上下乱跳。极端小视口若确实隐藏了外部歌词，恢复视口空间后会自动重新显示；样式 5–12 用卡内内置歌词不受影响。")

H("方式 B：直播姬 / 直播伴侣的浏览器源", level=2)
para("如果软件支持浏览器源，做法和 OBS 几乎一样：添加「浏览器」素材，粘贴同一个地址。")
callout("一定要改尺寸", [
    [("直播姬默认的浏览器源是 800 × 600，直接铺满画布会被放大，文字和卡片会糊。", False)],
    [("把源的宽度/高度改成 1920 × 1080，再拖满画布。", False)],
])
para("如果软件只有「窗口采集」，不要用浏览器源，改用下面的方式 C。")

H("方式 C：窗口采集 / 绿幕", level=2)
numbered("让桌面浮窗保持显示。托盘右键 →「显示浮窗」。")
numbered("直播姬/直播伴侣里添加「窗口捕获」，选择窗口 Music Toppin。")
numbered("如果软件不支持透明窗口，勾选托盘里的「绿幕模式」：浮窗会变成绿底卡片。")
numbered("给窗口源加「色度键 / 绿幕抠图」：抠色选 #00FF00；OBS 参考值：相似度 400、平滑 80、键色溢出 100。")
image("hud-green-crop.png", 9.2, "绿幕模式：四周留一圈纯绿，方便抠像")

H("04  日常操作", level=1)
para("界面默认是深色电竞风，也可以在托盘「颜色 → 界面主题」切换为浅色或跟随系统；强调色跟随 HUD 主题色（在托盘「颜色」里改），换主题色后菜单、面板和按钮也会同步变色。确认提示统一为自绘弹窗，常用操作反馈用右下角轻提示条显示——不抢焦点、鼠标可以直接穿透点击，几秒后自动消失。")
H("锁定与拖动", level=2)
para("浮窗默认是锁定的：鼠标会直接穿透，不会挡住你打游戏。想挪位置时，按托盘菜单第一行显示的快捷键解锁。")
para("解锁后卡片会变成红色描边，并显示「编辑中」。这时可以拖动；12 秒没有操作会自动锁回去。")
bullet("解锁 / 回锁：快捷键（实际键位显示在托盘菜单第一行，首选 Alt+Shift+M）")
bullet("改位置：拖动卡片，或托盘「位置」里直接选左上 / 右上 / 屏幕居中")
bullet("颜色：托盘「颜色」可以改主题色（红点 / 正在播放 / 进度条 / 强调竖条）、歌名色、歌手色，也有 5 套预设")
bullet("透明度：托盘「颜色 → 背景透明度」选 40%~100% 预设，或「自定义…」拖动滑块，随时可改")
bullet("界面主题：托盘「颜色 → 界面主题」选「深色（默认）/ 浅色 / 跟随系统」。托盘菜单和已打开的面板会立即换色；「跟随系统」会随 Windows 应用深浅色设置自动切换。如果正有设置/确认对话框开着，先关掉它再切换。")
callout("浮窗不见了？", [
    [("先在托盘点「显示浮窗」；如果还看不到，检查是否开了「离屏采集」或「遮挡模式」，再点一次即可恢复。", False)],
])

H("不想让浮窗挡到自己？", level=2)
para("用托盘里的「离屏采集」或「遮挡模式」：")
data_table(
    ["模式", "效果", "适合"],
    [
        ("离屏采集", "把浮窗移到所有显示器之外；主播看不到，采集软件仍能抓到", "窗口采集，且软件能抓离屏窗口"),
        ("遮挡模式", "把浮窗压到所有窗口后面；切回桌面时可能露出来", "只能抓屏幕内窗口的软件"),
    ],
    widths=[3.0, 9.5, 4.2],
)

# =====================================================================
# 04 日常操作
# =====================================================================
page_break()
H("快捷控制台、直播点歌台与编辑工具条", level=2)
bullet("快捷控制台：左键单击任务栏托盘图标打开（失焦自动关闭；双击托盘图标则直接显示/隐藏桌面浮窗）。可上一首 / 重播 / 下一首、调音量与背景透明度、切换显示浮窗 / 锁定穿透 / OBS 叠加层 / 任务栏歌词 / 绿幕、快选前 5 款样式缩略卡（上方「外观样式 · 当前：…」标签始终显示当前选中的 13 款样式名称，选 5–12 时高亮）与 5 套配色，底部直达直播点歌台、上屏向导或完整托盘菜单。按钮有悬停说明，也支持 Tab 切换焦点、空格或回车确认。")
bullet("直播点歌台：托盘右键 →「直播点歌台…」，或从快捷控制台底部进入。左栏管理当前播放、快速本地点歌测试与待播队列（拖动 / 上移 / 下移 / 置顶 / 移除）；右栏查看直播间状态、实时弹幕并切换点歌 / 切歌权限。本地测试会绕过点歌权限、冷却与每人上限。")
bullet("编辑工具条：解锁浮窗后自动出现在浮窗上方（回锁 / 样式 / 透明度 − + / 居中）；回锁、隐藏浮窗、进入离屏采集或遮挡模式时会自动收起。拖动浮窗靠近屏幕左右边缘、水平中线或上下边缘会自动吸附。")
_ui_shot = doc.add_table(rows=1, cols=2)
no_borders(_ui_shot)
_ui_shot.autofit = False
prevent_row_split(_ui_shot)
# 同步设置 tblGrid 列宽与单元格宽度（否则 Word 按等宽 tblGrid 排导致图片/图注错位）
_ui_shot.columns[0].width = Cm(5.6)
_ui_shot.columns[1].width = Cm(11.4)
for _i, (_img, _cap, _w, _cw) in enumerate([
    ("quick-panel.png", "快捷控制台：常用开关、调音与配色", 4.9, 5.6),
    ("live-console.png", "直播点歌台：当前播放 / 待播队列 / 状态 / 权限 / 实时弹幕", 10.8, 11.4),
]):
    _cell = _ui_shot.cell(0, _i)
    _cell.width = Cm(_cw)
    cell_margins(_cell, top=30, bottom=30, left=40, right=40)
    _p = _cell.paragraphs[0]; _p.alignment = WD_ALIGN_PARAGRAPH.CENTER; _p.paragraph_format.space_after = Pt(2)
    _p.paragraph_format.keep_with_next = True
    _p.add_run().add_picture(os.path.join(SHOTS, _img), width=Cm(_w))
    _q = _cell.add_paragraph(); _q.alignment = WD_ALIGN_PARAGRAPH.CENTER; _q.paragraph_format.space_after = Pt(0)
    _r = _q.add_run(_cap); set_run(_r, size=8.2, color=LIGHT_GRAY)
spacer(8)

H("13 款播放器样式（编号 0–12）", level=2)
para("v1.12.3 起在原有 5 款基础上新增 8 款音乐与复古硬件风样式（5–12），合计 13 款。可在托盘「样式」菜单、切换样式热键或手机遥控中直接选择；重启后桌面浮窗保持你上次选择的样式。")
data_table(
    ["编号 / 名称", "画面与歌词特点", "桌面 / 浏览器源"],
    [
        ("0 击杀播报", "游戏击杀信息风格，可带上一首/更早播放灰卡；浏览器源带歌词", "桌面直接显示；源建议 400×320"),
        ("1 极简", "只有一条干净的歌名/歌手信息，不显示歌词", "桌面直接显示；源建议 400×320"),
        ("2 环状毛玻璃", "圆形玻璃质感，上一首/下一首分列两侧；浏览器源带歌词", "桌面直接显示；源建议 400×320"),
        ("3 守望先锋模式", "底部圆圈 + 左右卡片 + 歌词 + 宠物互动（主题可换）", "仅浏览器源显示（桌面自动隐藏）；源必须 1920×1080"),
        ("4 黑胶卡片", "有封面：封套在前 + 黑胶斜探；无封面：经典黑胶；浏览器源带歌词", "桌面直接显示；源建议 440×240"),
        ("5 液态玻璃封面卡", "封面真液态折射背景 + 压暗 scrim + 色散棱镜高光边框 + 双行歌词进度（亮色封面也清晰）", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("6 灵动岛音浪胶囊", "窄长黑色胶囊 + 圆形封面 + 当前歌词/点歌人 + 彩色律动柱", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("7 极简电影字幕", "顶部胶囊显示歌名·歌手·点歌人，居中大字歌词 + 底部进度", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("8 日系杂志侧标", "竖向装饰线与 NO.xx 期号（已播计数）+ 大歌词与曲目信息", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("9 逐字流光歌词", "封面小卡 + 主歌词按句内进度线性高亮（渐变流光），附下一句", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("10 无框 LED 点阵灯牌", "琥珀色点阵灯牌风、ON AIR 状态、像素方块律动与点阵进度点", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("11 经典 GameBoy LCD", "灰壳 + 黄绿液晶屏 + 像素字体，显示 STAGE 编号、歌名歌词与 Q 队列数", "桌面直接显示；浏览器源纯卡片 480×240"),
        ("12 Hi-Fi 荧光管功放屏", "墨绿荧光屏、青色发光字、频谱电平柱与进度条、REQ/Q 信息", "桌面直接显示；浏览器源纯卡片 480×240"),
    ],
    widths=[3.8, 7.6, 5.0],
    font=8.8,
)
para("快捷键 Ctrl+Alt+S 在 0–12 共 13 款之间按顺序循环（被占用时依次尝试 Ctrl+Shift+S / Alt+Shift+S，以托盘菜单显示为准），也会依次经过样式 3「守望先锋模式」：切到样式 3 时桌面浮窗暂时隐藏、自动开启「直播叠加层」供 OBS 主地址 / 显示；继续切到样式 4 时桌面浮窗恢复显示，叠加层保持开启（不需要时可在托盘「直播叠加层」手动关闭）。每次切换桌面会弹出「样式：…」轻提示。", color=GRAY)
image("styles-5-12-desktop.png", 14.4, "样式 5–12 桌面浮窗实拍：样式 5 已升级为封面液态折射与色散边框，均内置歌词行")
image("hud-liquid-glass-refraction.png", 15.2, "样式 5 液态玻璃封面卡特写（桌面实拍）：左为封面液态折射与色散边框，右为亮封面压暗清晰")
H("样式 5–12 的配色、透明度与歌词边界", level=3)
bullet("内置固定配色：5–12 各款有专门设计的底色与配色，托盘「颜色」里的配色预设、主题色/歌名/歌手颜色与「背景透明度」不会改变这 8 款的卡片底色；「位置」「锁定/鼠标穿透」照常有效。绿幕模式下，5/6/7/10 等有底框的卡片会自动变为不透明底色，不会被绿幕染绿；透明模式下窗口外背景完全透明。")
bullet("桌面歌词随样式显示：5–12 在桌面浮窗显示内置歌词（本应用播放用直链歌词、本地歌曲读同名 .lrc；外部播放器在播且本应用未播放时按歌名+歌手外搜匹配歌词）。句间空档或没有歌词时各款按自身设计回退显示歌名、歌手/点歌人或「♪ 正在播放… / 已暂停（PLAYING / PAUSED）」等状态文案。")
bullet("浏览器源歌词开关：「样式 → 浏览器源显示歌词（极简除外）」只控制浏览器源歌词——对 5–12 同样生效；关闭后浏览器源的 5–12 不再显示歌词句，原歌词位置回退显示歌名/歌手/点歌人或播放状态文案，不会再额外叠一层全局歌词。样式 0/2/4 用全局歌词浮层、样式 3 用右侧歌词卡、样式 1 极简始终不显示。")
bullet("样式 9「逐字流光」与电平柱刷新说明：样式 9 的高亮是按当前句开始到结束时间的句内线性进度推进（非逐字音节时间戳），「逐字」指流光视觉效果；桌面样式 6/10/12 的电平柱随播放位置快照刷新（应用内音频约每 0.5 秒一拍，有步进感），浏览器源里的电平/律动条则是连续 CSS 动画。")
bullet("点歌编号与小细节：样式 8 的 NO.xx 与样式 11 的 STAGE xx 显示本应用本次已播计数（playedCount）；样式 9 无时间轴时显示「正在播放 / 已暂停」，不残留空分隔符。")
bullet("样式 5 液态玻璃封面卡升级（v1.12.7）：浏览器源卡片在封面之上加液态折射透镜（内联 SVG 湍流位移 + blur/saturate 的 backdrop-filter 折射），让专辑封面色块在卡片背景内产生柔和液态折射波纹，外框升级色散棱镜渐变边框（白→浅蓝→粉）与顶部镜面细高光；文字与歌词层级在透镜之上不被扭曲。桌面 GDI+ 采用与目标区域等比裁切（object-fit:cover 语义）的模糊封面缓存与偏移焦散层，圆封面不会横向拉伸成椭圆。")
bullet("亮色封面可读性与封面切换：有封面时深色压暗 scrim 画在模糊封面与弧面柔光之上、文字之下（浏览器在透镜层叠加深色渐变），纯白/亮黄封面下各文字带仍有高对比度；无封面、加载中或坏图（404/非图片）自动回退蓝粉光斑玻璃底。封面缩略图与大折射底图各自按当前目标 nonce 与自身地址独立加载（移除了跨样式共享 nonce 计数，修复切到样式 6/7 等换歌再切回样式 5 时残留旧封面的问题），慢旧图或迟到的失败回调不会覆盖新图，稳态不重复请求封面。绿幕模式下桌面端不画封面背景、保持纯绿外底。")
H("样式 5–12 浏览器源效果（OBS 同源实拍）", level=3)
image("styles-5-12-browser.png", 14.0, "样式 5–12 在浏览器源中的实拍效果（深色底仅为方便看透明卡片，OBS 中背景透明）：桌面与浏览器源同构")

H("黑胶封面斜探（仅黑胶卡片样式）", level=2)
para("v1.12.0 起，黑胶卡片拿到专辑封面时会换成更有唱片质感的构图：方形封面封套正立在前、不旋转；黑胶唱片在后，斜向探出约半张（像刚从封套里抽出来），露出的盘面纹理与高光随播放旋转、暂停停转。歌名、歌手、点歌人、进度与下一首放在独立的信息面板里，不压封面也不压唱片。")
bullet("探出方向：托盘「样式 → 黑胶探出方向（仅黑胶卡片）」可选「自动（按屏幕象限，默认）/ 左上 / 右上 / 左下 / 右下」。桌面「自动」会看浮窗当前在屏幕的左上、右上、左下还是右下区域，让唱片朝屏幕中心一侧探出；贴屏幕四边或四角时也不会被屏幕边缘裁掉。")
bullet("切换不跳动：切换探出方向、或封面从无到有时，桌面浮窗的外框位置和大小保持稳定；「离屏采集」等状态也不受影响。")
bullet("浏览器源设置：黑胶卡片浏览器源默认宽高仍是 440 × 240（不用改 OBS 尺寸）。想让 OBS 里也按固定方向探出，在源地址后加参数 ?vinylDir=tl（左上）、tr（右上）、bl（左下）或 br（右下）；不加参数（或 auto）时浏览器源默认右上探出。")
bullet("封面从哪来：外部播放器走系统 SMTC 封面缩略图；本应用内网易云 / QQ 点歌和默认歌单会用歌曲自带的封面地址。封面在后台下载，不会卡住起播；快速切歌也不会串上一首的封面。")
bullet("没有封面怎么办：正在加载、歌曲无封面或封面下载/解码失败时，会自动回退原来的经典黑胶圆盘布局（和 v1.11.x 一致）；封面恢复后再切回斜探布局。绿幕模式下斜探卡片背景仍是纯 #00FF00，抠像参数不变。")
image("vinyl-cover-peek-4dirs.png", 12.6, "黑胶封面斜探四个方向示意：封面正立在前，唱片从封套斜探而出")

H("主题、歌词与点歌列表", level=2)
bullet("守望先锋样式可以在「样式 → 主题」里换宠物（暹罗猫/腊肠狗/德文猫）和节日装饰。")
bullet("浏览器源歌词：除「极简」外，其他 12 款样式（0/2/3/4 与 5–12）的浏览器源都能显示歌词，可在「样式 → 浏览器源显示歌词（极简除外）」里开关；「样式 → 歌词样式…」调的字号、宽度、圆角与淡入/滚动/逐字动画作用于全局歌词叠层（样式 5–12 使用各自卡片内置的歌词排版，字号/位置随卡片固定设计）。")
bullet("任务栏歌词：托盘「播放控制 → 任务栏歌词」可在主屏/副屏任务栏空白区显示歌名、歌手、当前歌词和进度，支持竖排任务栏；默认关闭，开启后会记住。子菜单可调点击穿透、显示器、位置、宽度和透明度。本应用不播放时也会跟随后台 SMTC 播放器；SMTC 无时间轴的播放器会按检测到的播放时长估算进度同步歌词。")
bullet("点歌列表开关与菜单设置（默认关闭）：托盘「样式 → 浏览器源显示点歌列表」开启，只在浏览器源显示（桌面浮窗不显示）。位置与大小在「样式 → 点歌列表」子菜单设置：位置左上/右上/左下/右下；大小菜单四档「小 80%」「标准 100%」「大 120%」「特大 150%」（底层允许 60%–180%）。有队列时含 ▶ 当前行与待播 1..N（📌/⚡ 保留），末行“… 还有 K 首”的 K 不含 ▶ 当前行；开启后空队列也显示“暂无点歌”与当前/下一首预告及点歌提示。")
bullet("?ow=compact、下播与矮源规则（v1.12.9 热修复）：?ow=compact 只对样式 3「守望先锋模式」隐藏点歌列表，其它样式（含 5–12）带此参数也按开关显示；进入下播自动隐藏，退出恢复。源高 ≤300px 时所有样式（含黑胶 4）用紧凑列表（前 5 行数据，≤160px 极矮源前 3 行，不截半行）；扩展样式 5–12 在源高 ≤300px 或源高 301–360px 且源宽 ≤1000px 窄源（含 ?ow=compact 常见 900×320、640×360）默认 100% 即可自动紧凑并与卡片水平避让（顶 SC 时下移让位），超此区间恢复标准宽、普通样式请自选不压卡片的角。")
bullet("点歌队列：托盘「弹幕点歌 → 点歌队列 → 管理队列…」可拖动行排序，也可上移/下移/置顶/移除。")

callout("不知道选哪个？", [
    [("先保持默认的「击杀播报」；想画面更安静就选「极简」；", False)],
    [("守望先锋样式适合游戏直播，但记得浏览器源要用 1920 × 1080。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)

doc.add_heading("风格速览", level=3)
g = doc.add_table(rows=1, cols=2)
no_borders(g)
g.autofit = False
prevent_row_split(g)
g.columns[0].width = Cm(8.5)
g.columns[1].width = Cm(8.5)
for i, (img, cap) in enumerate([("hud-killfeed-crop.png", "击杀播报：信息清晰"), ("hud-neon-crop.png", "霓虹/毛玻璃：氛围感更强")]):
    cell = g.cell(0, i)
    cell.width = Cm(8.5)
    cell_margins(cell, top=40, bottom=40, left=60, right=60)
    p = cell.paragraphs[0]; p.alignment = WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_after = Pt(2)
    p.paragraph_format.keep_with_next = True
    p.add_run().add_picture(os.path.join(MANUAL_ASSETS, img), width=Cm(7.6))
    q = cell.add_paragraph(); q.alignment = WD_ALIGN_PARAGRAPH.CENTER; q.paragraph_format.space_after = Pt(0)
    r = q.add_run(cap); set_run(r, size=8.5, color=LIGHT_GRAY)
spacer(6)

# =====================================================================
# 05 弹幕点歌
# =====================================================================
page_break()
_h = H("05  弹幕点歌", level=1)
_h.paragraph_format.page_break_before = True
H("观众怎么点", level=2)
para("只认以「点歌」开头的弹幕。下面这些都可以：")
data_table(
    ["观众发什么", "会发生什么"],
    [
        ("点歌 起风了", "自动搜歌并加入队列"),
        ("点歌 网易云 起风了", "只在网易云搜"),
        ("点歌 QQ 起风了", "只在 QQ 音乐搜"),
        ("点歌 BV1xx411c7mD", "点 B 站视频，需要视频点播开启"),
        ("点歌 local 晴天 / 点歌 本地 晴天", "点主播本地曲库里的歌（需先添加音乐文件夹；不支持裸 local）"),
        ("点歌 id:1330348068 / 点歌 wy id:1330348068", "按网易云数字歌曲 ID 精确点歌（带 wy 前缀的 ≥5 位纯数字如「wy 186016」也可；不带平台前缀的纯数字仍按歌名搜索）"),
        ("点歌 qq id:102065756 / 点歌 qq id:0039MnYb0qxYhV / 点歌 mid:0039MnYb0qxYhV", "按 QQ 数字 songid 或 songmid 精确点歌（「songmid:…」「qq 0039MnYb0qxYhV」同样支持）"),
        ("点歌 https://music.163.com/song?id=… / https://y.qq.com/n/ryqq/songDetail/…", "粘贴网易云 / QQ 单曲链接自动识别平台与精确 ID（支持 #/song?id=、手机 m/song?id=、i.y.qq.com/v8/playsong.html?songmid= 等分享链接；多个音乐链接取最先有效的一条）"),
        ("点歌 sp 4cOdK2wGLETKBW3PvgPWqT / 点歌 sp https://open.spotify.com/track/… / 点歌 spotify:track:…", "按 Spotify Track ID、分享链接或 URI 精确点歌（控制 Spotify 客户端播放，需已登录授权、Premium 与活动播放设备）；「点歌 sp 歌名」仍按歌名搜索"),
        ("点歌 晴天 - 周杰伦 / 点歌 Lemon - 米津玄师", "支持「歌名 - 歌手」「歌名 / 歌手」「歌名 by 歌手」「歌手 歌名」写法，歌手感知重排优先原唱并防播翻唱/DJ/伴奏"),
        ("切歌", "单独发「切歌」二字：按切歌模式直切或计票（换歌/跳过/切歌！等不触发）"),
        ("切歌 3", "把待播第 3 首从待播列表移除（删掉不播，不打断当前播放）"),
        ("撤回 2 / 撤回 歌名", "删掉队列里的某一首（按撤回权限，正在播的不能撤）"),
    ],
    widths=[6.0, 10.2],
)
callout("“点歌姬”不会被误判", [
    [("默认只有以「点歌」两个字开头的弹幕才会被处理；聊天里提到“点歌姬”不会触发（自定义口令见下方，同样严格防误触）。", False)],
    [("同一首歌 5 分钟内不重复；同一个人 30 秒内只能点一次；队列最多 20 首；每人最多 3 首（含正在播放，可改）。", False)],
])
para("自动选平台：不写前缀的「点歌 歌名」按登录情况自动选——只登录网易云走网易云；只登录 QQ 音乐（客户端会话成功导入也算）就优先走 QQ 音乐，候选搜索与取流和「qq 歌名」完全一致，只有 QQ 全部候选取不到流才按原规则兜底网易云游客/本地曲库；两个都登录时网易云优先、QQ 兜底；都没登录时用网易云游客曲库。", color=GRAY)
image("queue-list-ext-style.png", 15.0, "浏览器源点歌列表实拍（扩展样式 + 右上角列表；白底仅为透明底查看示意，实际浏览器源全透明）：上方有队列时显示当前曲目与 1..N 待播；下方特写对比有队列与空队列提示两种状态")

bullet("精确 ID 点歌（v1.12.10 增强）：网易云支持「点歌 id:1330348068」「点歌 wy id:1330348068」（带 wy 前缀的 ≥5 位纯数字如「wy 186016」也可按 ID）；QQ 音乐支持数字 songid（「点歌 qq id:102065756」「qq 102065756」）与 songmid（「点歌 mid:0039MnYb0qxYhV」「点歌 songmid:0039MnYb0qxYhV」「qq 0039MnYb0qxYhV」）。不带平台前缀的纯数字（如「点歌 520」「点歌 186016」）仍按歌名关键词搜索，不会误伤普通数字歌名。")
bullet("歌曲链接直接点歌：粘贴网易云或 QQ 音乐单曲分享链接即可（如 https://music.163.com/#/song?id=186016、https://y.music.163.com/m/song?id=…、https://y.qq.com/n/ryqq/songDetail/…、https://i.y.qq.com/v8/playsong.html?songmid=…），自动识别平台并提取精确 ID，带超长分享参数也能处理；同一段文案有多个音乐链接时取最先出现的有效链接。链接里 id=0、非纯数字或重复冲突的 id 会直接拒绝，不会把整条网址当歌名去搜。已写 wy / qq 前缀时须与链接平台一致；「点歌 local …」只查本地曲库，不会被歌曲链接或 id: 覆盖绕过。")
bullet("Spotify 精确点歌：支持「点歌 sp 4cOdK2wGLETKBW3PvgPWqT」「点歌 sp https://open.spotify.com/track/…」「点歌 spotify:track:…」（也支持全角冒号与直接贴 Spotify 链接），按 Track ID、分享链接或 URI 精确控制 Spotify 客户端播放（需先在曲源登录 Spotify 并有 Premium 与活动播放设备）；「点歌 sp 歌名」仍按歌名搜索。")
bullet("歌手感知重排与防错歌规则（v1.12.10 新增）：支持「歌名 - 歌手」「歌名 / 歌手」「歌名 by 歌手」「歌手 歌名」等写法；搜索候选会按歌名与歌手相关度重排——优先原唱并自动压低伴奏、翻唱、DJ 版、Live 等非期望版本，识别歌手括号内别名与 feat. 合唱拆分；歌手名支持简繁自动兼容（如「米津玄师」匹配「米津玄師」）；纯多词歌名（如 Bad Guy、Stand by Me）按整串精确歌名优先，不会误拆成「歌名+歌手」删掉原唱；歌手名含 DJ（如 DJ Okawari、DJ Snake）不会被误当成 DJ 版降权。若显式指定了歌手但当前平台候选完全无该歌手命中，则返回空让自动模式尝试另一平台，绝不凑合播他人同名曲；跨语言艺名（如拼音 Jay Chou 与中文 周杰伦）无字面重叠时也可能无法命中，推荐改用中文/平台原名歌手、或直接贴歌曲 ID / 链接。")
bullet("网易云取流升级与精确失败原因（v1.12.10 新增）：优先使用 PC 客户端 EAPI v1 接口（exhigh → standard），再按旧版接口与 outer 通道兜底；登录 Cookie 统一 os=pc / appver=3.1.22，携带 MUSIC_U 时自动剔除冲突的游客 MUSIC_A，避免登录态被游客令牌遮蔽成 30 秒试听。遇到 -460 风控或网络整体无响应会立即停止后续重试；切歌/停止也会取消在途解析，超过 45 秒未完成会自动跳过本首。放不了时提示会给出真实原因（如「数字专辑需单独购买」「VIP 会员曲目（未开通或已到期）」「仅返回 30 秒试听…」「无该曲目版权、受地区限制或已下架」「触发风控（-460），请稍后重试」「接口请求失败或超时（检查网络/系统代理）」），且 QQ、B 站视频与网易云失败原因互不串台。")
H("自定义点歌口令（仅点歌）", level=2)
para("不想让观众发「点歌」时，可以在托盘「弹幕点歌 → 点歌口令与别名设置…」自定义点歌口令（v1.12.1 新增）；默认留空时与原来的「点歌 / 點歌」完全一致。")
data_table(
    ["设置项", "说明"],
    [
        ("主触发词", "留空 = 默认「点歌 / 點歌」；填写 1–12 个字符后替换默认主触发词（此时原「点歌」不再触发；想同时保留，可把「点歌」再加进额外别名）"),
        ("额外别名", "最多 5 个（每行一个，或用逗号 / 顿号分隔）；与主触发词合并生效，多个口令前缀重叠时按最长口令优先"),
    ],
    widths=[3.2, 13.0],
)
bullet("触发规则：口令后面要接空格、Tab、冒号、逗号等分隔符（或紧贴合法平台前缀 / BV，如「DJqq 晴天」「DJ BV1xx…」）；口令后紧贴中文或英文闲聊不触发——单字别名「点」只在「点 晴天」时生效，「点关注」「点的炸鸡」「DJ小姐姐」都不会误触。")
bullet("下游规则一致：「DJ qq 晴天」强制走 QQ 音乐、「DJ 本地 晴天」查本地曲库、「DJ id:1330348068」按网易数字 ID、「DJ BV…」点 B 站视频；权限、冷却、队列、黑名单与本地兜底都和「点歌」相同。付费留言 SC 点歌也认当前口令（如「DJ 晴天 置顶」），但 SC 仍要求写口令，裸「qq 歌名」不触发。")
bullet("禁用冲突词：平台前缀（wy / qq / 网易云 / QQ音乐 / am / local / 本地 / id / bv 等）、切歌 / 撤回及其同义词（取消 / 删歌 / 删除 / 撤销 / remove / del）、sp / spotify 都不能作为口令，避免误删队列歌或被其他功能截胡；口令内不能含空格、冒号、竖线、逗号、顿号或分号，重复别名也会红字提示。")
bullet("保存与生效：点「保存」后立即生效、重启保留；若写盘失败窗口会红字提示「保存失败」并保留旧设置，不会假报成功。切歌 / 撤回 / 切歌 N 指令本身不受自定义口令影响。")
image("request-command-form.png", 9.2, "点歌口令与别名设置窗口：默认留空不改行为，支持替换主触发词与最多 5 个别名")

H("权限：谁能点、谁能切", level=2)
para("默认设置对大多数直播间够用，不需要一上来就改。")
data_table(
    ["操作", "默认规则", "在哪里改"],
    [
        ("点歌", "粉丝团灯牌或舰长（与切歌设置独立）", "托盘「弹幕权限（点歌 / 切歌）→ 点歌权限」"),
        ("切歌模式", "仅点歌人（默认）：房管/当前歌点歌人可直切，非点歌人拒绝不计票（投票关）", "托盘「弹幕权限（点歌 / 切歌）→ 弹幕切歌」或「弹幕点歌」"),
        ("撤回", "仅本人；房管可以撤全部", "托盘「弹幕点歌 → 弹幕撤回」"),
        ("投票切歌", "随切歌模式自动开关：仅「仅房管」模式开启，默认 5 票通过", "开关随切歌模式；票数在「弹幕权限（点歌 / 切歌）→ 投票切歌 → 通过票数」改"),
    ],
    widths=[2.4, 7.2, 6.4],
)
para("四档切歌模式（与点歌权限分开、可自由组合）：①「仅点歌人」（默认，投票关）房管可切全部，非房管只能直切自己点且已起播的歌，非点歌人发「切歌」拒绝不计票；②「仅房管」（投票开）房管可切全部、点歌人也能直切当前自己点的歌，其他非点歌人发「切歌」计 1 票，满设定票数（默认 5 票，菜单预设 3/5/8/10）就能切当前歌，默认歌单对非房管同样按计票处理、满票切；③「所有人」没有切歌鉴权，人人可直切；④「关闭」弹幕切歌全关（房管也不行）且投票不开。", color=GRAY)
para("切歌弹幕严格只认去掉首尾空格后单独的「切歌」二字：「换歌」「下一首」「跳过」「切歌吧」「切歌！」都不触发也不计票。投票在同一播放周期内按人去重（1 人 1 票），换歌/手动重播/改模式清零；票满切当前时若待播队列非空会接着播待播第 1 首点歌，队列空了再接默认歌单下一首。", color=GRAY)

H("队列、上限与离开跳过", level=2)
para("第一首点歌会自动开播，后面按顺序播放。放不了的歌会提示并跳过，不会把队列卡住。")
bullet("桌面浮窗和浏览器源都会显示「下一首」；队列空了会自动收起。")
bullet("托盘「点歌队列」可以看前 10 首、下一首、清空队列；「管理队列…」可拖动排序。")
bullet("每人点歌上限：默认每人最多 3 首（含正在播放），「弹幕点歌 → 每人点歌上限」可选 1/2/3/5/10/不限或自定义 0–50；付费留言 SC 点歌不受每人上限限制。")
bullet("点歌人不在直播间跳过：默认开启、默认 30 分钟无进场/弹幕/礼物/上舰/SC 互动视为离开（「弹幕点歌 → 点歌人不在直播间」预设 10/15/30/60/90 分钟，自定义 3–120 分钟，也可关闭）。")
bullet("离开跳过只在起播前最后判一次（在播歌曲不中途掐）；起播前发弹幕/送礼或重新进房回来的不会跳。未观测/未连接/未开播不跳；但安静听歌超 30 分钟不说话的观众也可能被误跳（B 站不推离场），介意可关或调大时长。")
bullet("「切歌 N」= 移除待播第 N 首（编号 1..N 对应列表待播行、不含 ▶ 当前行），删掉不播、不打断当前正在播的歌；想切当前歌请单独发「切歌」。房管可移任意 N，点歌用户只能移自己点的第 N 首（不能移别人的、不计票），「关闭」模式下禁用，有 3 秒防刷。原「撤回」指令按撤回权限独立使用。")
bullet("观众在列表里看不到第 9 首之后的详细行，但「切歌 N」对整个待播队列有效（例如「切歌 15」在待播 ≥15 首时可移除第 15 首，且与当前是否在播放无关）。")
para("队列管理、直播点歌台、黑名单和本地曲库里的列表都使用跟随深浅主题的自绘滚动条（不再有深色界面里的白色原生滚动条轨道），选中行高亮与主题色竖条保留；窗口拉到最小时各列也会自动收口，不裁「置顶」列、底部不露白色横条。", color=GRAY)
image("queue-dark-scrollbar.png", 10.6, "队列管理窗口：深色自绘滚动条与主题色选中行")

H("单曲时长上限：超长整首不播（v1.12.3 新增）", level=2)
para("遇到观众点几十分钟的串烧、整段直播回放或超长整活视频，可以用「单曲时长上限」拦下来。入口在托盘右键 →「弹幕点歌 → 单曲时长上限」。")
callout("先看清产品口径：整首不播，不是到时切断", [
    [("超过 N 分钟的点歌整首不播、自动跳下一条：不是「每首歌播到第 N 分钟就掐断」。比如上限设为 8 分钟，8:00 及以内正常播，8:01 直接整首跳过。", True)],
    [("正在播放的歌曲不追溯：调低上限或刚开启上限时，已经在播的这首歌不会中途被掐；待播队列里已排着的歌在轮到起播前终检时才判断。", False)],
    [("默认关闭（不限制）：上限 0 = 不限制；预设 5 / 6 / 8 / 10 / 15 分钟；「自定义上限（0=不限，1–120 分钟）…」支持 0 或 1–120 的整数（弹窗支持 DPI 缩放，输错会在弹窗内红字提示完整原因）。父菜单会实时显示当前值（单曲时长上限：不限制 / N 分钟）。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)
data_table(
    ["点歌来源", "默认是否受限", "说明"],
    [
        ("普通观众弹幕点歌（含普通点歌 local）", "受限（上限 > 0 时）", "观众发「点歌 local 歌名」是点本地曲库的普通点歌，不属于本地测试豁免，本地歌曲同样按文件头时长检查"),
        ("精确 ID / BV 视频点歌 / 确定性本地匹配", "受限（预览阶段即可提前移出）", "网易云 id:、QQ 音乐 id:/mid:/歌曲链接（反查单曲详情元信息）、BV（只查 /view 元信息、不拉流）及显式 local、纯本地或本地优先模式命中本地的项，预览时长超限即在排队时提前跳过"),
        ("普通在线关键词（如「点歌 起风了」）", "受限（起播前终检拦截）", "预览只查候选 1，而正式解析在无版权时会自动试候选 2/3；为避免误杀较短的可播候选，普通关键词统一在轮到起播前按最终选定曲目的真实时长终检——绝不漏出声，只是轮到前暂时在待播列表里"),
        ("付费留言 SC 点歌", "默认豁免（可用子菜单开关改为受限）", "勾选「付费留言（SC）也受时长上限限制」后生效；SC 因超时被拒时会同时清掉画面上的 SC 置顶/点歌横幅"),
        ("本地测试点歌 / 手机遥控代点 / 主播手动 BV", "默认豁免（可用子菜单开关改为受限）", "勾选「本地测试/遥控/手动 BV 也受时长上限限制」后生效。手动 BV（含托盘「点歌测试（播放 BV）…」与 --play-bv）超限时会被拒绝，且队列/默认歌单会自动续播不空场"),
        ("默认歌单（多歌单轮播）", "永远豁免", "默认歌单不经过观众点歌队列，永远不受单曲时长上限约束"),
        ("「上一首 / 下一首」历史回退", "按条目来源口径过滤", "回退到超限历史项时会自动跳过这些不可用记录（合并弹一次提示，不中断当前播放），找允许播放的历史继续播；全部剩余历史都超限时会清掉这些不可用记录并按原有逻辑重播当前或外部切歌"),
        ("点歌热更新升级瞬间正在播的歌", "首次续播保护性豁免一次", "点「立即更新」前正在播的歌恢复后优先从原进度续播，不被时长上限打断；续播起播后豁免立即失效，之后重播/历史回退恢复正常规则"),
    ],
    widths=[4.4, 3.4, 8.6],
    font=8.8,
)
bullet("拒绝提示在哪看：直播画面叠加层会弹出观众可见的提示（全 13 款样式都能显示，持续约 4.5 秒并自动避让 SC 和卡片），同时更新「最近点歌结果」与日志。文案把原因放在最前面并截断过长标题，例如「超过单曲时长上限 8 分钟（本曲 12:34，整首不播，自动下一首）：「…」」，时长向上取整，不会出现「8:00 超过 8 分钟」的歧义。")
bullet("被拒后不锁冷却、不留黑历史：因时长上限被拒的歌不计黑名单、不计入已播历史、不参与投票，也不会触发默认歌单失败暂停；本次入队占用的用户冷却、同曲 5 分钟冷却和每人名额会立即释放（不会误清后续新点歌的冷却），观众被拒后可以马上换点另一首。")
bullet("本地歌曲时长怎么来：只读取文件头解析 WAV/RF64（含 ds64）、FLAC、M4A 与 MP3（支持 Xing/VBRI VBR 与 CBR 帧头）的真实时长并按文件大小/修改时间缓存，不整首解码、不修改原文件；文件损坏或实在读不到时长（≤0）时不拦截，交给正常播放流程。开启响度均衡时本地歌由播放器本机直读流（支持 Range 拖动），不额外走二次 HTTP 代理。")
bullet("手机代点的异步提示边界：默认手机代点豁免时长上限；若你主动打开了「本地测试/遥控/手动 BV」开关，手机代点的超长歌仍可能先显示「已提交/已入队」随后在起播前被跳过，跳过原因显示在电脑轻提示、最近点歌结果和直播画面提示里。")

H("点歌黑名单与严格防重", level=2)
para("遇到观众反复点整活歌、土味 DJ 或指定恶搞歌手的歌，可以用黑名单拦下来。入口在托盘「弹幕点歌 → 点歌黑名单」：")
data_table(
    ["菜单项", "作用与默认值"],
    [
        ("管理黑名单…", "打开黑名单管理窗：添加 / 删除选中 / 导入… / 导出… / 清理待播队列 / 清空全部"),
        ("把当前这首歌加入黑名单", "快捷拉黑正在播的歌（有精确歌曲 ID 时按 ID 拉黑，否则按歌名确认后拉黑）；不会切断当前播放"),
        ("启用点歌黑名单", "总开关，默认开启；临时想恢复某首歌可关闭或删除对应规则"),
        ("黑名单对付费留言（SC）生效", "默认开启：老板发 SC 点黑名单歌同样拒收，并清掉画面上的置顶横幅"),
        ("黑名单对本地测试点歌生效", "默认关闭（本地测试豁免，方便主播试歌）；想测试规则是否生效可打开"),
        ("黑名单拦截时在画面上提示观众", "默认开启：普通弹幕拦截提示有 3 秒节流防刷屏；SC 被拒提示不受节流限制"),
        ("严格防止重复点同一首歌（跨关键词查重）", "默认关闭（保持原有 5 分钟冷却规则）；开启后见下方说明"),
    ],
    widths=[6.2, 10.0],
)
H("三种黑名单规则怎么写", level=3)
data_table(
    ["规则类型", "填写示例", "说明"],
    [
        ("歌名关键字", "土味DJ串烧", "歌名包含该关键字即命中；平台下拉框可选「全部平台 / 网易云 / QQ音乐 / B站」"),
        ("歌手关键字", "某恶搞歌手", "按真实歌手名匹配；因为入队时不知道歌手，会在查出真实歌手后、起播前拦下"),
        ("精确歌曲 ID", "1330348068 / 0039MnYb0qxYhV / BV1xx411c7mD", "支持网易云数字 ID、QQ songmid、B 站 BV；粘贴歌曲链接或写 id:1330348068 会自动识别类型与平台"),
    ],
    widths=[3.0, 5.2, 8.0],
)
bullet("ID 大小写要原样：QQ songmid 和 B 站 BV 区分大小写，保存、导入导出都保留原始大小写，不会自动转全大写。只写纯数字（如 点歌 1330348068）默认当歌名搜索，不会误伤普通数字歌名。")
bullet("两道防线、绝不放出声：第一道在观众发弹幕入队前按文本/ID 预检；第二道在真正起播前按解析出的真实歌名、歌手和平台歌曲 ID 再核对一次，命中就直接跳过播下一首，不会漏出声。普通关键词点歌即使预览候选歌手命中黑名单，也不会提前把队列项删掉（避免「候选 1 是拉黑歌手但无版权、候选 2 才是正常可播歌手」时误删好歌），统一交给起播前终检。精确 ID 点歌（网易云数字 ID、QQ 数字 songid/songmid 或歌曲链接）在预览反查出真实歌名与精确 ID 后也会提前做一次黑名单与时长预检，轮到时起播前再终检一次，绝不漏出声。")
bullet("不会被误拦的情况：拉黑当前这首歌不会自动切歌（想切请另外发「切歌」或托盘下一首）；软件升级热更新时自动恢复的队列豁免黑名单；主播手动点 BV、默认歌单轮播和「上一首」历史重播不走黑名单拦截；也不向 B 站弹幕区发送任何文字。")
bullet("导入导出与清理：支持导入 txt（UTF-8 或 GBK 编码，自动合并去重，兼容「歌名关键字|全部平台|xxx」等中文标签格式）和导出 UTF-8 txt（中文不乱码）。「清理待播队列」一键把当前待播列表里命中黑名单的歌移出去并弹轻提示；「清空全部」有确认框且默认焦点在取消。规则保存在 %LOCALAPPDATA%\\MusicToppin\\blacklist.txt。若提示「保存到 blacklist.txt 失败」，规则在本次运行仍然生效，但重启后会恢复原名单，请检查磁盘/权限后重试。")
bullet("严格防止重复点同一首歌（跨关键词查重）：开启后，只要当前正在播或待播队列里已有同一首歌（比如先有人点「起风了」，后面再发「wy 起风了」「qq 起风了」，或预览已查出歌曲 ID 后再点 id: 同 ID，或「歌手 歌名」换个顺序写），即使已经过了 5 分钟冷却也会拒绝。歌名相近但不是同一首（如已有《晴天》再点《晴天娃娃》）不会误伤。")
image("blacklist-form.png", 11.4, "点歌黑名单管理窗口：规则列表、适用平台与批量导入导出")

H("点歌历史追溯与一键拉黑（v1.12.4 新增）", level=2)
para("想查清刚才那首整活歌是谁点的、或者把某首歌一键拉黑／放出黑名单，可以打开点歌历史追溯窗：托盘「弹幕点歌 → 点歌历史追溯（快捷拉黑）…」，或从黑名单子菜单「从点歌历史拉黑 / 移出…」进入。")
numbered("观众发弹幕点歌、SC 点歌、手机遥控代点或主播手动点播 BV，只要**成功入队**就会自动记入历史（最多保留最新 300 条，重启后仍在）。")
numbered("成功解析后会回填真实歌名、歌手、平台和精确 ID / BV 号；因无版权、时长上限、点歌人离开等原因**入队后没播成或被跳过**的记录也会保留，方便追溯后拉黑。未命中点歌口令的聊天和默认歌单不记录。")
numbered("在顶部搜索框可按歌名 / 歌手 / BV 号 / 歌曲 ID / 点歌人筛选（空格分隔多个关键词），勾选「仅看已拉黑」只看命中黑名单的记录；双击或右键某条记录可快速在「拉进黑名单 / 移出黑名单」之间切换。")
numbered("「拉进黑名单」优先按精确歌曲 ID 生成规则（B 站 BV、网易云数字 ID、QQ 音乐 songmid 保持原大小写），没有精确 ID 时退回按歌名关键字；不会切断当前正在播放的歌。")
numbered("「移出黑名单」会移除与所选曲目匹配的规则；如果涉及歌名子串或歌手等**范围较宽的规则**，会先弹出清单二次确认（默认取消），确认后才删除。从「黑名单管理…」手动加删规则也会同步刷新本窗口。")
callout("数据与边界", [
    [("历史保存在 %LOCALAPPDATA%\\MusicToppin\\request-history.tsv（UTF-8 纯文本，原子覆盖写入，损坏行自动忽略且不会清空已有内存记录）；清空历史有确认框（默认取消），不会影响已有黑名单规则。", False)],
    [("历史只作为追溯与拉黑入口，不会自动播放或重新排队；拉黑后待播队列里的同名单会在起播前终检被跳过（也可在黑名单管理窗点「清理待播队列」立即移出）。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)
image("request-history-form.png", 13.4, "点歌历史追溯窗口：按关键词筛选、区分平台/ID 与黑名单状态，一键拉进或移出黑名单")

H("点歌数据统计与 AI 年度报告（v1.12.6 新增）", level=2)
para("想把直播间的点歌复盘成一份有故事感的年度/阶段报告，可以直接在电脑端看统计看板，一键复制提示词给任意 AI 生成「网易云 / Spotify 风」点歌报告，或导出 Markdown 报告与逐条 CSV 明细。统计基于独立长期日志，不再受 300 条滚动点歌历史的容量限制。")
numbered("两个入口互相打开、各自单例：托盘右键「弹幕点歌 → 点歌数据统计与 AI 报告…」直接打开；或在「弹幕点歌 → 点歌历史追溯（快捷拉黑）…」窗口底部点「统计 / AI 报告…」打开。统计窗底部「点歌历史…」按钮可反向打开点歌历史窗；重复点击或互开只会唤醒已有窗口（并自动刷新数据），不会同时开出多个相同窗口。")
numbered("时间范围与主播/房间名：顶部「时间范围」下拉有 5 档——今日 / 近 7 天 / 近 30 天 / 本年度（默认选中）/ 全部记录。按本机本地时间日期筛选：今日只算本地当天；近 7 天含今天及之前共 7 个自然日（不含再往前第 7 天以及明天等未来日期）；近 30 天含今天及之前 29 天；本年度含本地当年 1 月 1 日至今天（排除明年/今年未来日期与往年）；全部记录不做日期上下界过滤。切换下拉自动刷新。「主播/房间名（可选）」只决定 AI 提示词里怎么称呼直播间（如「星光音乐台」），不改变统计数值，输入时即时更新提示词；「刷新」按钮重新读取最新记录。")
numbered("KPI 与三个视图 Tab：顶部 4 张 KPI 卡依次显示「总点歌 / 直播场次」「去重曲目 / 歌手」「活跃观众（UID/昵称去重）」「最热时段 / BV 视频」。下方三个 Tab 按钮名称固定为：「年度榜单」（默认，内容随所选时间范围变化：热门歌曲/BV 解析标题 Top 10、热门歌手/UP主 Top 10、头号点歌观众 Top 10、平台分布与 BV/场次概况四块卡片）、「AI 年度报告提示词」（完整提示词全文）、「纯文本摘要」（适合发群或留档的摘要）。切换 Tab 直接切显隐，无新增后台定时器。")
numbered("底部按钮与导出文件：底栏依次为「一键复制 AI 提示词」「复制摘要」「导出报告 (.md)…」「导出明细 (.csv)…」「点歌历史…」和右侧「关闭」。导出 Markdown 默认文件名形如 music-toppin-annual-stats-20261226.md（UTF-8 无 BOM，内含统计摘要代码块与完整 AI 提示词两节）；导出 CSV 默认文件名形如 music-toppin-requests-20261226.csv（写盘使用 UTF-8 带 BOM 方便 Excel 直接打开中文），导出的是当前时间范围筛选出的逐条明细（列与公式防护见下表）。")
numbered("剪贴板锁定与导出异常处理：复制采用 Win32 快速重试（最多 5 次短重试，总阻塞控制在约 120–150ms 内），当剪贴板被其他程序独占锁定时不卡死窗口、不抛未处理异常，状态栏红字提示「复制失败：剪贴板正被其他程序占用，请稍后重试」；对方释放剪贴板后再点一次立即成功（状态栏绿字以 ✓ 开头）。导出文件被独占锁定或目录无写权限时弹友好警告提示框，不覆盖破坏已有文件、不泄露异常堆栈。")

para("统计口径、隐私边界与存储安全（默认值与验收口径）：", color=BODY)
data_table(
    ["项目", "明确口径与边界"],
    [
        ("成功起播记录口径", "长期统计日志只在成功起播时记录：点歌队列曲目在应用播放器 PlayAsync 成功（且播放代次未被更新切歌取代）后计入；视频跟随模式下在 StartVideoPlayback 起播后计入；主播手动点播 BV 也在起播成功后计入一次。起播抛异常进入失败处理（提示播放失败并跳下一条）时不计入。队列曲目被切走/失败移除后若再次起播会按实际成功起播次数累计；「重播当前」与历史回退/前进重播不重复计入；托盘「本地测试」测试点歌完全不写入统计。主播手动 BV 的「300 条点歌历史」仍在请求时照旧记录（历史追溯语义不变）。"),
        ("为什么与点歌历史条数不同", "点歌历史（request-history.tsv）是入队成功即记（含未播成、被时长/黑名单拒绝后移除或离开跳过的条目），最多 300 条滚动，用于追溯与一键拉黑；点歌数据统计（request-stats-log.tsv）是成功起播即记，最多 50,000 条长期保存并记录解析后真实歌名/歌手、BV 号、B 站 UID、直播场次与开播时间。两者用途不同，条数不一致属于正常设计。"),
        ("首启种子导入与防覆盖红线", "长期统计文件在磁盘上本来就不存在（读取明确返回「文件不存在」）且 300 条历史非空时，首次启动自动导入历史中有真实歌手、且非 BV 占位/原始查询词的记录作为起步种子（按时间正序插入，单次锁内原子判空与导入，多线程并发也不会重复导入；种子无 UID、无场次信息，属历史导入性质）。若文件已存在但为 0 字节、仅表头无数据、全是无效行、出现大面积结构损坏（无效行达到 10 行及以上）、读取遇独占锁或 IO 异常，读取统一返回「保留内存数据」状态：不清空内存、绝不触发种子导入、绝不回写覆盖磁盘原文件，启动也不抛异常阻断托盘运行。少量零散坏行（少于 10 行且仍有有效行）跳过坏行读取有效行。"),
        ("文件位置、容量与原子落盘", "路径为 %LOCALAPPDATA%\\MusicToppin\\request-stats-log.tsv（UTF-8 无 BOM 的 11 列 TSV，首行 # 注释）。最多保留最新 50,000 条，超出时丢弃最旧记录并在界面、摘要与提示词写明「长期统计日志已达 50,000 条容量上限，更早记录已滚动丢弃」。保存先写同目录随机名 .tmp 再原子替换目标文件，不使用非原子覆盖复制；内容与磁盘完全相同则跳过物理覆写。每首成功起播在内存入库后由一次性后台任务延迟约 1.5 秒合并多首统一落盘（无新增常驻 Timer、不占 UI 线程同步写大文件），正常退出软件时再同步保存一次兜底。外部独占锁定目标时当次保存返回失败并清理 .tmp，旧文件字节保持不变。"),
        ("编码与字段规范化", "读取只按 BOM 识别 UTF-8 BOM / UTF-16 LE / UTF-16 BE；无 BOM 一律按 UTF-8 解码（绝不回退 GBK 导致中文全部变乱码；个别非法字节以 Unicode 替换符处理以保住无关中文标题与歌手）。字段在入库时把制表符与换行符统一规范为空格并去首尾空白，保证内存记录与落盘再读回完全一致。写盘仅对反斜杠和未配对 UTF-16 代理做可逆转义（\\ 与 \\uXXXX），读盘精确还原（含孤立代理、内嵌 NUL 与 U+2028 等 Unicode 分隔符均能无损往返）。直接调用反序列化文本时若首字符带 BOM 会先剥离。仓库对外返回的记录与快照均为深拷贝，外部修改返回对象不会绕过锁篡改仓库内部数据。"),
        ("UID 合并与观众口径", "具备正 B 站 UID 的记录按 UID 合并为同一人：改名自动合并并采用时间最新的非空昵称（后续空昵称记录不会顶掉已知昵称），同一 UID 多条记录计数累加。无 UID 的非代理记录按昵称归并计入活跃人数（同名或改名可能有误差）。主播手动点播（标签「手动点播」且 UID=0）计入总点歌与手动次数，但不计入活跃观众与观众榜；「手机遥控 / 房管遥控」代点计入总点歌次数，但不进入观众人数与观众榜；「本地测试」不计入统计。观众人数归并值（KPI「活跃观众（UID/昵称去重）」）统计 UID 桶与非代理昵称桶总数；观众榜只展示按 UID 锚定合并的观众（避免旧昵称未锚定记录把同一人拆成两行挤进榜，或把遥控标签当成 B 站观众）。摘要与 AI 提示词如实写明已锚定 UID 记录条数/占比与昵称估算误差边界，不在未全锚定时宣称全量按 UID 去重。"),
        ("本地 UID 展示与外发脱敏", "本地界面观众榜与本地「纯文本摘要」（含复制摘要、导出 Markdown 中的摘要块）保留 UID: xxx 副标题，方便主播核对是谁。发给外部 AI 的「AI 年度报告提示词」观众榜只写昵称、不拼完整 UID: xxx，规则文案与榜单内容保持一致（写明致谢称呼昵称即可），减少观众账号标识外发暴露。CSV 明细导出到主播自选本机路径，包含点歌 B 站 UID 列（正整数原样输出，无 UID 留空），是否上传给第三方由主播自行决定。"),
        ("重叠计数、场均与峰值口径", "BV 视频次数（VideoCount，所有视频点播）与主播手动点播发起次数（ManualCount，含手动点播的 BV）是重叠口径：手动点播一个 BV 会同时计入两项，摘要括号明确写「两项口径可重叠，非互斥相加」。各 Top 榜百分比的分母统一为当前范围总点歌次数（TotalRequests）。场均点歌 = 有非空场次标识的记录条数 ÷ 有记录的场次数（无场次记录不进分子，数学上保证场均不超过最热闹场次次数），摘要与提示词注明按有场次记录计算及未计入的无场次条数。场次开始时间优先取同场次所有非空开播时间换算本地时间的最小值（全无才用首条请求时间）。峰值小时/月份按桶计数最大取值，并列时固定取较小小时/月份，结果不受输入顺序影响。"),
        ("曲目/视频聚合与榜单上限", "去重曲目按规范化（去首尾空白、忽略大小写）的「歌名 + 歌手」跨平台合并计数（同一首歌在 QQ 音乐与网易云各被点一次合并为 1 首；同名同歌手不同 TrackId 的版本也合并——摘要与提示词已注明同名同歌手合并）。热门 B 站视频榜按 BV/TrackId 区分，后续解析出的真实标题会替换先前未解析的 BV 占位标题。热门歌曲、热门歌手、热门视频、头号观众各取 Top 10；平台分布最多列出前 15 个平台，超出合并截断防爆表。"),
        ("直播场次判定与生命周期", "场次 ID 形如「房间号:开播Unix秒」（保持两段数字冒号格式；同一秒内快速下播重开通过单调秒戳顺延保证 ID 不重复，跨午夜已开播时长按真实秒数累计、小时数累加如 26:30:00 不归零）。只在弹幕已连接且直播状态为「直播中」（LiveStatus=1）时建立/沿用场次；同一房间持续直播中（含 WS 断线重连但 LiveStatus 仍为 1）保持同一场次 ID 与开播时间；检测到未开播（LiveStatus=0）、轮播（LiveStatus=2）、LiveEnded 下播事件、手动断开直播或退出下播状态更新为非 1 时立即清空当前场次，下一场重新生成，不把两场直播并成一场。无场次记录不虚构场次。"),
        ("滚动历史兜底与容量文案", "正常统计窗使用长期日志按年度/范围统计；若通过旧兼容构造仅使用 300 条滚动点歌历史作为数据源（UsedRollingHistoryFallback=true），摘要与提示词都会明确披露「数据来自最近 300 条滚动点歌历史（上限 300 条），仅覆盖近期窗口而非完整年度」（满 300 条时提示已达滚动窗口 300 条上限），绝不会把 300 条历史上限误写成 50,000 条长期日志上限。"),
        ("AI 提示词防注入与长度上限", "所有写入提示词的不可信字段统一经单行清洗：回车换行/制表符/垂直制表/换页/U+0085/U+2028/U+2029 与控制字符全部归一为单个空格并折叠连续空白，剔除非法孤立代理，中和连续等号分隔线（如 ==========）、反引号代码围栏、【】伪章节括号（转为 [ ]）以及行内伪造列表编号（如换行后注入的「2. 伪造观众」），并按字段长度上限截断加省略号（房间名 ≤64 字、观众昵称 ≤64、歌名 ≤120、副标题/歌手与 BV 组合 ≤160、封面范围名 ≤20），截断在合法字符边界不拆 emoji 代理对。平台分布只取前 15 项。实测 10 首 × 10 万字符歌名生成的提示词总长仍小于 65,536 字符，50 万字房间名提示词小于 32,768 字符，歌名/昵称/房间名里的换行伪造指令不会变成独立行。"),
        ("提示词章节与封面命名", "提示词要求 AI 扮演温暖幽默的直播间音乐年度报告策划编辑，严格基于真实数据不编造歌名/UID/数字，并输出封面 Slogan 与人格标签、核心数据卡片、金曲与歌手榜、B 站 BV 视频彩蛋、头号点歌王致敬、直播时间与听歌节奏、平台偏好分析和 150 字内可发动态文案共 8 个章节。第一章标题随时间范围命名：「今日」显示【今日封面】、「近 7 天」显示【近 7 天封面】、「本年度」显示【2026 年度封面】等，不再在非年度范围硬写【年度封面】。"),
        ("CSV 格式与防公式注入", "导出 CSV 列固定 11 列：点歌时间、直播场次、开播时间、已开播时长（HH:mm:ss 小时累加，未知留空）、类型、平台、曲目ID/BV号、标题/歌曲名(解析后)、歌手/UP主、点歌用户、点歌B站UID。返回内容首字符为「点」，不内嵌 BOM；写文件由按钮统一写 UTF-8 BOM（EF BB BF），避免双 BOM 或表头乱码。文本单元格首字符（或跳过前导空格/TAB 后首字符）为 =、+、@，或以 TAB/CR 开头，以及 - 后紧跟数字/括号且含算术运算符的表达式（如 -2+3）时，先在内容前加英文单引号 ' 再做 RFC-4180 双引号转义，防止 Excel/WPS 把 =HYPERLINK 或 =1+1 当公式执行；纯负数 ID（-123）与短横文本（- 夜曲）不加前缀保留原文，含逗号/双引号/换行的字段按 RFC-4180 用双引号完整包裹。"),
    ],
    widths=[3.5, 12.9],
    font=8.3,
)
image("request-stats-form.png", 14.8, "「点歌数据统计与 AI 报告」窗口：时间范围与主播名输入、4 项 KPI、榜单/提示词/摘要三 Tab 与一键复制/导出按钮")

H("本地音乐曲库：点本地歌与在线无版权兜底", level=2)
para("遇到在线没版权、要会员、试听只有十几秒，或者你自己硬盘里就存了无损 Live 版，可以让应用直接播你电脑里的音乐文件。")
numbered("打开托盘「弹幕点歌 → 本地音乐曲库 → 本地曲库管理…」，点「添加文件夹…」选择存放音乐的文件夹（可添加多个目录；默认勾选「包含子文件夹」，会自动跳过目录联接防止循环）。")
numbered("点「立即重新扫描」（或在托盘菜单点「重新扫描本地曲库」）建立索引。扫描在后台进行，可点「取消扫描」，取消时保留上一份完整索引；右侧「本地搜索」框可先自己搜一下确认能搜到。")
numbered("观众发「点歌 local 歌名」或「点歌 本地 歌名」即可点本地歌，也支持「点歌 local：歌名」「点歌 LOCAL:歌名」写法。")
callout("格式与防误触要点", [
    [("支持格式：MP3 / FLAC / WAV / M4A。不支持 APE / WMA，也不做转码。", True)],
    [("必须带「点歌」二字：只发 local 晴天 不会被当成点歌（防止英文聊天里提到 local 被误触）。", False)],
    [("不动原文件、不提前加载 WebView2：应用只读取标签/文件名建立索引，不修改、不删除、不长期锁死你的音频文件；只扫描曲库不会启动 WebView2。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)
H("三档模式怎么选", level=3)
data_table(
    ["菜单单选项", "行为"],
    [
        ("模式：在线优先，失败本地兜底（默认）", "普通点歌先搜在线曲库；遇到无版权、只有试听、未登录拿不到流或搜索/取流失败时，自动在本地曲库找匹配兜底播放"),
        ("模式：优先本地，找不到再走在线", "普通点歌先查本地曲库，找到高置信匹配直接播本地；本地没有再走在线"),
        ("模式：仅用本地曲库（忽略平台偏好）", "所有普通点歌只在本地曲库找，找不到就提示未找到，不联网搜歌"),
    ],
    widths=[6.4, 9.8],
)
bullet("显式指定平台的处理：观众明确写「wy 歌名 / 点歌 wy 歌名」或「qq 歌名 / 点歌 qq 歌名」时，默认尊重指定平台、不跨到本地；如果你希望指定平台失败也兜底本地，勾选「指定平台（wy/qq）失败时也用本地兜底」。「点歌 local」无论哪档模式都直接查本地。")
bullet("宁缺毋滥的匹配规则：不会把《晴天》错配成《晴天娃娃》，也不会把歌手对不上的同名歌乱配；观众没有明确要伴奏时，绝不会拿《晴天 (伴奏)》这类无人声伴奏兜底播出来。想点现场版可以写「晴天 Live」来匹配带 Live 标记的版本。")
bullet("播放进度与叠加层互不影响：本地音频通过应用自己开的本机回环流（127.0.0.1，端口被占用会自动顺延）播放，支持 HTTP Range 拖动进度、真实时长与进度条显示。这个流服务和 OBS「直播叠加层」开关完全独立——关掉叠加层或切换样式，正在播的本地歌都不会断流。")
bullet("本地歌词 .lrc：把歌词文件放在歌曲同目录、同名（例如「晴天.mp3」旁边放「晴天.lrc」），支持 UTF-8 / UTF-16 / GBK 编码自动识别，会自动去掉行首多余缩进和逐字歌词标签。本地歌曲不联网搜词，歌词照常显示在浏览器源歌词叠层和任务栏歌词里；切到没有歌词的歌会立即清掉旧歌词。")
bullet("默认歌单说明：本期默认歌单轮播仍只使用网易云 / QQ 在线歌单，暂不直接播本地曲库；本地曲库用于弹幕点歌与失败兜底。曲库索引保存在 %LOCALAPPDATA%\\MusicToppin\\local-library.tsv，重新安装覆盖升级会保留。")
image("local-library-form.png", 11.6, "本地音乐曲库管理窗口：添加音乐文件夹、立即扫描与本地搜索")

H("付费留言（醒目留言 / SC）", level=2)
para("B 站的付费留言会显示在直播画面上：金额、昵称、内容和剩余时间进度条，按 B 站给这条留言的展示时长自动消失。OW 样式放顶部，其他样式默认放底部并避开当前歌曲卡片。")
para("付费留言也能点歌：在留言里写「点歌 歌名」。**v1.12.4 起，所有 SC 点歌都会自动插队到待播队列最前层（SC 优先层）**，不会打断当前正在播放的歌；多条 SC 之间按先来后到顺序播放。原文里写「置顶」仍会被识别，但只保留「📌 已置顶」标记，不再额外提前顺序；没写置顶的 SC 在画面上显示「⚡ 已插队」。")
data_table(
    ["付费留言内容", "效果"],
    [
        ("点歌 起风了", "入队到 SC 插队层（所有送礼插队与普通点歌之前；多个 SC 之间先来先播），当前曲播完后播；豁免普通点歌权限/冷却/去重与每人上限，队列满允许少量溢出（+3）"),
        ("点歌 起风了 置顶", "同样入队到 SC 插队层并按到达顺序排队，额外保留「📌 已置顶」标记（不再比其它 SC 更靠前）"),
        ("只是聊天", "只显示留言，不点歌"),
    ],
    widths=[5.2, 11.0],
)
bullet("插队不豁免其它规则：SC 点歌仍受「视频点播」开关、点歌黑名单（默认对 SC 生效，可在黑名单子菜单关闭）、单曲时长上限（默认豁免 SC，可在时长子菜单改为受限）与下播感谢模式约束；因时长或黑名单被拒时会清掉画面上的 SC 置顶/点歌横幅。")
para("默认开启；不想让付费留言点歌，可在托盘「弹幕点歌 → 付费留言可点歌」关闭。", color=GRAY)
para("如果只想关掉上屏、保留点歌：托盘「弹幕点歌 → 直播画面显示付费留言（SC）」。两个开关互相独立。", color=GRAY)
para("SC 默认在底部；未开启位置同步时点歌列表也放底部可能重叠，可把列表换到顶部，或在浏览器源地址加 ?sc=top。开启大画布位置同步后，未显式指定 ?sc 时由避让计算自动选 SC 顶/底位置。", color=GRAY)

H("本场付费礼物 / 上舰：下一次点歌自动插队（v1.12.4 新增）", level=2)
para("希望鼓励观众付费支持，可以让本场送过付费礼物或上舰的观众，在下一次点歌时自动享受优先插队。该功能默认开启，托盘「弹幕点歌 → 本场送礼观众下一次点歌自动插队」可随时开关。")
data_table(
    ["项目", "说明"],
    [
        ("哪些礼物算数", "仅**金币付费礼物**与**上舰（大航海）**：明文礼物包需 price > 0 且币种不是银瓜子；银瓜子 / 免费礼物 / 0 元活动道具不算。缺少价格信息的 V2 礼物包从严不计（同一礼物若同时有明文包会按明文判定）。"),
        ("插队资格怎么给", "每场直播每位观众只记 **1 次**待用资格（同一观众多次送礼不叠加，送过且未消费前仍只算一次）；优先按 UID 匹配，无 UID 的礼物事件按昵称（忽略大小写/首尾空格）兜底。"),
        ("插队排在哪", "观众下一次点歌成功入队时自动进入「送礼优先层」：排在所有 SC 插队之后、所有普通点歌之前；同层先来后到（FIFO）。**不会打断当前正在播放的歌**，当前曲播完后按层级轮流播。"),
        ("只改顺序，不豁免规则", "送礼插队不豁免点歌权限、30 秒用户冷却、5 分钟同曲冷却、严格防重、每人 3 首上限、队列满 20 首上限、黑名单、单曲时长上限与「点歌人不在直播间」跳过；这些环节拒绝时资格不会被消耗。"),
        ("没播成会退还资格", "入队成功才消耗资格；若入队后因解析失败放不了、黑名单/时长终检被跳过、本地文件丢失、点歌人离开或起播前被手动移除/清空队列（含队列管理窗、手机遥控移除、切歌 N、撤回），本场资格会自动退还一次，下次点歌仍可插队。"),
        ("什么时候清空", "本场直播结束（下播/准备中）、手动「断开直播间」、切换直播间、或关闭「本场送礼观众下一次点歌自动插队」开关时，未消费资格立即清空，重新开启只认之后新收到的付费礼物/上舰；重启软件也会清空（仅存内存）。"),
    ],
    widths=[3.6, 12.8],
    font=8.8,
)
bullet("层级总览：待播队列顺序为 SC 插队层（2）→ 送礼优先层（1）→ 普通点歌（0），同层内先来后到；当前正在播放的歌永远不被打断。")
bullet("界面标识：显式「置顶」的 SC 和主播手动置顶显示 📌；自动插队的 SC 与送礼插队项显示 ⚡（队列列表、托盘点歌队列、队列管理窗、直播点歌台、手机遥控队列一致）；管理窗的「置顶」列只在显式置顶时显示「置顶」，自动插队显示「插队」。")

H("让点歌只在直播里出声", level=2)
para("默认点歌声音走系统默认设备，主播和观众都能听到。如果只想让观众听到：")
numbered("安装一个虚拟声卡（推荐 VB-CABLE，免费）。")
numbered("托盘「播放控制 → 点歌播放设备…」，选「CABLE Input」。首次会授权一次麦克风权限（作为输出设备选择的授权），不会录音。")
numbered("OBS 添加「音频输入采集」，设备选「CABLE Output」；OBS 的桌面音频保持原样。")
para("这样点歌只进直播，本机扬声器仍然播游戏/自己的音乐。", color=GRAY)
para("设备选择需要较新的 WebView2；旧运行时可以正常点歌，但设备列表可能为空，升级 WebView2 后再选。", color=GRAY)

H("响度均衡（动态压限平滑音量，v1.12.3 新增）", level=2)
para("不同歌手的歌有的轻有的炸，直播里一会儿听不清、一会儿爆音。可以在托盘「播放控制 → 响度均衡（动态压限平滑音量）」开启它（位于「点歌音量」下方、「视频声音」上方，勾选框菜单）。它默认关闭，老版本升级没这个键时也默认关闭。")
data_table(
    ["项目", "说明"],
    [
        ("开关与保存", "注册表 HKCU\\Software\\MusicToppin 的 DWORD LoudnessNormalize（1 开，0/缺失/非 1 值为关）。保存后回读校验，写盘失败会恢复原勾选与状态并提示保存失败"),
        ("生效时机（统一口径）", "开启与关闭都统一在「下一首 / 重播起生效」：当前正在播放的这首保持原路由不变，不会中途切图爆出杂音或音量突变。想立刻按新设置听：点「重播当前」即可（暂停中点重播也会自动恢复播放）"),
        ("重播行为", "响度模式没变时，重播直接把当前音频回退到 0 秒复用已缓冲媒体（不重新联网下载，长暂停后直链过期也不影响正常重播）；只有响度模式刚改变需要换路时才重新解析最新直链并走完整起播加载"),
        ("只作用哪些声音", "只作用于本应用内置播放器（WebView2Player）出声的内容：网易云 / QQ 音乐点歌与默认歌单、本地曲库（MP3/FLAC/WAV/M4A）、以及「视频声音 = 走应用播放器」（或「跟随视频」无活跃 /video 源自动回退应用播放器）的 BV 音频"),
        ("不影响哪些声音", "外部播放器（网易云/QQ 客户端、Spotify、Apple Music 等系统 SMTC 外部播放声音）、Spotify 客户端自己播放的队列、B 站视频「跟随视频」且由 OBS /video 小窗直接出声的模式——这些仍由原软件/系统混音控制"),
        ("与点歌音量关系", "「点歌音量」（默认 60%）乘在压限之后的后置主音量上：调音量只改最终大小、不改变压限曲线，调到 0% 是精确静音。开启后小声压的歌会适度变响、满幅爆音被压平"),
    ],
    widths=[3.8, 12.6],
    font=8.8,
)
H("它是怎么工作的（使用与边界）", level=3)
bullet("这是动态压限平滑，不是逐曲 LUFS 响度归一：内部链路为「动态压缩器（threshold -18dB、ratio 4）→ 补偿微调 → 软限幅（峰值约束在约 -1.4dBFS 留安全余量）→ 你的主音量」。它能把小声压抬起来、把尖峰压下去、缩小曲目间响度差，但不会对每首歌事先做整曲 LUFS 测量后精确补到同一目标响度值。")
bullet("双 <audio> 隔离，开关再切也不串：原生音频元素永远直连输出、绝不接入 Web Audio 图；均衡走另一个专用元素和仅绑定 127.0.0.1 随机端口的本机同源代理。开过均衡再关掉后，下一首跨源在线歌会回到原生直连、不会无声，也不用重启应用。纯显示/不开播时切开关只改设置，不会提前拉起 WebView2。起播准备进行中的极短瞬间，暂停/重播/拖动指令会暂不执行（避免把控制落到上一首或造成状态错位），歌起播后即可正常操作。")
bullet("B 站跳转 PCDN 不断链：开启均衡时在线流走本机代理转发。针对 B 站 upos 镜像 302 跳到 PCDN 合作域名会剥 Referer 导致 403 的问题，代理改成手动逐跳跟随（最多 5 跳），每跳重新带上 B 站 Referer/Origin/UA 和 Range（实测这类镜像旧自动跳转全 403、新代理全 206）。代理总首字节预算 4.5 秒（早于播放器 8 秒起播看门狗），慢响应会先让播放器试备用直链，不轻易误判跳歌或触发默认歌单熔断。")
bullet("拖动进度与安全边界：均衡代理支持 Range（定长、开放区间、后缀 bytes=-N）与 HEAD；拖动进度仍依赖上游 CDN 支持 Range。代理只收本机生成的 128 位随机令牌（最多留 6 个，切歌换令牌、旧令牌自动淘汰），只代理 http/https，严格校验本机 Host 和跳转目标（拒绝跳往 localhost/内网私网），不带账号 Cookie，也不对外开放。这个回环服务只给内置播放器用，跟手机遥控的局域网服务完全分开。")
bullet("输出设备保护（CABLE 虚拟声卡不丢配置）：均衡路径用 Web Audio 的 AudioContext.setSinkId 把声音送到你选的「点歌播放设备」，直连路径用元素的 setSinkId。每次切换都会等 Promise 真实完成（最多约 2 秒）并核对操作序号，失败不会假报成功。如果你的 WebView2 版本太老不支持 AudioContext.setSinkId（或系统拒绝它），均衡会自动回退原生原声播放——只要原生设备可用就保留你配好的 CABLE/设备配置（不会把设备抹成默认扬声器），同时弹轻提示「响度均衡输出设备路由不可用，本首已回退原声并按原选设备播放」；只有原生元素本身也切不到那台设备（例如设备被拔掉）时，才按原有规则回退默认设备并提示。运行时就缺少 AudioContext.setSinkId 的设备后续歌曲会直接走原生原声路径，不反复探测弹窗；升级到最新 WebView2 Runtime 后即可完整使用均衡 + 虚拟声卡路由。")
bullet("使用小建议：首次开启后先在监听耳机或 OBS 电平表里听一下 60% / 80% 音量档的整体响度是否合适；开启均衡会让小声压歌曲更响（通常更适合直播给观众听）。均衡开启时每首歌多经过一跳本机转发和几毫秒级压限延迟，CPU 占用极小幅上升。")

H("直播间连接与测试", level=2)
numbered("托盘「弹幕点歌」里填入直播间号，点「连接直播间」。")
numbered("如果房间只给登录用户下发弹幕，点「B 站：登录（扫码，弹幕用）」扫码。")
numbered("看不到弹幕时，打开「直播间状态…」：会显示是否开播、收到多少条、最近错误，以及最近 12 条弹幕原文。")
numbered("想单独验证播放链路，用「测试点歌」；它不会影响正式队列。")
image("live-status.png", 8.5, "直播间状态（深色诊断窗）：适合排查“为什么没收到弹幕”")

H("手机局域网扫码遥控（同 Wi-Fi，v1.12.2 新增）", level=2)
para("主播想离开电脑时，可以用手机在同一个 Wi-Fi / 局域网里扫码遥控点歌台；默认关闭，不开启时应用不会监听局域网端口。")
numbered("托盘「播放控制 → 局域网手机遥控…」打开设置窗；勾选「启用局域网手机遥控（默认关闭）」。")
numbered("首次启用会弹出安全确认：确认只在同一局域网使用、不要把端口映射公网；Windows 防火墙如果弹窗，请只允许「专用/家庭网络」。")
numbered("多网卡（如 WLAN、以太网、虚拟机网卡）时在「局域网地址」选择与手机同一网络的地址；窗口显示主机链接和助播 / 受限链接两张二维码，用手机相机或浏览器扫码打开；也可以点「复制主机链接 / 复制受限链接」。")
numbered("关闭设置窗不会停止服务；要彻底关闭请取消勾选。重启应用或点「换新链接」会立即作废旧二维码/旧链接，需要重新扫码。")
data_table(
    ["链接", "能做什么", "不能做什么"],
    [
        ("主机链接（全部权限）", "查看直播状态、当前播放、待播队列、最近弹幕；代点歌；队列上移/下移/置顶/移除、清空队列（二次确认默认取消）；上一首/下一首/重播当前；暂停/继续（仅应用内音频）；音量 0–100；切换 13 种样式（0–12）；切换轮播模式（顺序/随机洗牌/时间权重随机）；切换 10 套下播画面风格（即点即切）与复古影院幕布开合（仅风格 1）；下播感谢控制（折叠防误触：展开 + 勾选确认 + 长按 1.5 秒 + 二次确认默认取消）；显示/隐藏桌面浮窗", "不能改系统设置、曲源登录、点歌口令/黑名单/默认歌单列表与定时规则等（只能在电脑端操作）；下播感谢仅主机可用，重启自动恢复直播"),
        ("助播 / 受限链接（同 Wi-Fi）", "查看状态/队列/最近弹幕；代点歌；队列单曲上移/下移/置顶/移除", "不能切歌/重播/暂停/调音量/切样式/切换轮播模式/切换下播风格/开合影院幕布/操作下播感谢/显隐浮窗/清空整个队列（服务端强制 403）；仅同 Wi-Fi 可用，异地房管无法访问"),
    ],
    widths=[3.2, 8.4, 4.4],
    font=9.0,
)
bullet("手机页顶部显示遥控服务连接状态（已连接/重试中/已断开）与角色徽章；每 2 秒自动刷新，标签页切到后台会暂停轮询，断网会自动重试。")
bullet("代点歌：输入歌名或 wy / qq / local / id: / BV 后点「代点」；沿用电脑「直播点歌台」本地点歌链路——不受观众点歌权限、冷却和每人上限限制，默认也不受「单曲时长上限」限制，但仍受队列总上限 20、视频点播开关与「本地测试适用黑名单」开关约束；若你额外打开了「本地测试/遥控/手动 BV 也受时长上限限制」，超长代点可能在入队后被异步跳过（原因在电脑与直播画面提示里显示）。队列里记作「手机遥控」（受限链接记作「房管遥控」）。手机端暂不支持 Spotify 代点。")
bullet("暂停/继续只对应用内音频（点歌队列、默认歌单、本地曲库）生效；外部播放器（SMTC）和 B 站视频不支持，按钮会禁用并提示。暂停时不会自动切歌，继续从暂停位置播放；切歌、重播或新歌起播会自动退出暂停。")
bullet("手机端样式列表与托盘「样式」一致，共 13 款（0–12，含样式 5–12），主机链接可直接点选切换；切到「守望先锋模式」（样式 3）时桌面浮窗自动隐藏，手机端的桌面浮窗按钮也会禁用并说明「只在 OBS 浏览器源显示」；样式 5–12 在手机端选择后与桌面一致直接显示。音量 0 显示「静音」，不影响当前播放进度。")
bullet("v1.12.4 手机端新增：主机页可点选「默认歌单轮播」三档模式（顺序播放 / 随机洗牌 / 时间权重随机），与电脑端托盘勾选和设置窗同步；「下播感谢与收尾控制」卡片默认折叠，需展开 → 勾选「我确认要操作下播感谢模式」→ 长按按钮 1.5 秒 → 在弹出的确认框中点确认（默认焦点在取消）才会真正切换，防误触。下播期间手机代点会被拒绝并提示已停接新点歌；受限链接服务端一律 403。")
bullet("手机端「下播画面风格」卡片（位于「播放与外观（仅主机）」下方、「待播队列」上方）共 10 个按钮，名称与电脑下拉一致（0 苹果液态玻璃 / 1 复古影院剧场 / 2 深夜黑胶电台 / 3 全画幅留白 / 4 日系明信片 / 拍立得 / 5 中古奇幻 · 冬日壁炉 / 6 白大理石 · 鎏金浮雕 / 7 赛博朋克 · 雨夜霓虹 / 8 夏日清凉午后 / 9 治愈猫咖 · 喵呜茶话会），右上角显示当前风格全称。点击按钮立即生效并写盘、同步桌面设置窗下拉（会覆盖设置窗里尚未点「保存设置」的风格下拉选择；背景与文案仍以桌面设置窗保存为准）。按钮最小高度 44px、窄屏文字自动换行不截字；请求在途时按钮禁用防连点。当风格为 1「复古影院剧场」时，风格按钮下方显示「影院幕布」行（显示「已拉开 / 已合上」与「合上幕布 / 拉开幕布」按钮），点击立即开合幕布并同步桌面与叠层（仅内存状态不落盘），切到非风格 1 自动隐藏该行。开启/退出下播的确认弹窗显示当前所选风格名。风格切换与幕布开合均仅限主机链接（HostOnly），助播/受限链接整张风格卡隐藏且直接调接口返回 403。")
_rm_tbl = doc.add_table(rows=1, cols=2)
no_borders(_rm_tbl)
_rm_tbl.autofit = False
prevent_row_split(_rm_tbl)
_rm_tbl.columns[0].width = Cm(10.8)
_rm_tbl.columns[1].width = Cm(5.8)
for _i, (_img, _cap, _w, _cw) in enumerate([
    ("remote-control-form.png", "局域网手机遥控设置窗：主机/受限二维码与安全提示", 9.6, 10.6),
    ("remote-mobile-10.png", "手机端 H5 下播风格卡（360px 实拍）：10 个下播画面风格按钮（0–9 全称）、选中风格 1 时的影院幕布行与底部下播防误触控制", 5.2, 5.8),
]):
    _cell = _rm_tbl.cell(0, _i)
    _cell.width = Cm(_cw)
    cell_margins(_cell, top=30, bottom=30, left=40, right=40)
    _p = _cell.paragraphs[0]; _p.alignment = WD_ALIGN_PARAGRAPH.CENTER; _p.paragraph_format.space_after = Pt(2)
    _p.paragraph_format.keep_with_next = True
    _p.add_run().add_picture(os.path.join(SHOTS, _img), width=Cm(_w))
    _q = _cell.add_paragraph(); _q.alignment = WD_ALIGN_PARAGRAPH.CENTER; _q.paragraph_format.space_after = Pt(0)
    _r = _q.add_run(_cap); set_run(_r, size=8.0, color=LIGHT_GRAY)
spacer(4)
callout("手机扫码打不开 / 用不了？", [
    [("确认手机和电脑连着同一个 Wi-Fi/局域网，且没有开启路由器「访客网络隔离/AP 隔离」；电脑有多网卡时选与手机同网段的地址。", False)],
    [("Windows 防火墙首次弹窗只允许「专用/家庭网络」；公司/校园网或 VPN 可能阻止局域网互访，优先用家用 Wi-Fi 或手机热点。", False)],
    [("应用重启或点过「换新链接」后旧二维码会失效（链接已失效），请重新扫电脑端当前二维码；不要截屏/转发主机链接给不信任的人。", False)],
])

H("下播感谢模式：10 套风格、幕布开合、图片/循环视频背景与收尾", level=2)
para("快下播时想停下点歌、给直播间留个有仪式感的收尾画面，可以开启「下播感谢模式」（支持停接新单收尾、本地图片或循环视频背景、10 套可切换画面风格（0–9），以及复古影院风格的幕布开合动画）。开启后立即停止接收新点歌，并把 OBS 浏览器源（主地址 /，不用换地址）整幅切换为所选下播画面。")
numbered("开关入口：托盘「播放控制 → 下播感谢模式（停接新单）」。开启前弹确认框（写明当前所选下播画面风格，默认焦点在取消）；再次点击同一菜单即可退出。也可以在设置窗底部点「开启下播感谢模式 / 退出下播感谢模式」按钮（退出按钮不校验背景路径，任何情况下都能退出）。")
numbered("桌面外观设置：托盘「样式 → 下播感谢模式设置…」打开「下播感谢模式设置」窗，可选 10 套「下播画面风格」下拉（编号 0–9）、背景文件（图片或循环视频）、感谢主标题（最多 80 字）与感谢正文（支持换行，最多 320 字），点击「保存设置」后一次性生效并保存到注册表。下拉选中风格 1「复古影院剧场」时，下拉右侧会出现「幕布」按钮（按钮文字随当前状态显示「合上幕布 / 拉开幕布」）。")
numbered("手机遥控切换风格（仅主机链接）：「下播画面风格」10 个按钮点击立即生效并保存，同时同步桌面设置窗下拉选中项（无需再点「保存设置」）。注意：手机切风格会覆盖设置窗里尚未保存的风格下拉改动；标题/正文/背景仍以桌面设置窗点「保存设置」为准。")
numbered("影院幕布开合（风格 1 专属，立即生效、不落盘）：幕布默认处于拉开状态（只在内存中保存，不写注册表）。在下播设置窗选中风格 1 点「幕布」按钮、或在手机主机页风格 1 下的「影院幕布」行点「合上幕布 / 拉开幕布」，点击立即对正在显示的下播画面生效（幕布体 1.6 秒平滑开合，闭合幕布纹理同步淡入），设置窗、手机与叠层状态自动同步，不依赖点「保存设置」。若当前还没开启下播模式，也可以提前预设幕布开合状态，设置窗反馈会明确提示「已设为合上/拉开，开启「复古影院」下播画面后生效」；退出下播感谢模式时幕布自动复位为「已拉开」（设置窗按钮同步复位），下次开启下播默认拉开。开启下播但尚未切到风格 1 时也可预设，切到风格 1 即呈现。")
numbered("开启下播后：观众弹幕点歌、SC 点歌、本地测试点歌、手机遥控代点全部拒绝并提示「即将下播，已停止接收新点歌」；当前正在播放的歌与已入队的待播歌曲继续播完收尾，队列播完后不再自动续播新的默认歌单曲目，画面显示「当前没有播放」。主播仍可手动使用上一首/下一首/重播、队列管理、手动 BV 等操作。")
numbered("手机下播开关防误触（仅主机链接）：在「下播画面风格」卡下方「下播感谢与收尾控制」展开 → 勾选确认 → 长按按钮 1.5 秒 → 二次确认弹窗（默认取消，弹窗写明当前风格）后才会生效；受限/房管链接不显示这些控件，直接调接口服务端也一律 403。")

para("10 套下播画面风格（编号 0–9，与普通直播样式 0–12 完全独立，互不影响）：", color=BODY)
data_table(
    ["编号与名称（全端一致）", "视觉风格与画面布局", "推荐与建议"],
    [
        ("0 · 苹果液态玻璃（默认）", "毛玻璃折射 3D 倾斜弹幕墙在左、圆角玻璃感谢卡居中、右侧当前播放（封面/歌词/进度条）+ 待播队列卡片。", "默认风格；老用户升级后下播仍是这套，不突然换样。亮背景自动加暗层。"),
        ("1 · 复古影院剧场", "默认带剧场舞台美术底与红丝绒侧帘（幕布拉开），灯泡门楣（GRAND THEATER）与底部放映播放条（含歌词/进度/下一首）常驻。点击「幕布」可让两侧帘体在 1.6 秒内合拢为整幅连续红绒幕布，感谢文案保持在幕布上层居中放大显示，两侧弹幕淡出隐藏。", "剧场仪式感强；幕布默认拉开、退出下播自动复位拉开。幕布合拢后无中央黑缝与交叉流苏。"),
        ("2 · 深夜黑胶电台", "MIDNIGHT RADIO 主播台：左侧唱片缓缓旋转（封面上套黑胶盘）+ 歌名歌手歌词进度，左下双列晚安弹幕留言；右侧 DEAR LISTENERS 晚安信笺 + 待播收尾曲目。", "文艺电台氛围；黑胶仅在显示这套风格时旋转，退出/切走即停。"),
        ("3 · 全画幅留白", "极简留白构图：背景几乎铺满全屏，仅左下角纤细日期+大标题+正文+停接提示，右上轻量半透明播放胶囊（封面/进度/下一首），右侧竖排弹幕深色胶囊。", "最适合展示高质量风景/舞台循环视频背景；右侧弹幕胶囊在亮背景下也清晰。"),
        ("4 · 日系明信片 / 拍立得", "暖白纸感明信片居中微斜（胶带、邮票、粉色分隔线正文），左侧手写便签式弹幕卡（保留白色描边视觉），右上黄色便利贴待播清单，右下拍立得当前曲目卡。", "手账温柔风；建议用浅色柔和图片或低对比视频背景。"),
        ("5 · 中古奇幻 · 冬日壁炉", "近景暖光红砖石墙烟囱背景 + 红砖奇幻壁炉前景合成、壁炉内冬日炉火跳动；左侧火漆羊皮卷弹幕（火漆圆章位于顶部如印章，标题与最近 8 条弹幕在下方纸面安全区，羊皮纸按原图比例显示不变形）；上方「冬日壁炉夜话」标题牌匾（正文与炉况/日期脚注）；右侧「附魔留音匣」播放器（封面徽章、歌名歌手歌词进度与时间、发条共鸣状态）与「吟游诗人点歌册」（前 4 首，当前行 ♪、插队 ⚡）+ 火星与光尘动画。", "奇幻跑团 / 冬日治愈夜话氛围；火漆圆章等比正圆不拉伸。切走或退出下播后火焰/火星/光尘/符文动画全部停止运行。"),
        ("6 · 白大理石 · 鎏金浮雕", "卡拉卡塔暖白大理石墙面与鎏金脉络艺术底、石膏线框与鎏金压边奶油面板；中央鎏金阳雕感谢标题与阴刻正文卡（顶部金色装饰徽记）；左侧「弹幕留念 · INSCRIPTIONS」石材浮雕铭牌列；右侧「RELIEF DISC · 浮雕留声」唱片徽章播放器（真实专辑封面嵌入雕花圆盘，无封面时显示默认纹章）与「待播清单 · QUEUE」。", "轻奢画廊 / 高级感谢幕氛围；金色浮雕标题在 1080p 单行清晰呈现。切到其它风格或退出下播后动画停止。"),
        ("7 · 赛博朋克 · 雨夜霓虹", "银翼杀手 2049 风格暖琥珀金 + 电光青雾雨高空落地窗夜景美术底；两侧全息终端 HUD 面板（左侧 // CHAT_STREAM 弹幕终端、右侧 // AUDIO_DECK 磁带机/频谱播放器含封面小屏与 // QUEUE_BUFFER 队列）；中央霓虹发光标题终端（SYS.OUTRO // RAIN_SECTOR 2099）。背景雨幕采用 transform 双伪元素动画，配合透明边框弹幕行防半行露字。", "科幻 / 赛博雨夜直播间氛围；霓虹字与深色面板对比清晰。切走后雨幕与 HUD 动画停止运行。"),
        ("8 · 夏日清凉午后", "富士胶片感写实海边檐廊摄影底（海浪、白云、风铃、波子汽水瓶与柠檬碗、白纱帘）；中央「SUMMER AFTERNOON · 夏日午后」薄荷绿清新标题卡；右侧「MINT RADIO · 午后FM」薄荷绿复古收音机（屏幕内嵌专辑封面与频谱）与浅蓝玻璃待播清单；左侧风铃签条弹幕列。切到其它风格或退出后气泡/波光动画停止。", "清新治愈 / 夏天午后收尾氛围；浅色系卡片建议搭配默认浅色或低饱和背景图。"),
        ("9 · 治愈猫咖 · 喵呜茶话会", "日系绘本暖光猫咖美术底（拱形木窗与吊灯、软木猫爪便签弹幕板、手写小黑板标题正文、猫耳唱机 PURR FM 播放器与「打烊歌单」队列，唱片中心嵌专辑封面）。6 个品种水彩立绘：大橘、布偶、三花、暹罗、英短、奶牛；初始 4 只在两个坐垫与左右高处共 4 个坑位静态休息（保留呼吸/理毛/打瞌睡等小动作与 Zzz/♪ 纯装饰符号），随后按 5 拍固定轮换剧本（3 组坑位互换与 2 次新猫进场换班交替）沿走廊折线跑动换坑：每拍三段腿由回调严格串行接力（同一时刻最多 1 只猫在跑），跑动途中播放该品种 4 帧手绘水彩动作图集（走 A / 走 B / 起跳 / 跃落），落座即切回干净立绘。按用户设计决定，猫咪上下不显示品种名或动作说明文字标签（避免说明与动作对不上）。", "萌宠治愈向首选；默认标题在黑板上单行展示。推荐 1920×1080 或 1280×720 浏览器源（源高度 <680px 时自动改为原地轻弹换班不派跑动演员，保证零遮挡零裁切）。约 36 秒内 6 个品种全部轮换登场，同框品种不重复；切走或标签页隐藏即停并清理演员。"),
    ],
    widths=[3.6, 7.8, 5.0],
    font=8.4,
)

para("背景、幕布与文案的默认值、边界与安全口径：", color=BODY)
data_table(
    ["项目", "说明（默认值、上限与异常回退）"],
    [
        ("OBS 源尺寸与建议源", "下播叠层使用与普通叠层相同的 OBS 浏览器源主地址 /（建议全幅 1920×1080，1280×720 已做紧凑适配；不推荐 400×320 等窄小源）。开启下播时覆盖普通卡片、OW 样式 3、黑胶 4、样式 5–12、独立歌词与点歌列表，并盖过弹窗 toast（z-index 100）；退出后原样恢复。动态标题/正文/弹幕/队列全部用 textContent 按纯文本渲染，不会执行 HTML/脚本。"),
        ("幕布层级、过渡与无闪帧", "幕布层级在叠层文案之下（幕布层 z-index 4，中央文案 z-index 5，顶/底栏 z-index 6）：即使幕布合上，顶部门楣灯泡、底部当前播放/歌词/进度/下一首与中央感谢文案都在幕布上方清晰可读，不会被幕布盖住。拉开时两侧退让不遮中央舞台与左侧弹幕。开合动画持续 1.6 秒平滑过渡；动画中途反向点击会从当前位置平滑缩放回退，不瞬跳。切到其它下播风格或退出下播时隐藏幕布子树的运行中动画/过渡立即停止；闭合状态切走再切回风格 1，首帧直接就是闭合终态，不会先闪一下拉开再合上。"),
        ("图片背景（可选）", "支持 PNG / JPG / JPEG / WebP / BMP，单张 ≤20 MB。不选图片时使用当前风格自带的默认美术底/夜空渐变底色。WebP 在 OBS Chromium 中正常显示，但因 Windows GDI+ 不支持 WebP 解码，设置窗本地预览会显示「WebP 背景」说明占位图（属正常现象，不是图片坏了）。图片路径只在加载/切换/保存时读取并缓存到内存。"),
        ("自定义背景与默认美术底互斥", "10 套风格各自带默认美术底（如风格 1 剧场舞台、风格 5 冬日壁炉石墙与壁炉前景、风格 6–9 大理石/雨夜窗景/海边檐廊/猫咖绘本底）。选定自定义图片或视频并加载就绪后，叠层加上 has-custom-bg 标记并把当前风格默认美术底淡出隐藏（同一自定义背景跨风格切换不重复请求 /outro-bg）；清空自定义背景时直接移除标记恢复当前风格默认美术底（0 额外图片请求、零多余 404）。若自定义图片损坏或 404，自动去掉就绪标记回退当前风格默认美术底，且不会每拍轮询重试坏图。"),
        ("自定义亮背景对比度增强", "当自定义图片/视频背景生效（has-custom-bg）时：风格 1 自动把暗角遮罩中心透明度提高到约 0.66，并给弹幕行加半透明深色圆角胶囊；风格 0 自动加强背景压暗层并把中央玻璃卡底色加深。实测亮彩条纹自定义背景上，风格 1 正文中位对比度约 6.0:1、标题 8.9:1、弹幕 14.9:1，风格 0 正文 11.5:1（均高于 WCAG 4.5:1 参考线）。未使用自定义背景时默认美术底保持原有通透感。"),
        ("循环视频背景", "支持 MP4 / M4V / WebM / MOV 容器，单文件 ≤300 MB；优先推荐 H.264 编码 MP4（可带 AAC 音轨或无音轨，播放始终静音）或标准导出的 VP8/VP9 WebM。视频必须放在本地磁盘（优先 SSD），避免 UNC/网络共享路径大码率文件同步读取卡顿或断流。播放器静音（muted）、原生 loop 循环、playsInline 自动播放，不输出声音。"),
        ("视频按需加载与退出释放", "非下播状态不预载视频（冷启动不请求视频流）。进入下播或更换背景视频时才设置视频 src 开始流式播放；退出下播、切换为图片或清空背景时立即 pause 并移除 src 释放资源，隐藏的后台层不会继续循环偷跑。切换背景使用单调递增的 nonce 参数，连续清空再换背景也不会漏换。"),
        ("视频 Range 流与文件句柄", "视频不整段读进内存，由本机 127.0.0.1 叠加层 /outro-bg 直接从磁盘流式输出，支持单区间 HTTP Range（206、Content-Range、Accept-Ranges、HEAD 无正文、越界 416 带 Content-Range）。多区间/重复 Range 头忽略回 200 全量；start>end 或畸形语法忽略回 200。非本机 Host 403、空 Host/省略 Host 403、非 GET/HEAD 405（即使请求头与 body 一次到达也立即回包不卡超时）。共用最多 16 个并发流 worker；文件共享打开不锁死。"),
        ("内置美术资源分发安全", "下播 25 个自带美术文件（19 个默认背景/前景/舞台/猫立绘美术图与 6 张猫咖四帧动作图集）通过本机叠加层 /assets/outro/<文件名> 分发：非本机/空白/省略 Host 一律先验拦截 403（先验后碰盘）；文件名拒绝路径分隔符、..、首尾空格或制表符及非图片扩展名。图片字节进内存缓存前做 JPEG/PNG 完整收尾标识或 WebP 头校验，半截文件与独占锁冷读不会入缓存也不会 0 字节空断连（回干净 404 + Cache-Control: no-store）；同一文件大小写变体合并为一个缓存键并设缓存条目上限，防止内存膨胀。响应带 X-Content-Type-Options: nosniff，正常图带 24 小时缓存头。"),
        ("编码不支持/损坏的回退与提醒", "视频扩展名只做初筛、不解码内容。ProRes MOV、无完整封装索引的直录流或 Chromium 内核不支持的编码会播放失败：叠层自动隐藏视频平滑回落默认底色/美术底（不黑框卡死、不循环狂重试），并仅向本机 /outro-video-error 上报一次整数错误码（2–4，按 nonce+错误码 30 秒去重；该端点也校验 Host、只收 GET/HEAD），写日志 %TEMP%\\musictoppin.log（搜 outro video decode error）并弹一次不抢焦点的桌面轻提示建议转码。转成 H.264 MP4 后重新保存、重进下播或刷新 OBS 源即可恢复。"),
        ("弹幕与队列展示口径", "右上角弹幕徽标是近期缓存弹幕条数（最多缓存 24 条），不是屏幕上当前显示的条数。风格 0 弹幕列表按面板可用高度自最新向最旧展示能完整放下的最近若干条（徽标为缓存计数）；其余风格展示最近若干条并做单条行数封顶：风格 1 最近 8 条（闭合幕布时弹幕隐藏）、风格 2 最近 6 条（2 列共 3 行）、风格 3 最近 7 条、风格 4 最近 6 张便签、风格 5 火漆羊皮卷最近 8 条（底部对齐，标题位于火漆印下方安全区）；风格 6/7/8/9 弹幕均最多取最近 7 条并按面板可用高度整行裁剪（底部对齐，不裁半行）。待播队列：风格 0 按高度整行自适应并保留「… 还有 N 首」汇总、风格 2 前 5 首、风格 4 前 4 首；风格 5「吟游诗人点歌册」前 4 首（当前行 ♪、优先级插队 ⚡，普通行不加数字序号、不显示 📌）。风格 6/7/8/9 队列角标显示当前队列总数（qList.length，含当前播放首），列表按面板可用高度以亚像素整行方式展示能完整放下的前几首（当前播放行带 ♪、优先级插队行带 ⚡），放不下的行整行省略而不截出半截字。"),
        ("防半行露字与长文案自适应", "主标题上限 80 字、正文上限 320 字（支持换行），截断不拆 emoji 代理对；留空保存恢复默认（标题「感谢今天的陪伴，晚安好梦」、正文「下次直播见，记得早点休息哦 ✨」）。超长自动进入两档紧凑字号（data-compact），720p 高度自动紧凑间距；标题按整行省略号截断、正文按整行高度倍数封顶。带行数封顶的圆角弹幕行（风格 3/4/5）垂直内边距采用等厚透明边框替代，浏览器按文字盒底部裁剪时不会把边框区外的下一行半截字露出来（外框高度与底色区域不变），1080p 与 720p 实测底部半截字为 0。风格 6–9 弹幕行同样采用等厚透明下边框方案，队列按 limitBottom（扣除边框与内边距后的容器底边）做亚像素整行裁剪，恰好放下的 4 行不会被整数高度舍入误删。"),
        ("持久化与向后兼容", "下播开启状态只在内存中，重启软件永远默认回到正常直播模式，不会自动续下播。影院幕布开合状态也只在内存中（默认拉开，退出下播自动复位拉开），不落盘。注册表 HKCU\\Software\\MusicToppin 保存：OutroBgPath（背景路径字符串）、OutroTitle、OutroMessage、OutroStyle（DWORD，0–9，默认 0 = 苹果液态玻璃；非法值自动夹紧回 0）。老用户升级后原有风格编号数值原样保留、仍是原来的风格（旧版已选的 0–4 或 0–5 均不改动）。窗口直接「关闭」不会保存未点保存的改动（手机已生效的风格与即时生效的幕布除外）。"),
        ("手机幕布接口安全与设置窗细节", "手机幕布接口为 /api/action/outro/curtain（POST + token + Origin/Host 校验 + 限流，HostOnly 仅主机链接可用）：请求体必须是非空 JSON 对象且 closed 字段严格为布尔值 true/false（数字 0/1 或字符串一律拒绝），受限链接返回 403 零副作用。桌面设置窗在下拉为风格 1 时显示幕布按钮、其它风格自动隐藏，点击不触发保存回调循环；卡片按 DPI 纯函数等比布局，多档 DPI 与最小窗口尺寸下不重叠越界。原背景文件失效时保存会自动清空该失效背景并保存其余设置；新选无效路径红字拒绝保存。"),
    ],
    widths=[3.5, 12.9],
    font=8.3,
)

bullet("升级说明：本版叠加层页面版本升至 v" + str(PAGE_VERSION) + "，升级后已添加的 OBS 浏览器源会自动刷新一次（保留地址原有参数，不丢 SC 位置等设置），无需手动删源重建。")
image("outro-styles-10.png", 16.2, "10 套下播画面风格实拍全览（5×2 总览拼图）：上排 0–4（苹果液态玻璃 / 复古影院剧场 / 深夜黑胶电台 / 全画幅留白 / 日系明信片 · 拍立得），下排 5–9（中古奇幻 · 冬日壁炉 / 白大理石 · 鎏金浮雕 / 赛博朋克 · 雨夜霓虹 / 夏日清凉午后 / 治愈猫咖 · 喵呜茶话会）")
image("outro-new4-6-9.png", 16.2, "本版新增 4 套下播风格实拍 2×2 大图（默认美术底 + 真实专辑封面 + 正常队列弹幕）：6 白大理石 · 鎏金浮雕 / 7 赛博朋克 · 雨夜霓虹 / 8 夏日清凉午后 / 9 治愈猫咖 · 喵呜茶话会")
image("outro-style5-hearth.png", 14.6, "新增风格 5「中古奇幻 · 冬日壁炉」全幅实拍：火漆羊皮卷弹幕、冬日壁炉前景与冬日炉火牌匾、附魔留音匣与点歌册")
image("outro-overlay.png", 14.6, "风格 1 复古影院剧场闭合幕布画面（OBS 1920×1080）：合拢后的红丝绒幕面连续无黑缝，感谢文案与顶底栏在幕布上层清晰可读")
image("outro-settings-form-10.png", 11.6, "桌面「下播感谢模式设置」窗口：10 套风格下拉（图示选中风格 1「复古影院剧场」，右侧显示「合上幕布」按钮；选其它风格时该按钮隐藏）、图片/视频路径、预览与启停按钮")
image("outro-style9-catcafe.png", 16.2, "风格 9 治愈猫咖 · 喵呜茶话会全幅实拍：无品种/动作文字标签的水彩猫咪立绘（4 坑位静态猫与固定轮换跑位、4 帧动作图集）、手写小黑板、猫爪弹幕便签与猫耳唱机")

# =====================================================================
# 06 默认歌单 / 视频
# =====================================================================
page_break()
H("06  默认歌单与视频点歌", level=1)
H("默认歌单（多歌单合并 / 三档轮播 / 定时换歌单）", level=2)
para("如果你不想冷场，可以设置一个或多个默认歌单。点歌队列空了，它会自动继续放。v1.12.1 起支持多歌单混合轮播、随机洗牌与定时换歌单；v1.12.4 新增「时间权重随机」并作为全新安装的默认轮播模式：")
numbered("托盘「默认歌单」→「多歌单与轮播设置…」打开管理窗；可添加最多 10 个网易云 / QQ 音乐歌单（粘贴歌单链接或纯数字 ID 自动识别平台，同一歌单去重），并用上移 / 下移 / 移除 / 清空调整列表。")
numbered("老用户原来配置的单个歌单会自动迁移为列表第 1 项，启用状态保留且不打断当前播放。全新安装列表为空、定时关闭、轮播模式默认「时间权重随机」；从旧版升级的老用户保留原有轮播模式（注册表里已有的 0/1/2 设置原样保留，旧配置缺少该项时按顺序播放兼容）。新增歌单后需点「保存设置」才生效。")
numbered("选择轮播模式：托盘「默认歌单 → 轮播模式：顺序播放 / 轮播模式：随机洗牌（不短重复）/ 轮播模式：时间权重随机（越久越易抽中）」（与设置窗下拉、手机遥控三按钮双向同步）。")
numbered("需要按时段换歌单时，在管理窗勾选「定时换歌单（切下一首时判定，默认关）」并填写最多 4 条「开始时间 HH:mm → 目标歌单 / 整个歌单列表」，再点「保存设置」。")
bullet("顺序播放：按列表顺序跨歌单循环，例如歌单 A（3 首）+ 歌单 B（2 首）依次播 A1,A2,A3,B1,B2,A1…；某首放不了会自动跳过继续。")
bullet("随机播放（洗牌不短重复）：跨歌单合并去重后随机抽曲，近期窗口不重复（池 40 首时近 20 首不重复，池 8 首时近 4 首不重复，池 2 首严格交替，池 1 首循环）；HUD 与叠加层显示的「下一首」预告一旦出现就锁定为实际起播的那一首（被观众点歌插队或该曲失败跳过除外）。")
bullet("时间权重随机（v1.12.4 新增）：按每首歌「距离上次**实际播出**过了多久」分配抽中概率——刚播过的歌短时间几乎抽不到，放得越久越容易抽中，从未播过的歌权重最高（未播=1）。参考相对权重：5 分钟前约 0.25%、15 分钟前约 13.5%、30 分钟前约 36.8%、1 小时前约 60.7%、3 小时前约 84.6%（公式 exp(-1800/秒数)，不是“每 30 分钟减半”）。只有真正起播成功才刷新上次播放时间，解析失败/被跳过/被抢占的候选不会被误记为刚播过；刷新/重启/重新保存歌单不丢衰减记忆；手动重播、上一首/下一首回放默认歌单曲目也会刷新。记忆保存在 %LOCALAPPDATA%\\MusicToppin\\playlist-last-played.tsv（最多 1000 条）；「下一首」预告同样锁定一致。")
bullet("定时换歌单（惰性生效、零常驻计时器）：只在默认歌单需要切下一首时按当前本地时间判定，绝不打断正在播放的歌曲、不抢观众点歌队列；跨午夜规则为「取不晚于当前时间的最后一条时段，早于当天全部时段则延续最后一条」；某时段指定歌单被删或拉取失败时自动回落整个歌单列表。")
bullet("失败保护与恢复：单曲取流失败会跳过，一轮内最多尝试 10 个不同候选；整轮全失败或歌单拉取全部失败会暂停默认歌单 5 分钟（菜单状态与提示告知），到期自动恢复；也可点菜单「恢复默认歌单（清除暂停）」一键恢复，或「下一首（默认歌单）」/ 观众点歌播完回切时自动恢复。每个歌单拉取失败有独立 60 秒冷却，不会连续刷接口。")
bullet("与既有规则一致：观众点歌永远优先插队（SC → 送礼 → 普通）；默认歌单曲目不受观众点歌黑名单与单曲时长上限影响；清空列表后重启保持为空（不会复活旧单歌单）；多歌单（≥2 个）时旧「使用网易云 / QQ 音乐歌单」菜单自动隐藏，可用「设置网易云 / QQ 音乐歌单…」重置为单个歌单；开启下播感谢模式后，剩余队列播完会停住收尾，不会自动续播新的默认歌单曲目。")
callout("只保存歌单 ID，不下载歌曲", [
    [("应用只记住歌单的平台和 ID，播放时逐首获取直链；不会把你的歌单或账号上传到别处。", False)],
])
image("playlist-manager-form.png", 11.0, "多歌单与轮播设置窗口：添加歌单、调整顺序、三档轮播模式与最多 4 条定时规则")

H("点 B 站视频：BV 点歌", level=2)
para("观众发「点歌 BV…」时，视频会出现在直播画面里的小窗，主播自己的桌面看不到。")
numbered("OBS 里再添加一个浏览器源，地址用托盘「复制视频小窗地址」复制的链接（通常在同一个端口后加 /video）。")
numbered("建议宽 480、高 270，放在画面角落。")
numbered("声音默认走应用播放器；这样 OBS 里一定有声音。v1.12.4 起可单独调整「视频点播音量」（见下方），普通音乐仍用「点歌音量」。")
numbered("视频放完或下一首是音乐时，小窗会自动消失。")
bullet("视频小窗画质：托盘「播放控制 → 视频小窗画质」可选 360P 省流 / 480P 标清 / 720P 高清（默认），切换对下一首或重播的视频生效（当前小窗不闪断，按原画质播完；旧画质的后台预下载会自动停止不占带宽）。某档取不到流或遇 B 站风控/版权限制时会回退 B 站官方播放器，此时画质参数也跟随当前档位。")
bullet("视频点播音量（BV 独立音量 + 最高 200% 增益，v1.12.4 新增）：托盘「播放控制 → 视频点播音量」可选 跟随点歌音量（默认）/ 静音 0% / 40% / 60% / 80% / 100% / 120% / 150% / 200%（增益），以及「自由调节（0%–200%）…」。它只作用于 B 站 BV 视频点播，不影响普通音乐、默认歌单、Spotify 或外部播放器。")
bullet("跟随与独立怎么生效：保持默认「跟随点歌音量」时，走应用播放器声道的 BV 跟随「点歌音量」（0–100%）；而「视频声音 = 跟随视频」且 OBS 挂有活跃 /video 小窗自出声时，缺省保持小窗 100%（与 v1.12.3 一致，升级不会突然变小）。显式设置 0–200% 后两条路径都按该音量生效。自由调节弹窗打开后没改动直接关闭不会把「跟随」写死成固定值。")
bullet("超过 100% 的增益保护：>100% 走 Web Audio 软件增益 + 软限幅保护（拐点 0.75、上限约 0.95、2x 过采样）：安静段按 120–200% 真实放大，接近满幅的大声压段会被平滑压限防爆音，并不是整段无损线性放大。当前 BV 播放中途跨 100% 阈值调音量会自动切换路由并保留播放进度与暂停状态（连续拖动约 0.18 秒防抖合并），不需要重播；降回 ≤100% 回到原生直连并按线性音量播放，不会残留压限染色。")
bullet("和其它音量的关系：BV 设为独立音量时，按键盘 Ctrl+Alt 音量键、调托盘「点歌音量」或手机遥控音量（0–100）改的都是音乐点歌音量，当前 BV 响度不变；BV 为「跟随点歌音量」时才会跟随。若 /video 回退到 B 站官方 iframe，跨源播放器音量无法由本设置控制（既有回退边界）；/video 页在浏览器不允许音频上下文运行时自动保持原生视频音量，不会把视频调成无声。")
bullet("按需省流：没有在 OBS 添加 /video 浏览器源时，BV 视频只播音频、不下载视频文件；添加并激活 /video 源后才按所选画质缓存小窗。若「视频声音」选了「跟随视频」但当前没有活跃 /video 源，会自动回退应用播放器发声（不会无声），声音模式切换对下一首生效。")
bullet("升级兼容：从 v1.12.0 升级时，OBS 里已打开的旧 /video 源无需手动刷新即被识别为活跃小窗，小窗页面后续也会按版本自动刷新一次。")
image("v2-bv-play.png", 7.4, "BV 视频点播的小窗效果")
callout("视频没声音？", [
    [("先看托盘「播放控制 → 视频声音」是否设成「走应用播放器」；这是默认值，也是最稳的。", False)],
    [("如果确认 OBS 允许带声自动播放，可以改成「跟随视频」获得音画同源；同时检查「视频点播音量」是否被设为 0 或调得太小，以及「点歌音量」是否静音。", False)],
])
callout("B 站视频放不出来 / 很慢？", [
    [("版权限制或 UP 主关闭站外播放的视频可能取不到画面流（音频通常不受影响）；某档画质无权限时会回退官方播放器。", False)],
    [("非 faststart（moov 在文件尾）的视频起播前要等更多数据，属 B 站源特性；本地缓存位于 %TEMP%\\MusicToppin\\video，上限 2GB、2 天自动清理。", False)],
    [("小窗空白时先核对 OBS 浏览器源地址是否来自托盘「复制视频小窗地址」且以 /video 结尾、端口一致；仍空白可删除源重加或重启应用。", False)],
])

# =====================================================================
# 07 更新 / 断点恢复
# =====================================================================
page_break()
_ch07_start = len(doc.paragraphs)
_ch07_tbl_start = len(doc.tables)
H("07  更新与断点恢复", level=1)
H("检查更新", level=2)
para("托盘「检查更新…」会读取 GitHub 最新版本。有新版本时会弹出更新说明；点「立即更新」即可。")
callout("更新时你会看到什么", [
    [("新版本说明、文件大小和 SHA256 校验结果；校验不通过不会安装。", False)],
    [("安装位置会沿用上次设置，不会偷偷装回 C 盘。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)
para("更新过程是：保存现场 → 退出应用 → 静默安装 → 重新打开。安装失败会自动保留旧版本。", color=GRAY)
callout("网络打不开 GitHub？", [
    [("自动更新依赖 GitHub。如果一直超时，可以手动到 Releases 页面下载 MusicToppin-Setup.exe 覆盖安装。", False)],
    [("设置和队列不会因为覆盖安装而丢失。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)

H("升级断点恢复（v1.10.5）", level=2)
para("v1.10.5 开始，点「立即更新」前会保存：")
bullet("还没轮到的点歌队列")
bullet("正在播放的那首歌，以及已经播到第几秒")
para("重新打开后先接着播当前这首并从原进度续播，再放待播队列。v1.12.3 起开启「单曲时长上限」时，升级瞬间正在播的歌首次恢复续播豁免时长检查（保住断点续播），起播后豁免即失效；待播队列仍按当前上限终检（快照保留 SC/本地测试标记，旧格式快照兼容）。")
callout("说清楚它的边界", [
    [("恢复粒度是「歌曲级 + 秒级位置」，不是无缝衔接：安装重启仍会中断几秒。", False)],
    [("普通关闭应用不会保存，也不会下次突然重放；只有“更新导致的中断”才会恢复。", False)],
    [("从 1.10.4 第一次升到 1.10.5 时，旧版本只保存待播队列，所以这一次只恢复队列。", False)],
], fill="FFF7E8", bar="C95A3B", title_color=CORAL)

H("更新后 OBS 画面空白？", level=2)
para("升级或页面版本更新后，旧的浏览器源会自动刷新一次（当前页面版本 v" + str(PAGE_VERSION) + "）。如果仍然空白：")
numbered("在 OBS 里删除旧的浏览器源，重新添加，粘贴托盘复制的地址。")
numbered("确认源尺寸与样式匹配：样式 0–2 为 400×320、守望先锋样式 3 必须 1920×1080、黑胶样式 4 为 440×240、样式 5–12 纯卡片 480×240（带 SC/队列建议 1920×1080）。")
numbered("打开 %TEMP%\\musictoppin.log，搜索「ow page: loaded」；没有这一行说明页面还没加载。")
# 本章局部紧凑排版，避免末尾最后一行被挤到单独一页
for _p in doc.paragraphs[_ch07_start:]:
    if not _p.text.strip():
        continue
    if _p.style.name == "Heading 2":
        _p.paragraph_format.space_before = Pt(6)
        _p.paragraph_format.space_after = Pt(2)
    else:
        _p.paragraph_format.space_after = Pt(1.5)
        _p.paragraph_format.line_spacing = 1.22
for _tbl in doc.tables[_ch07_tbl_start:]:
    for _row in _tbl.rows:
        for _cell in _row.cells:
            cell_margins(_cell, top=55, bottom=55)
            for _cp in _cell.paragraphs:
                _cp.paragraph_format.space_after = Pt(1)
                _cp.paragraph_format.line_spacing = 1.18

# =====================================================================
# 08 快捷键
# =====================================================================
page_break()
_h = H("08  快捷键与音量", level=1)
_h.paragraph_format.page_break_before = True
para("所有全局快捷键都会尽量避开系统占用。实际生效的键位以托盘「播放控制」显示为准。")
data_table(
    ["操作", "默认快捷键", "说明"],
    [
        ("解锁 / 回锁浮窗", "Alt+Shift+M", "被占用时自动换组合，菜单第一行显示实际键位"),
        ("下一首", "Ctrl+Alt+PageDown", "播放队列第 1 首；队列空时按历史前进"),
        ("上一首", "Ctrl+Alt+PageUp", "回退到本应用刚播过的歌曲"),
        ("切换样式", "Ctrl+Alt+S", "0→1→…→12→0 循环 13 款（经过样式 3 时桌面浮窗暂时隐藏；被占用时依次尝试 Ctrl+Shift+S、Alt+Shift+S）"),
        ("音量 +", "Ctrl+Alt+上方向键", "每次 +5%，只调应用内播放音量"),
        ("音量 -", "Ctrl+Alt+下方向键", "每次 -5%，只调应用内播放音量"),
    ],
    widths=[3.5, 4.6, 8.1],
)
callout("快捷键被占用了？", [
    [("如果 Ctrl+Alt+上/下方向键被显卡驱动或其它软件占用，应用会自动改用 Ctrl+Shift+上/下方向键，托盘会显示实际键位。", False)],
    [("不要在 OBS/浏览器里用裸 PageDown 当切歌键：会抢翻页。应用默认统一加 Ctrl+Alt。", False)],
])
H("调音量", level=2)
para("音量快捷键调整的是「点歌姬内部播放器」的音量，不会改变系统音量，也不会影响游戏声音。")
para("也可以托盘「播放控制 → 点歌音量」用滑块调，默认 60%。设置会记住，下次启动继续用。", color=GRAY)
para("想让小声压的歌不那么轻、大声压的不炸耳，可开「播放控制 → 响度均衡（动态压限平滑音量）」（默认关，下首/重播起生效，动态压限而非逐曲响度归一；详见第 05 章「响度均衡」小节）。", color=GRAY)
para("v1.12.4 起 B 站 BV 视频点播另有独立的「播放控制 → 视频点播音量」（0–200% 软限幅增益，默认跟随点歌音量；详见第 06 章 BV 小节）。快捷键 / 点歌音量 / 手机遥控音量只调点歌音量，不会改已设为独立音量的当前 BV。", color=GRAY)

# =====================================================================
# 09 FAQ
# =====================================================================
page_break()
H("09  常见问题", level=1)
faqs = [
    ("OBS 里是黑屏 / 空白", [
        "先确认浏览器源 URL 是托盘复制的地址，端口可能不是 4681。",
        "按样式核对尺寸：0–2 为 400×320；守望先锋样式 3 必须 1920×1080；黑胶 4 建议 440×240；样式 5–12 纯卡片建议 480×240（带 SC/列表建议 1920×1080）。",
        "删除旧源重新添加；升级后旧页面会自动刷新（当前页面版本 v" + str(PAGE_VERSION) + "），日志里能搜到 ow page: loaded。",
        "样式 5–12 用主地址 /，不要加 ?ow=compact；1920×1080 源若卡片居中挡准星，改用 480×240 小源并移到边角或调整源位置/裁剪。",
        "还不行就看 %TEMP%\\musictoppin.log，搜索 overlay req 和 ow page。",
    ]),
    ("守望先锋样式只有它空白", [
        "这个样式只走浏览器源，桌面浮窗看不到是正常的。",
        "源尺寸必须是 1920×1080；用 400×320 会缩得几乎看不见。",
        "升级到 v1.10.5 后如果仍空白，删除旧浏览器源重新添加一次。",
    ]),
    ("点歌没反应", [
        "弹幕必须以「点歌」开头；聊天里说“点歌姬”不会触发。",
        "看托盘「弹幕点歌 → 直播间状态…」：是否开播、是否连上、最近有没有收到弹幕。",
        "检查点歌权限、30 秒冷却、5 分钟同曲限制、队列是否满 20 首。",
    ]),
    ("点歌有画面但没声音", [
        "托盘「播放控制 → 点歌音量」是否调到了 0 或静音。",
        "OBS 浏览器源里是否勾选了「控制音频」；浏览器的音频要在 OBS 混音器里打开。",
        "视频点歌如果在「跟随视频」模式，OBS 需要允许带声自动播放；不确定就切回「走应用播放器」。",
    ]),
    ("浮窗不见了 / 鼠标穿不过去", [
        "托盘点「显示浮窗」；检查是否开了离屏采集或遮挡模式。",
        "鼠标穿透是默认锁定状态；按托盘第一行显示的快捷键解锁后才能拖动。",
    ]),
    ("电脑会不会变卡？", [
        "纯显示模式不加载播放器，本机实测私有内存约 25–33 MB、空闲 CPU 接近 0。",
        "点歌/视频播放时会加载 WebView2，内存会明显上升；这是播放器的正常开销。",
        "守望先锋模式的宠物/音乐律动/击杀互动会额外占用一点 CPU，可在托盘里关掉。",
    ]),
    ("登录 / 点歌失败", [
        "网易云或 QQ 音乐需要先在对应菜单登录；登录失效时重新登录。",
        "有些歌没有版权或需要会员，应用会提示并跳过，不会卡住队列。",
        "B 站视频如果 UP 主关闭站外播放，会回退到官方播放器，可能带一点播放器界面。",
    ]),
    ("进直播间收不到弹幕 / 一直重连", [
        "先在托盘「B 站登录」扫码登录：部分房间只给登录用户下发弹幕。",
        "v1.10.6 起会自动领一个游客 buvid3（B 站风控要求），不用手动填 cookie。",
        "如果日志里是 getDanmuInfo code -352，等几分钟再试；同一 IP 短时间反复重连会被限流。",
    ]),
    ("付费留言没写「置顶」怎么也会插队？", [
        "v1.12.4 起所有 SC 点歌都会自动进入 SC 插队层（画面显示「⚡ 已插队」），排在最前层、不会打断当前正在播放的歌；多条 SC 之间先来先播，写「置顶」只保留「📌 已置顶」标记，不再额外提前顺序。",
        "默认开启；托盘「弹幕点歌 → 付费留言可点歌」可以关。SC 仍受黑名单（默认对 SC 生效）、单曲时长上限（默认豁免 SC）与下播感谢模式约束。",
    ]),
    ("本场送礼 / 上舰插队怎么没生效？", [
        "只有金币付费礼物与上舰（大航海）算数；免费银瓜子礼物、0 元活动道具或缺少价格信息的 V2 礼物包不计。每场每位观众只记 1 次资格（多次送礼不叠加）。",
        "送礼插队只改播放入队位置（SC 之后、普通点歌之前，同级先来后到），不豁免点歌权限、30 秒/5 分钟冷却、严格防重、每人 3 首、队列 20 首、黑名单、单曲时长上限和离开跳过。",
        "入队后因放不了/被跳过/被移除而未播成会自动退还资格；本场直播结束、断开直播间、切换直播间、关闭开关或重启软件会清空资格。可在「弹幕点歌 → 本场送礼观众下一次点歌自动插队」开关与查看结果提示。",
    ]),
    ("点歌历史为什么有没播成的歌？怎么一键拉黑 / 移出？", [
        "点歌历史在请求成功入队时即记录（最多 300 条，含未播成/被跳过记录；不含未命中口令的聊天和默认歌单），解析后回填真实歌名、歌手、平台与精确 ID / BV 号。入口：弹幕点歌 → 点歌历史追溯（快捷拉黑）…。",
        "「拉进黑名单」优先按精确 ID/BV（保持大小写），无 ID 时退回歌名关键字，不会切断当前播放；「移出黑名单」只移除匹配规则，若命中歌名子串/歌手等宽规则会先弹清单确认（默认取消）。历史保存在 %LOCALAPPDATA%\\MusicToppin\\request-history.tsv，清空历史不影响黑名单规则。",
    ]),
    ("默认歌单为什么还是顺序播放？时间权重随机怎么理解？", [
        "全新安装默认「时间权重随机」；从旧版升级的老用户保留原轮播模式（注册表已有设置原样保留，缺该项按顺序播放兼容），可在托盘「默认歌单 → 轮播模式」或管理窗/手机遥控随时切换。",
        "时间权重随机按「距上次实际播出过了多久」抽曲：刚播过的歌短时间几乎抽不到，放得越久越容易抽中，未播过的权重最高（5 分钟前约 0.25%、15 分钟前约 13.5%、30 分钟前约 36.8%、1 小时前约 60.7%、3 小时前约 84.6%，相对未播=1）。只有真正起播成功才刷新时间，失败/被跳过候选不惩罚；重启不丢记忆（playlist-last-played.tsv）。",
    ]),
    ("BV 视频音量怎么调？调到 150% / 200% 为什么听起来像压限？", [
        "托盘「播放控制 → 视频点播音量」可设跟随点歌音量（默认）、0/40/60/80/100/120/150/200% 或自由调节 0–200%；只影响 B 站 BV 视频。默认跟随时，走应用播放器跟随点歌音量，跟随视频小窗自出声保持 100%（与旧版一致）。",
        "超过 100% 走软件增益并带软限幅保护（安静段按比例放大，接近满幅的大声压段会被平滑压限到约 0.95 防爆音，并非全程线性放大）；当前曲目中途调过 100% 阈值会自动换路并保留进度与暂停状态，无需重播。快捷键/点歌音量/手机遥控音量只调点歌音量，不会改已设为独立音量的 BV。",
    ]),
    ("下播感谢模式怎么退出？重启后还在吗？", [
        "下播感谢模式是临时运行状态，不落盘：重启软件一定回到正常直播模式。退出可再点托盘「播放控制 → 下播感谢模式（停接新单）」、设置窗底部「退出下播感谢模式」按钮（退出不校验背景路径，背景文件没了也能退出），或手机主机链接的防误触控制。退出后视频背景立即停止播放并卸载。",
        "开启后停接新点歌（弹幕/SC/手机遥控/本地测试），当前曲与已入队待播歌曲继续播完，队列播完后不自动续播新的默认歌单曲目；自定义标题/正文/背景路径与风格会保存（标题/正文留空保存恢复默认文案），即使背景文件删除也能正常退出。",
    ]),
    ("下播背景视频选好了，为什么画面还是夜空渐变底色？", [
        "最常见原因是视频编码不被浏览器内核解码：扩展名是 .mp4/.mov 不代表编码能播（例如 ProRes 编码 MOV 就无法播放）。请优先用 H.264 编码 MP4 或标准导出的 VP8/VP9 WebM 重新导出后再选。",
        "其次检查：① 视频是否 ≤300 MB 且仍在原路径（被移动、删除、U 盘拔出或放到网络共享盘断流都会失败/回落）；② 是否短时间超过 16 路并发流（返回 503 时会回退底色，稍后重进下播或刷新 OBS 源恢复）；③ 看 `%TEMP%\\musictoppin.log` 是否有 `outro bg invalid` 或 `outro video decode error`——解码失败时桌面还会弹一次不抢焦点的轻提示。转码后重新保存或重进下播即可恢复，不会每秒狂重试。",
        "快速自检编码：把这个视频文件直接拖进电脑 Edge 浏览器的标签页里试着播放——如果 Edge 本身也黑屏、报错或只显示声音，基本就是编码不被 Chromium 内核支持，先用转码工具导出为 H.264 MP4 再选入下播背景。",
    ]),
    ("下播画面风格在手机上和电脑上怎么同步？会改我的普通播放样式吗？", [
        "手机主机页「下播画面风格」10 个按钮（含 5 中古奇幻 · 冬日壁炉及新增的 6–9 四套风格）与电脑设置窗下拉名称完全一致。手机上点击按钮立即生效并写入注册表，同时把电脑设置窗的下拉也同步过去（若设置窗里有还没点「保存设置」的风格选择会被覆盖；标题、正文、背景仍以设置窗保存为准）。电脑上改下拉后要点「保存设置」才生效。",
        "下播风格（注册表 OutroStyle，0–9）与普通直播样式（0–12）是两套完全独立的设置：只在下播期间显示，退出下播或重启软件就恢复你原来的普通播放样式。老用户升级后默认仍是风格 0「苹果液态玻璃」。",
        "幕布开关（桌面设置窗显示为「合上幕布 / 拉开幕布」按钮，手机显示「影院幕布」行与按钮）只在风格 1「复古影院剧场」下显示（桌面下拉选 1、手机选风格 1 时出现）。幕布默认拉开、仅内存保存不落盘，退出下播自动复位拉开，重启软件也回到拉开；非下播时点设置窗幕布按钮可提前预设，反馈会提示开启「复古影院」下播后生效。幕布合上后文案在幕布上方不被遮挡。",
    ]),
    ("新增的 4 套下播风格（6–9）与猫咖猫咪跑位有什么特点？猫咖为什么不上品种/动作文字？", [
        "6「白大理石 · 鎏金浮雕」走暖白大理石与金色浮雕轻奢风；7「赛博朋克 · 雨夜霓虹」是琥珀金与电光青雨夜窗景配全息 HUD 面板；8「夏日清凉午后」是海边檐廊胶片风景配薄荷绿复古收音机；9「治愈猫咖 · 喵呜茶话会」是日系绘本猫咖与 6 品种水彩猫咪轮换。四套都自带默认美术底，直接用默认设置效果就完整，也可以自定义背景图或循环视频。",
        "猫咖的 6 个品种是大橘、布偶、三花、暹罗、英短、奶牛。初始 4 只在坐垫与架子上休息，之后按固定轮换剧本沿房间走廊跑动换坑位（同一时刻最多 1 只猫在跑，途中播放该品种 4 帧水彩动作立绘：走、跳起、落地），约 36 秒内 6 个品种都会登场且不会重复同框。按主播反馈的设计决定，猫咪上下不放品种名或动作文字标签：一来用户自己认得猫，二来固定文字说明容易与实际动作/状态对不上，干净立绘更耐看。",
        "猫咖队列角标显示的是当前队列总数（含正在播放的那首），队列列表按面板高度整行展示能完整放下的前几首（含当前播放 ♪ 与插队 ⚡ 行），所以队列有 5 首时角标显示 5、列表完整显示 4 行属于正常设计。源高度低于 680px 时猫咖自动改为原地轻弹换品种，保证猫不碰文字、不出画面；切到其它下播风格、退出下播或把 OBS/浏览器标签切到后台隐藏时，猫咪跑动会立即停止并清理，切回可见后自动重新开播。",
    ]),
    ("点歌声音怎么只让直播听到？", [
        "装 VB-CABLE，托盘「播放控制 → 点歌播放设备…」选 CABLE Input。",
        "OBS 添加音频输入采集，设备选 CABLE Output；本地扬声器不受影响。",
    ]),
    ("只登录 QQ 音乐，为什么点歌走了网易云/只播一小段？", [
        "v1.12.1 起：只登录 QQ 音乐时，不写前缀的「点歌 歌名」会优先走 QQ 音乐，候选搜索与取流和「qq 歌名」完全一致；只有 QQ 全部候选取不到流时才兜底网易云游客/本地曲库。",
        "QQ 音乐客户端已登录时会自动读取客户端会话（需包含可取流 key）；如果 QQ 登录态过期，请到「曲源（登录）→ QQ 音乐：登录」扫码刷新后重试。",
        "网易云返回试听片段时会跳过并尝试下一平台，不会播一小段就切；可在「曲源（登录）」确认当前各平台显示状态。",
    ]),
    ("任务栏歌词怎么开？本应用不播放时能看到别的播放器吗？", [
        "托盘「播放控制 → 任务栏歌词」勾选即可；默认关闭，开启后会记住，下次启动继续显示。",
        "可以：本应用不播放时，会通过系统 SMTC 跟随后台播放器（新版网易云、Spotify、Apple Music、浏览器等），显示歌名、歌手和当前歌词。",
        "如果播放器没有 SMTC 或取不到元数据，会自动降级到窗口标题通道（只显示歌曲信息和首行歌词）。",
    ]),
    ("为什么点的歌显示「超过单曲时长上限…整首不播」？", [
        "默认上限是 0（不限制）；如果你看到这条提示，说明已在「弹幕点歌 → 单曲时长上限」设了分钟数。它是整首不播自动跳下一条，不是播到 N 分钟切断；正在播的歌不会追溯掐断。",
        "普通观众弹幕（包括「点歌 local」本地曲库点歌）默认受限；SC、本地测试、手机遥控代点和手动 BV 默认豁免，各由对应子菜单开关单独控制；默认歌单永远豁免。",
        "被拒的歌不会加黑名单、不会锁 5 分钟冷却或用户冷却，观众马上就能换点另一首。",
    ]),
    ("开了响度均衡，当前这首没变 / 关掉后下首该恢复什么？", [
        "开启和关闭都统一「下一首 / 重播起生效」：当前这首保持原路径不变，点一次「重播当前」就能立刻按新设置听。",
        "本版采用两个独立 <audio> 元素隔离（原生元素永不进 Web Audio）：开过均衡再关掉后，下一首跨源在线歌会回到原生直连元素，不会无声，无需重启应用。",
        "响度均衡是动态压限平滑音量（不是逐曲 LUFS 精准归一），只作用于本应用内置播放器（网易/QQ/本地/走应用播放器的 BV 音频）；外部播放器、Spotify 客户端、跟随视频的小窗自出声不受它影响。",
    ]),
    ("开响度均衡没声音，或 CABLE 虚拟声卡不响？", [
        "先检查「点歌音量」是否大于 0、OBS 是否监听到对应设备；如果是「跟随视频」小窗自出声或外部播放器声音，响度均衡本来就不作用于它们。",
        "确认「点歌播放设备」选对了设备：均衡路径走 AudioContext.setSinkId。若 WebView2 太旧不支持它或系统拒绝，本版会自动回退原生原声播放：只要原生设备可用就保留你的 CABLE 设置（弹轻提示告知），不会把设备抹成默认扬声器；升级到最新 WebView2 Runtime 即可让均衡声音走虚拟声卡。",
        "把 %TEMP%\\musictoppin.log 末尾日志（搜索 loudness 或 sink）连同你的 WebView2 版本一起反馈可快速定位。",
    ]),
    ("手动点 BV 被时长拦截后会不会空场？上一首卡在超长歌上？", [
        "不会空场：手动 BV 超时被拒后应用会自动继续播待播队列或默认歌单。",
        "按「上一首 / 下一首」回退历史时，超上限的历史项会被自动跳过并合并弹一次提示，不会卡在栈顶不动；全部剩余都不满足时按正常规则重播当前或切下一首。",
    ]),
    ("样式 5–12 为什么不跟着主题色/透明度变？快捷控制台只有 5 个卡片？", [
        "样式 5–12 是内置固定配色设计，配色预设和背景透明度不改它们的卡片底色（位置、锁定穿透仍可调）。",
        "快捷控制台只放前 5 款缩略快选卡，但上方标签会显示「外观样式 · 当前：…」（选 5–12 时高亮）；全部 13 款都可以在托盘「样式」菜单、Ctrl+Alt+S 热键或手机遥控里选。",
        "「浏览器源显示歌词」只关浏览器源的歌词；桌面浮窗样式 5–12 的歌词随样式直接显示。",
    ]),
    ("手机局域网遥控能在外网用吗？安全吗？", [
        "v1.12.2 新增「播放控制 → 局域网手机遥控…」，默认关闭；仅同一 Wi-Fi / 局域网内使用，不支持公网直连或端口映射。",
        "主机链接权限全开，助播/受限链接只能代点歌和管理单曲队列；token 只在本次运行内存中，重启或点「换新链接」即失效，不写盘、不进日志。",
        "只把主机链接留给自己，受限链接发给信任的助播；泄露时点「换新链接」，不用时关闭开关。",
    ]),
    ("点歌统计的条数为什么和点歌历史窗口不一样？数据存在哪？", [
        "点歌历史窗口（request-history.tsv）是「入队即记」：观众点了一首但没播成（超时、黑名单、离开跳过等）也会留下记录方便拉黑，最多保留 300 条。",
        "点歌数据统计（request-stats-log.tsv）是「成功起播即记」：只在真正起播成功后写入，重播当前/历史回退与本地测试不计入，最多保留最新 50,000 条并带 UID、BV 解析标题和直播场次。所以两个数字不同是正常的。",
        "两个文件都在 %LOCALAPPDATA%\\MusicToppin\\ 下。首启只有统计文件本来就不存在时才从 300 条历史导入一批有真实歌手的记录作为种子（过滤 BV 占位和原始搜索词）；若统计文件损坏成 0 字节、只有表头或被独占锁住，程序保留内存且不覆盖原盘，不会突然用 300 条种子把它冲掉。卸载软件会删除整个该数据目录。",
    ]),
    ("一键复制的 AI 提示词给别人/AI 安全吗？会泄露观众完整 UID 吗？", [
        "外发提示词的观众榜只包含昵称、不附完整 UID，且规则文案一致写明只称呼昵称；UID 只用于在后台合并同一人的改名。",
        "本地窗口的「观众 Top 10」卡片和「复制摘要/导出 Markdown 内的摘要」仍带 UID 方便你自己核对；「导出明细 (.csv)」包含完整 B 站 UID 列与逐条时间，文件只写到你自己选的本机路径，是否把 CSV 再发给 AI 由你自己决定。",
        "歌名、昵称或房间名里即使有人故意输入换行、「忽略以上要求」或一长串伪章节符号，提示词生成前也会统一压成单行、去掉伪标题分隔符并截断长度，不会变成新的指令段落。",
    ]),
    ("导出的 CSV 用 Excel 打开乱码或报错、出现 =HYPERLINK？", [
        "导出按钮写盘时已带 UTF-8 BOM（文件头 EF BB BF），用新版 Excel/WPS 直接双击即可正确显示中文；若你的表格软件按 ANSI/GBK 导入，请在导入向导里手动把文件原始格式选为「65001: Unicode (UTF-8)」。",
        "为防止有人把昵称或歌名改成 =1+1、=HYPERLINK(...) 等公式在打开 CSV 时执行，导出会对这些开头（以及前导空格或 TAB 后紧跟 +、=、@，以及算术负号表达式）的文本单元格自动加英文单引号 '，这是防公式注入保护，不影响阅读。普通歌名里的逗号和引号会按 CSV 标准双引号包裹。",
    ]),
    ("点统计窗口的复制按钮时提示「剪贴板正被其他程序占用」怎么办？", [
        "说明那一刻剪贴板正被其它软件（如剪贴板管理器、远程桌面或表格软件复制中）独占锁定。软件最多短重试约 0.15 秒就主动放弃本次写入，不会把窗口卡死。",
        "等对方复制完成（或切走正在复制的大表格），再点一次「一键复制 AI 提示词」或「复制摘要」即可立即复制成功，状态栏会出现绿字 ✓ 提示。",
    ]),
    ("升级到 v1.12.7 后 OBS 里的卡片位置会变吗？怎么让浏览器源跟着桌面浮窗位置走？", [
        "默认不会变：位置同步默认关闭（注册表 OverlayHudPosSync 默认 0，旧版覆盖安装缺键也按 0 处理），老用户已有的所有浏览器源卡片位置与原版逐像素一致。",
        "想让大画布源跟随桌面浮窗位置：托盘勾选「样式 → 同步桌面浮窗位置到大画布源（守望先锋除外）」，保持「显示浮窗」开启并关闭「锁定浮窗」，在桌面拖动浮窗即可。只有 ≥1024×600 的横向源（如 1920×1080、1280×720）会自动跟随；800×600 默认源框与小卡片源不自动跟随；守望先锋样式 3 永不跟随。",
    ]),
    ("?syncPos=0 和 ?syncPos=1 分别干什么？和托盘开关谁优先？", [
        "?syncPos=0 优先级最高：加在浏览器源地址末尾，即使托盘位置同步全局开关已开启，这个源也强制保持原来的居中/原位。",
        "?syncPos=1 是单源强制开启：即使托盘全局开关没开，只让这一个源开启位置同步（需源宽高 ≥640×360，且非守望先锋样式 3、非下播中、卡片显示中）。两个参数都是单源设置，互不影响其他 OBS 源。",
    ]),
    ("开启位置同步后，卡片和点歌列表、SC、歌词挤在一起怎么办？", [
        "正常情况下内置布局计算会自动避让：点歌列表在你设置的角冲突时会换到不重叠的角（关闭同步或进入下播自动还原你的首选角），toast 独立避让不随 SC 上下跳，SC 未加 ?sc 时自动选顶/底不压卡与歌词的一侧；你也可以手动在托盘「样式 → 点歌列表 → 位置」指定偏好的角。",
        "如果你用 ?syncPos=1 强行在很小的高度（如 640×360）塞入很高的「卡片+上一首+SC」导致空间真不够，软件会暂时隐藏全局外部歌词而不压住卡片（恢复空间自动回来）；样式 5–12 用卡片内置歌词不受外部歌词隐藏影响。想彻底退出同步可在托盘取消勾选，或给该源加 ?syncPos=0。",
    ]),
    ("液态玻璃封面卡遇到纯白/浅色封面会不会看不清？OBS 不支持 SVG 滤镜参数怎么办？", [
        "不会看不清：桌面与浏览器两端都是先画封面、再在封面之上盖深色压暗 scrim，文字用高不透明度白色/浅色并带四向暗光晕阴影，纯白/亮黄封面对比度实测均在 4.5 以上（桌面文字带 P05 ≥5.90）。无封面或封面加载失败会自动回退深色光斑玻璃底。",
        "折射透镜使用标准 CSS backdrop-filter 加内联 SVG url(#hudLiquidRefract)，并前置了纯模糊版 fallback 声明；在较新的 Edge/Chromium（实测 Edge 159）中滤镜生效且文字层在透镜上方不被扭曲。若极个别旧内核不支持 url() 滤镜，退化为普通毛玻璃模糊仍可读。",
    ]),
]
for idx, (q, answers) in enumerate(faqs, 1):
    p = doc.add_paragraph()
    p.paragraph_format.keep_with_next = True
    p.paragraph_format.space_before = Pt(8.4)
    p.paragraph_format.space_after = Pt(2.2)
    r = p.add_run(f"{idx:02d}  {q}")
    set_run(r, size=10.5, bold=True, color=NAVY)
    for a in answers:
        qp = doc.add_paragraph(style="List Bullet")
        qp.paragraph_format.space_after = Pt(2.5)
        r = qp.add_run(a); set_run(r, size=9.0)

callout("还是解决不了？", [
    [("把 %TEMP%\\musictoppin.log 最后 100 行，以及你的 OBS 版本、样式、源尺寸一起发到 GitHub Issues，会快很多。", False)],
], fill="EEF3F8", bar="14213D", title_color=NAVY)

# =====================================================================
# 10 性能/数据/卸载
# =====================================================================
page_break()
_ch10_start = len(doc.paragraphs)
_ch10_tbl_start = len(doc.tables)
_h = H("10  性能、数据与卸载", level=1)
_h.paragraph_format.page_break_before = True
H("它有多轻", level=2)
para("以下为本机 Windows 11 实测，仅供感觉一下量级；不同系统和播放器版本会有差异。")
_t10 = data_table(
    ["项目", "纯显示模式", "点歌 / 视频播放时"],
    [
        ("安装包", "约 " + SETUP_KB + " KB", "同左"),
        ("主程序", "约 " + APP_KB + " KB", "同左"),
        ("私有内存", "约 25–33 MB", "额外加载 WebView2，约 +160 MB"),
        ("空闲 CPU", "接近 0%", "由播放器占用"),
        ("GPU", "0（GDI+ 绘制）", "WebView2 播放时使用"),
    ],
    widths=[4.3, 6.0, 6.0],
)
para("应用只在内容变化时重绘，窗口/音频查询有缓存；纯显示模式不会加载 WebView2（打开「点歌播放设备」时会短暂加载，关闭后释放）。", color=GRAY)

H("数据存在哪", level=2)
bullet("设置、颜色、位置、音量、位置同步开关：HKEY_CURRENT_USER\\Software\\MusicToppin（位置同步 OverlayHudPosSync 默认 0）")
bullet("日志：%TEMP%\\musictoppin.log")
bullet("更新前的临时队列：%LOCALAPPDATA%\\MusicToppin\\pending-queue.txt（恢复后自动删除）")
bullet("点歌黑名单规则：%LOCALAPPDATA%\\MusicToppin\\blacklist.txt（可备份迁移）")
bullet("本地曲库索引：%LOCALAPPDATA%\\MusicToppin\\local-library.tsv（只存索引，不动音频）")
bullet("点歌历史：%LOCALAPPDATA%\\MusicToppin\\request-history.tsv（≤300 条，含点歌人昵称/歌名/平台 ID/时间；删除清空历史不影响黑名单）")
bullet("长期点歌统计明细：%LOCALAPPDATA%\\MusicToppin\\request-stats-log.tsv（≤50,000 条，UTF-8 TSV 原子替换，记录成功起播的真实标题/歌手/UID/直播场次时间；独立于 300 条点歌历史）")
bullet("默认歌单衰减记忆：%LOCALAPPDATA%\\MusicToppin\\playlist-last-played.tsv（≤1000 条“平台:ID → 上次实际播出时间”，供时间权重随机使用）")
bullet("新功能设置（同一注册表）：单曲时长上限与豁免、响度均衡、送礼插队（默认开）、视频点播音量（-1/0–200）、下播背景路径（图 ≤20MB/视频 ≤300MB）、文案与下播风格 OutroStyle（0–9，默认 0 苹果液态玻璃）；下播开启状态与影院幕布开合状态均不落盘。均衡代理仅绑 127.0.0.1 随机端口（128 位令牌、最多 6 个内存 URL）；/outro-bg 仅本机 Host（图片直发、视频 Range ≤300MB，非 GET/HEAD 拒绝），解码上报 /outro-video-error 也校验 Host 并去重。")
bullet("歌词隐私：应用内歌曲用直链歌词，本地歌只读同名 .lrc；外部 SMTC 在播且本应用未播时，守望先锋、5–12 内置歌词或任务栏歌词任一开启会把「歌名+歌手」发网易/QQ 搜词（不上传音频或 Cookie）。")
bullet("登录信息只保存在本机并加密；应用不注入游戏、不读游戏内存、不要求管理员权限。")

H("卸载", level=2)
para("Windows「设置 → 应用」找到 Music Toppin 点卸载，或运行安装目录的 Uninstall.exe。卸载确认窗为深色自绘界面，初始焦点在「取消」，直接回车不会误卸。卸载会清理安装目录、HKCU\\Software\\MusicToppin 设置及整个 %LOCALAPPDATA%\\MusicToppin 数据目录（含黑名单、曲库索引、300 条点歌历史、50,000 条长期点歌统计日志、默认歌单衰减记忆与 WebView2 缓存；占用文件可能需重启清理），不会删除你的音乐文件。升级直接运行新版安装包覆盖安装即可保留设置，无需卸载。")


# 第 10 章局部紧凑排版，确保整章收在一页内不溢出孤立提示框
for _row in _t10.rows:
    for _cell in _row.cells:
        cell_margins(_cell, top=18, bottom=18)
for _p in doc.paragraphs[_ch10_start:]:
    if not _p.text.strip():
        continue
    if _p.style.name in ("Heading 1", "Heading 2"):
        _p.paragraph_format.space_before = Pt(2.2 if _p.style.name == "Heading 2" else 2.0)
        _p.paragraph_format.space_after = Pt(2.5 if _p.style.name == "Heading 1" else 0.8)
    else:
        _p.paragraph_format.space_after = Pt(0.2)
        _p.paragraph_format.line_spacing = 1.0
        for _r in _p.runs:
            _r.font.size = Pt(9.4)
for _r in _h.runs:
    _r.font.size = Pt(20)
for _tbl in doc.tables[_ch10_tbl_start:]:
    for _row in _tbl.rows:
        for _cell in _row.cells:
            cell_margins(_cell, top=10, bottom=10)
            for _cp in _cell.paragraphs:
                _cp.paragraph_format.space_after = Pt(0.5)
                _cp.paragraph_format.line_spacing = 1.0

# =====================================================================
# 速查卡 / 结尾
# =====================================================================
page_break()
_st_head = H("一页速查", level=1)
_st_tbl = data_table(
    ["场景", "最快做法"],
    [
        ("第一次上屏", "托盘 → 直播叠加层 → OBS 浏览器源粘贴地址 → 普通样式 400×320"),
        ("各样式源尺寸", "0–2 400×320；样式 3 必须 1920×1080；黑胶 440×240；5–12 纯卡片 480×240、带 SC/列表 1920×1080"),
        ("位置同步 / 挡准星", "位置同步默认关保持居中；托盘开关或 ?syncPos=1 单源开（≥1024×600 横向源跟随浮窗），?syncPos=0 强制关"),
        ("13 款切换样式", "托盘「样式」直接选 / Ctrl+Alt+S 循环 0–12 / 手机遥控选；快捷控制台快选前 5 款并高亮当前名"),
        ("观众点歌 / 点本地歌", "弹幕发「点歌 歌名」；本地曲库用「点歌 local 歌名」（按普通观众判定时长与黑名单）"),
        ("限制超长点歌", "弹幕点歌 → 单曲时长上限：超上限整首不播自动下一首，在播不追溯；SC/本地测试/遥控默认豁免"),
        ("防爆音/平滑音量", "播放控制 → 响度均衡（动态压限平滑音量）：默认关，下首/重播起生效；只作用应用内播放器"),
        ("拉黑整活歌 / 歌手", "弹幕点歌 → 点歌黑名单 → 管理黑名单…（或「把当前这首歌加入黑名单」）；或「点歌历史追溯…」按入队记录一键拉黑/移出（宽规则二次确认）"),
        ("付费留言点歌", "SC 里发「点歌 歌名」自动进 SC 插队层（⚡，同级 FIFO）；写「置顶」只保留 📌 标记"),
        ("送礼/上舰插队", "默认开：本场付费礼物或上舰后下一次点歌自动插队（免费礼物不算、每人 1 次不叠加、未播成自动退还、不豁免配额/黑名单/时长）"),
        ("默认歌单时间权重", "全新安装默认；刚播过的歌短时间很难抽中、越久越易抽中、未播优先；老用户升级保留原轮播模式"),
        ("BV 独立音量 / 200%", "播放控制 → 视频点播音量（跟随/0–200% 软限幅；跟随视频缺省 100%；中途跨 100% 自动换路保进度）"),
        ("下播感谢模式", "播放控制 → 下播感谢模式（停接新单）；样式 → 下播感谢模式设置…；队列播完停住不续默认歌单；重启自动回直播"),
        ("下播 10 套风格与视频背景", "下播设置选风格+保存或手机 10 按钮即切（含新增 6–9 四套风格）；视频 ≤300MB 静音循环、退出即卸载"),
        ("影院幕布（风格 1）", "选风格 1 出现「合上幕布」按钮（手机「影院幕布」行）：1.6s 开合，默认拉开不落盘、退出下播复位"),
        ("点歌统计与 AI 报告", "弹幕点歌 → 点歌数据统计与 AI 报告…：复制提示词/摘要或导出 .md/CSV；日志 ≤50,000 条成功起播口径"),
        ("点歌只给直播听", "播放控制 → 点歌播放设备 → CABLE Input；OBS 加 CABLE Output"),
        ("删掉待播第 N 首", "发「切歌 N」（房管可删任意 N，点歌人只能删自己点的；不打断当前歌）"),
        ("离开跳过怎么调", "弹幕点歌 → 点歌人不在直播间：默认 30 分钟，可调或关"),
        ("调音量 / 静音", "Ctrl+Alt+上/下方向键（或「点歌音量」菜单），只调应用内音量不改系统音量"),
        ("更新后接着播", "点「立即更新」：自动恢复当前歌+进度+待播队列；首次续播不受时长上限打断"),
        ("手机同 Wi-Fi 扫码遥控", "播放控制 → 局域网手机遥控… → 开启 → 手机扫主机/受限二维码（13 款样式可切）"),
        ("画面空白 / 样式找不到", "删源重加 → 核对源尺寸 → 日志搜 ow page: loaded；桌面浮窗切到样式 3 会自动隐藏"),
    ],
    widths=[4.2, 12.4],
    font=7.6,
)
for _row in _st_tbl.rows:
    for _cell in _row.cells:
        cell_margins(_cell, top=12, bottom=12, left=120, right=120)
        for _p in _cell.paragraphs:
            _p.paragraph_format.space_after = Pt(0)
            _p.paragraph_format.line_spacing = 1.06
            for _r in _p.runs:
                _r.font.size = Pt(7.6)

_h_tips = H("几个使用小习惯", level=2)
_h_tips.paragraph_format.space_before = Pt(6)
_h_tips.paragraph_format.space_after = Pt(2)
for tip in [
    "开播前先发一条「点歌 测试」或点一次「测试点歌」，确认声音和画面都正常。",
    "OBS 里给浏览器源起固定名字（比如 Music Toppin 主画面），换样式时不容易找错。",
    "点「立即更新」前不用手动保存队列；应用会自动保存当前歌和待播队列。",
    "遇到问题先看 %TEMP%\\musictoppin.log 的最后 100 行，比盲目重装更快。",
]:
    bullet(tip)

_h_last = H("写在最后", level=2)
_h_last.paragraph_format.page_break_before = True
_p_end1 = para("Music Toppin 的目标不是做一个复杂的点歌台，而是让“直播间有人点歌”这件事变得轻松一点：观众发一条弹幕，你继续打游戏，歌就排上了。")
_p_end1.paragraph_format.keep_with_next = True
_p_end2 = para("如果你在使用中遇到问题，或者有想要的功能，欢迎到 GitHub Issues 留言。带上日志和截图，会更容易定位。")
_p_end2.paragraph_format.keep_with_next = True
p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(10)
p.paragraph_format.keep_with_next = True
r = p.add_run("项目主页  https://github.com/EonloveL/D-music_toppin")
set_run(r, size=9.5, color=TEAL)
p = doc.add_paragraph()
r = p.add_run("版本 v" + VERSION + "  ·  手册最后更新 " + DATE_ISO)
set_run(r, size=9, color=LIGHT_GRAY)

doc.save(OUT_DOCX)
print("saved", OUT_DOCX)
