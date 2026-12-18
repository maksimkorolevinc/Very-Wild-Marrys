import os
import shutil
import docx
from docx.shared import Mm, Pt
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import qn, nsdecls

TEMPLATE_PATH = r"c:\Projects\Very Wild Berries\Docs\Методы оптимизации игровых проектов\Лабораторная 05\Отчёт_ЛР5.docx"
BASE_DIR = r"c:\Projects\Very Wild Berries\Docs\Технологии распространения игрового контента\Практическая 05"
MAT_DIR = os.path.join(BASE_DIR, "Материалы")
OUT_DOCX = os.path.join(BASE_DIR, "ТРИК_ПР5_Королев._М.А._231-336.docx")

W_NS = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"
NS = {"w": W_NS}


def replace_textbox_text(paragraph_el, match_substr, new_text):
    replaced = 0
    for txbx in paragraph_el.findall(".//w:txbxContent", NS):
        for p in txbx.findall("w:p", NS):
            t_nodes = p.findall(".//w:t", NS)
            full = "".join(t.text or "" for t in t_nodes)
            if match_substr in full:
                if t_nodes:
                    t_nodes[0].text = new_text
                    t_nodes[0].set("{http://www.w3.org/XML/1998/namespace}space", "preserve")
                    for extra in t_nodes[1:]:
                        extra.text = ""
                    replaced += 1
    return replaced


def set_cell_shading(cell, fill_hex):
    tcPr = cell._tc.get_or_add_tcPr()
    for old in tcPr.findall(qn("w:shd")):
        tcPr.remove(old)
    tcPr.append(parse_xml(f'<w:shd {nsdecls("w")} w:fill="{fill_hex}"/>'))


def set_cell_margins(cell, top=58, bottom=58, left=90, right=90):
    tcPr = cell._tc.get_or_add_tcPr()
    for old in tcPr.findall(qn("w:tcMar")):
        tcPr.remove(old)
    tcMar = OxmlElement("w:tcMar")
    for side, val in [("top", top), ("bottom", bottom), ("left", left), ("right", right)]:
        node = OxmlElement(f"w:{side}")
        node.set(qn("w:w"), str(val))
        node.set(qn("w:type"), "dxa")
        tcMar.append(node)
    tcPr.append(tcMar)


def set_table_borders(table, color="595959", sz="4"):
    tblPr = table._tbl.tblPr
    for old in tblPr.findall(qn("w:tblBorders")):
        tblPr.remove(old)
    borders = parse_xml(
        f'<w:tblBorders {nsdecls("w")}>'
        f'<w:top w:val="single" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'<w:left w:val="single" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'<w:bottom w:val="single" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'<w:right w:val="single" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'<w:insideH w:val="single" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'<w:insideV w:val="single" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'</w:tblBorders>'
    )
    tblPr.append(borders)


def set_row_cant_split(row):
    trPr = row._tr.get_or_add_trPr()
    if trPr.find(qn("w:cantSplit")) is None:
        trPr.append(OxmlElement("w:cantSplit"))


def set_row_header(row):
    trPr = row._tr.get_or_add_trPr()
    if trPr.find(qn("w:tblHeader")) is None:
        trPr.append(OxmlElement("w:tblHeader"))


def add_heading_main(doc, text):
    p = doc.add_paragraph(text, style="Биг База")
    p.paragraph_format.keep_with_next = True
    return p


def add_heading_sub(doc, text):
    p = doc.add_paragraph(style="База")
    p.paragraph_format.space_before = Pt(10)
    p.paragraph_format.space_after = Pt(4)
    p.paragraph_format.keep_with_next = True
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
    run = p.add_run(text)
    run.bold = True
    run.font.name = "Times New Roman"
    run.font.size = Pt(14)
    return p


def add_body(doc, text, bold_prefix=None, space_after_pt=None):
    p = doc.add_paragraph(style="База")
    if space_after_pt is not None:
        p.paragraph_format.space_after = Pt(space_after_pt)
    if bold_prefix:
        r0 = p.add_run(bold_prefix)
        r0.bold = True
        r0.font.name = "Times New Roman"
        r0.font.size = Pt(14)
    r1 = p.add_run(text)
    r1.font.name = "Times New Roman"
    r1.font.size = Pt(14)
    return p


def add_table_caption(doc, text):
    p = doc.add_paragraph(text, style="Caption")
    p.paragraph_format.space_before = Pt(8)
    p.paragraph_format.space_after = Pt(4)
    p.paragraph_format.keep_with_next = True
    p.alignment = WD_ALIGN_PARAGRAPH.LEFT
    return p


def add_figure(doc, img_path, caption_text, width_mm=164):
    p_img = doc.add_paragraph(style="Normal")
    p_img.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_img.paragraph_format.space_before = Pt(8)
    p_img.paragraph_format.space_after = Pt(3)
    p_img.paragraph_format.keep_with_next = True
    run = p_img.add_run()
    run.add_picture(img_path, width=Mm(width_mm))

    p_cap = doc.add_paragraph(caption_text, style="Caption")
    p_cap.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_cap.paragraph_format.space_before = Pt(2)
    p_cap.paragraph_format.space_after = Pt(8)


def add_styled_table(doc, headers, rows, col_widths_mm, col_aligns=None, font_size_pt=9.3):
    table = doc.add_table(rows=1 + len(rows), cols=len(headers))
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    set_table_borders(table, color="595959", sz="4")

    total_dxa = int(sum(col_widths_mm) * 56.6929)
    tblPr = table._tbl.tblPr
    for old in tblPr.findall(qn("w:tblW")):
        tblPr.remove(old)
    tblW = OxmlElement("w:tblW")
    tblW.set(qn("w:w"), str(total_dxa))
    tblW.set(qn("w:type"), "dxa")
    tblPr.append(tblW)

    for old in tblPr.findall(qn("w:tblLayout")):
        tblPr.remove(old)
    tblLayout = OxmlElement("w:tblLayout")
    tblLayout.set(qn("w:type"), "fixed")
    tblPr.append(tblLayout)

    hdr_row = table.rows[0]
    set_row_header(hdr_row)
    set_row_cant_split(hdr_row)
    for ci, htext in enumerate(headers):
        cell = hdr_row.cells[ci]
        cell.width = Mm(col_widths_mm[ci])
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        set_cell_shading(cell, "EAF0F0")
        set_cell_margins(cell, top=65, bottom=65, left=88, right=88)
        p = cell.paragraphs[0]
        p.style = doc.styles["Normal"]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after = Pt(0)
        p.paragraph_format.line_spacing = 1.08
        r = p.add_run(htext)
        r.bold = True
        r.font.name = "Times New Roman"
        r.font.size = Pt(font_size_pt)

    for ri, rdata in enumerate(rows):
        row = table.rows[ri + 1]
        set_row_cant_split(row)
        for ci, val in enumerate(rdata):
            cell = row.cells[ci]
            cell.width = Mm(col_widths_mm[ci])
            cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
            set_cell_margins(cell, top=55, bottom=55, left=88, right=88)
            is_bold = False
            text_val = val
            if isinstance(val, tuple):
                text_val, is_bold = val
            if is_bold:
                set_cell_shading(cell, "F4F7F7")

            p = cell.paragraphs[0]
            p.style = doc.styles["Normal"]
            align = col_aligns[ci] if (col_aligns and ci < len(col_aligns)) else WD_ALIGN_PARAGRAPH.LEFT
            p.alignment = align
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(0)
            p.paragraph_format.line_spacing = 1.08
            r = p.add_run(str(text_val))
            r.bold = is_bold
            r.font.name = "Times New Roman"
            r.font.size = Pt(font_size_pt)

    sp = doc.add_paragraph(style="Normal")
    sp.paragraph_format.space_before = Pt(0)
    sp.paragraph_format.space_after = Pt(4)
    return table


def build():
    os.makedirs(BASE_DIR, exist_ok=True)
    shutil.copy2(TEMPLATE_PATH, OUT_DOCX)
    doc = docx.Document(OUT_DOCX)

    # Title page replacements
    p0 = doc.paragraphs[0]._element
    p1 = doc.paragraphs[1]._element
    r_date = replace_textbox_text(p0, "18.11.2026", "17.12.2026")
    r_type = replace_textbox_text(p0, "ЛАБОРАТОРНАЯ", "ПРАКТИЧЕСКАЯ РАБОТА № _____")
    r_grp = replace_textbox_text(p0, "231-337", "Выполнил(а): студент(ка) группы 231-336")
    r_topic = replace_textbox_text(p1, "Оптимизация работы", "Исследование потребительского рынка игровых\u00A0приложений")
    r_disc = replace_textbox_text(p1, "Методы оптимизации", "Технологии распространения игрового контента")
    r_num = replace_textbox_text(p1, "5", "5")
    print(f"PR5 Title -> date:{r_date}, type:{r_type}, grp:{r_grp}, topic:{r_topic}, disc:{r_disc}, num:{r_num}")

    body = doc.element.body
    for el in list(body)[2:]:
        if el.tag.split("}")[-1] != "sectPr":
            body.remove(el)

    # ==========================================================================
    # КЛЮЧЕВЫЕ ВЫВОДЫ И МЕТОДОЛОГИЯ
    # ==========================================================================
    add_heading_main(doc, "Ключевые выводы и методология исследования")
    add_body(
        doc,
        "Провести комплексное исследование потребительского рынка игровых приложений в жанре "
        "трёхмерных симуляторов профессий (job-симуляторов) и комедийных песочниц для дипломной "
        "игры Very Wild Marry's (симулятор сотрудника пункта выдачи заказов от первого лица на "
        "Unity 6 / URP) и сформулировать практические рекомендации по продукту и продвижению.",
        bold_prefix="Цель исследования. ",
    )
    add_body(
        doc,
        "1) Категория Simulation остаётся одним из лидеров мировых загрузок (~9,8 млрд установок в "
        "год по данным Sensor Tower), однако массовый сегмент перенасыщен однообразными клонами со "
        "стоковой графикой. Оптимальная точка входа для Very Wild Marry's — пересечение двух "
        "растущих ниш: бытовые ПВЗ-симуляторы в РФ/СНГ (рост ~20–25% в год, низкая качественная "
        "конкуренция) и комедийные 3D job-симуляторы в духе Landfall для международного рынка. "
        "2) Главные «боли» аудитории конкурентов (по отзывам на Supermarket Simulator и Internet "
        "Cafe Simulator) — агрессивная реклама в мобильных клонах, рутина мидгейма и слабая "
        "оптимизация управления. 3) По отчёту GDC 2025–2026 81% разработчиков фокусируются на ПК "
        "при сохранении высокого спроса на мобильную адаптацию, а 42% студий отказываются от "
        "тяжёлого Live-Service в пользу компактных регулярных обновлений.",
        bold_prefix="Краткое резюме (Executive Summary). ",
    )
    add_body(
        doc,
        "Исследование опирается на комбинацию количественных и качественных методов (Лекция 5): "
        "анализ отраслевых отчётов (Sensor Tower State of Gaming, Newzoo, GameAnalytics / Adjust "
        "Benchmarks, GDC State of the Game Industry 2025–2026, RuStore / Mediascope / НАФИ), "
        "мониторинг статистики ПК-референсов (Steam Charts, SteamDB), анализ поискового интереса "
        "(Google Trends), контент-анализ пользовательских отзывов в Steam, Google Play и TapTap, а "
        "также моделирование потребительского поведения через фреймворк Jobs-to-be-Done (JTBD) и "
        "карту эмпатии.",
        bold_prefix="Методология и источники данных. ",
    )

    # ==========================================================================
    # РАЗДЕЛ 1: РЫНОЧНЫЕ НИШИ
    # ==========================================================================
    add_heading_main(doc, "1. Определение целевого сегмента и анализ рыночных ниш")
    add_body(
        doc,
        "Мировой рынок видеоигр превысил отметку $200 млрд (Newzoo, 2025–2026), из которых более "
        "половины приходится на мобильный сегмент (~$82 млрд потребительских трат в сторах по "
        "Sensor Tower). Российский игровой рынок оценивается в 200–230 млрд ₽ при ежегодном росте "
        "мобильного направления на 20–30%. Для позиционирования Very Wild Marry's выделены и "
        "сравнены четыре смежные рыночные ниши (Таблица 1, Рисунок 1).",
    )

    add_table_caption(doc, "Таблица 1. Сравнительный анализ потенциальных рыночных ниш для Very Wild Marry's")
    add_styled_table(
        doc,
        ["Рыночная ниша", "Масштаб и темп роста", "Демография ЦА", "Конкуренция и тренд"],
        [
            [
                "1. Бытовые / ПВЗ-симуляторы (РФ и СНГ)",
                "Локальный сегмент РФ ~200–230 млрд ₽ (весь рынок); рост моб. ниши +20–25% в год; MAU RuStore > 68–73 млн",
                "16–35 лет, 55% М / 45% Ж, активные пользователи маркетплейсов",
                "Низкая качественная конкуренция (3,8/10); взрывной интерес к «жизненным» сеттингам",
            ],
            [
                "2. Комедийные 3D-симуляторы профессий (Job-Sim)",
                "Глобальный сегмент Simulation ~9,8 млрд загрузок/год; рост поджанра +16–18% на волне хитов Steam",
                "16–30 лет, 65% М / 35% Ж, игроки ПК и гибридказуальных моб. игр",
                "Умеренно высокая (6,2/10); смещение от реализма к юмору и внезапным событиям",
            ],
            [
                "3. Физические инди-песочницы и стрим-комедии",
                "Быстрорастущая инди-волна (Content Warning, PEAK, TABS); рост вирусного видеоспроса +15–16%",
                "14–25 лет, 70% М / 30% Ж, зрители Twitch, YouTube Shorts, VK Клипов",
                "Средняя (5,5/10); высокий K-factor за счёт смешных клипов и физики рэгдолла",
            ],
            [
                "4. Гибридказуальные тайкуны магазинов (Idle/Arcade)",
                "Крупный зрелый рынок с высоким оборотом рекламы; темп роста замедлился до +10–11%",
                "18–40 лет, 50% М / 50% Ж, массовая казуальная аудитория",
                "Очень высокая (8,9/10); доминируют крупные издатели с высокими CPI",
            ],
        ],
        col_widths_mm=[38, 46, 38, 48],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.0,
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pr5_niches_chart.png"),
        "Рисунок 1. Интегральная оценка и позиционирование рыночных ниш для Very Wild Marry's",
        width_mm=164,
    )

    add_body(
        doc,
        "Наивысшую привлекательность (8,7–9,1 из 10) даёт гибридное позиционирование на стыке "
        "ниш 1, 2 и 3: локально узнаваемый сеттинг пункта выдачи заказов обеспечивает быстрый "
        "органический старт в РФ/СНГ, а выразительный low-poly / toon-стиль и физический юмор "
        "открывают дорогу на международный рынок job-симуляторов, избегая прямой ценовой войны "
        "в перегретом сегменте классических idle-тайкунов.",
    )

    # ==========================================================================
    # РАЗДЕЛ 2: ГЛУБОКИЙ АНАЛИЗ 2 КОНКУРЕНТОВ + SWOT
    # ==========================================================================
    add_heading_main(doc, "2. Глубокий анализ прямых конкурентов")
    add_body(
        doc,
        "Для детального бенчмаркинга отобраны два ключевых конкурента, определяющих ожидания "
        "аудитории в сегменте 3D-симуляторов работы от первого лица: Supermarket Simulator "
        "(Nokta Games — эталон жанра на ПК и прототип десятков мобильных клонов вроде Supermarket "
        "Manager Simulator) и Internet Cafe Simulator (Cheesecake Dev — кроссплатформенный "
        "симулятор с криминальными и комедийными событиями на ПК и мобильных платформах). "
        "Отраслевые ориентиры удержания и монетизации сопоставлены с бенчмарками GameAnalytics "
        "и Adjust для жанра Simulation (медиана D1 — 20–24%, D7 — 3,5–5%, D30 — 0,7–1,2%, "
        "длина сессии — 4–6 мин для казуальных и 8–12 мин для глубоких симуляторов).",
    )

    add_table_caption(doc, "Таблица 2. Бенчмаркинг двух прямых конкурентов Very Wild Marry's")
    add_styled_table(
        doc,
        ["Параметр анализа", "Конкурент 1: Supermarket Simulator\n(ПК-эталон + моб. аналоги)", "Конкурент 2: Internet Cafe Simulator\n(ПК + моб. версии Android/iOS)"],
        [
            [
                "Охват и рейтинги (открытые данные)",
                "Steam: > 84 000 отзывов (~92% положительных, Very Positive), пик онлайна 51 363 игроков (SteamDB), стабильно 2 000–5 500/день; моб. клоны — десятки млн установок",
                "Миллионы загрузок на Android (Google Play / TapTap); средний рейтинг мобильных версий 3,8–4,3★ (TapTap ~7,6/10)",
            ],
            [
                "Модель монетизации",
                "На ПК — премиум (Buy-to-Play); на мобайле — агрессивная F2P (частые interstitial-ролики + rewarded + «No Ads» $2,99–5,99)",
                "На ПК — премиум; на мобайле — F2P с баннерами, межстраничной и вознаграждаемой рекламой, платное отключение рекламы",
            ],
            [
                "Удержание (Retention, оценка по бенчмаркам)",
                "На мобайле: D1 ~28–32% (P75 за счёт узнаваемого цикла), D7 ~7–9%, D30 ~1,5–2,5%; спад после 5–7 дня из-за рутины",
                "На мобайле: D1 ~22–26%, D7 ~5–7%, D30 ~1–2%; удержание снижают баги камеры и оптимизация на бюджетных Android",
            ],
            [
                "Вовлечённость (сессии)",
                "Длина сессии 8–12 мин (1–2 рабочих дня в игре), 2–3 запуска в день",
                "Длина сессии 6–10 мин, 2–3 запуска в день; всплески интереса при появлении воров и событий",
            ],
            [
                "Маркетинг и ASO",
                "Вирусная волна YouTube/Twitch; на мобайле — массовый UA в TikTok, Playable Ads, жёсткая борьба за ключ «Supermarket Simulator»",
                "Органический переток аудитории с ПК-стримов и бренд-поиска; минимальный платный UA",
            ],
            [
                "Основные жалобы из отзывов игроков",
                "Монотонная рутина в середине игры, стоковый реалистичный визуал без харизмы, переизбыток принудительной рекламы в моб. клонах",
                "Просадки FPS и баги мобильного порта, неудобная чувствительность камеры, устаревшая графика и частые рекламные паузы",
            ],
        ],
        col_widths_mm=[34, 68, 68],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.0,
    )

    add_table_caption(doc, "Таблица 3. SWOT-анализ конкурента 1 — Supermarket Simulator (и мобильные аналоги)")
    add_styled_table(
        doc,
        ["Сильные стороны (Strengths)", "Слабые стороны (Weaknesses)"],
        [
            [
                "1. Проверенный и интуитивно понятный игровой цикл от 1-го лица (приёмка → выкладка → касса).\n"
                "2. Огромный органический спрос и 92% положительных отзывов на ПК (пик > 51 тыс. игроков).\n"
                "3. Высокая адаптивность к коротким роликам в TikTok и YouTube Shorts.",
                "1. Отсутствие яркого авторского арт-стиля (типовые ассеты из Asset Store).\n"
                "2. Слабый юмор и нехватка неожиданных кризисных событий — быстрое ощущение рутины.\n"
                "3. Агрессивная межстраничная реклама в мобильных клонах вызывает волну 1★ отзывов.",
            ],
        ],
        col_widths_mm=[85, 85],
        font_size_pt=9.2,
    )
    add_styled_table(
        doc,
        ["Возможности (Opportunities)", "Угрозы (Threats)"],
        [
            [
                "1. Расширение за счёт кооператива и официальных мобильных версий.\n"
                "2. Высокий интерес стримеров к модификациям и челленджам.\n"
                "3. Кросс-продажи тематических DLC (пекарня, склад, доставка).",
                "1. Перенасыщение сторов десятками однотипных клонов, размывающих бренд.\n"
                "2. Усталость игроков от «сухого» симулятора выкладки полок.\n"
                "3. Переток аудитории в более хаотичные и стилизованные комедийные симуляторы.",
            ],
        ],
        col_widths_mm=[85, 85],
        font_size_pt=9.2,
    )

    add_table_caption(doc, "Таблица 4. SWOT-анализ конкурента 2 — Internet Cafe Simulator (мобильный и ПК сегменты)")
    add_styled_table(
        doc,
        ["Сильные стороны (Strengths)", "Слабые стороны (Weaknesses)"],
        [
            [
                "1. Удачное сочетание менеджмента с юмором, ворами, драками и абсурдными гостями.\n"
                "2. Миллионная база установок на Android и узнаваемое имя у аудитории YouTube.\n"
                "3. Выраженная прогрессия и кастомизация зала.",
                "1. Слабая техническая оптимизация мобильных версий и неудобное сенсорное управление камерой.\n"
                "2. Устаревшая 3D-графика и неравномерный визуальный стиль моделей.\n"
                "3. Навязчивая рекламная нагрузка в бесплатных мобильных сборках.",
            ],
        ],
        col_widths_mm=[85, 85],
        font_size_pt=9.2,
    )
    add_styled_table(
        doc,
        ["Возможности (Opportunities)", "Угрозы (Threats)"],
        [
            [
                "1. Выпуск сиквелов и спин-оффов в смежных городских профессиях.\n"
                "2. Повторные волны популярности через ретро-стримы и обзоры.\n"
                "3. Переход на более мягкую гибридную монетизацию для роста оценки в сторах.",
                "1. Уход игроков к современным проектам на Unity 6 / UE5 с чистым toon-визуалом.\n"
                "2. Потеря позиций в топах из-за низкого рейтинга (3,8★) и жалоб на баги.\n"
                "3. Рост ожиданий аудитории к качеству UX и локализации.",
            ],
        ],
        col_widths_mm=[85, 85],
        font_size_pt=9.2,
    )

    # ==========================================================================
    # РАЗДЕЛ 3: ПОТРЕБИТЕЛЬСКОЕ ПОВЕДЕНИЕ И КАРТА ЭМПАТИИ
    # ==========================================================================
    add_heading_main(doc, "3. Исследование потребительского поведения и карта эмпатии")
    add_body(
        doc,
        "Анализ поискового интереса (Google Trends) и обсуждений в игровых сообществах (DTF, "
        "VK, Reddit, отзывы Google Play и Steam) подтверждает устойчивый спрос на запросы "
        "«симулятор ПВЗ», «симулятор магазина», «supermarket simulator» и «funny job simulator» "
        "с пиками в периоды выхода вирусных стримов. Согласно концепции Jobs-to-be-Done (JTBD), "
        "целевые игроки «нанимают» Very Wild Marry's для выполнения трёх ключевых «работ»: "
        "1) быстрая эмоциональная разгрузка и смех за 7–10 минут смены; 2) получение комичного "
        "взгляда «по ту сторону стойки» хорошо знакомого бытового явления (ПВЗ, возвраты, "
        "примерочные); 3) генерация ярких курьёзных моментов для обмена с друзьями и публикации "
        "коротких клипов.",
    )
    add_body(
        doc,
        "На основе качественного разбора отзывов конкурентов и портрета ядра аудитории (молодёжь "
        "16–25 лет) составлена карта эмпатии типового игрока (Рисунок 2). Критический UX-инсайт: "
        "положительное восприятие игры формируется в первые 2–3 минуты — если управление камерой "
        "и подбором коробок ощущается плавным, а первое комическое событие (свинья, возврат или "
        "вор) происходит быстро, игрок прощает инди-масштаб и возвращается на следующий день.",
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pr5_empathy_map.png"),
        "Рисунок 2. Карта эмпатии (JTBD-профиль) целевого игрока Very Wild Marry's",
        width_mm=164,
    )

    # ==========================================================================
    # РАЗДЕЛ 4: ТРЕНДЫ И ТЕХНОЛОГИИ (GDC 2025–2026)
    # ==========================================================================
    add_heading_main(doc, "4. Анализ трендов и технологий игровой индустрии")
    add_body(
        doc,
        "По данным ежегодного исследования GDC State of the Game Industry (отчёты 2025 и 2026 "
        "годов), рынок разработки характеризуется четырьмя выраженными структурными сдвигами: "
        "уверенным доминированием ПК-разработки (81% студий в 2026 г.) при росте интереса к "
        "портативным ПК уровня Steam Deck (32%); ростом практического применения инструментов "
        "генеративного ИИ до 40% специалистов при одновременном негативном отношении 55% "
        "разработчиков к ИИ-генерации лицевого арта; охлаждением инди-студий к тяжёлой модели "
        "Live-Service (42% не планируют делать игры-сервисы); а также ростом требований к "
        "доступности (Accessibility) и кроссплатформенной преемственности (Рисунок 3, Таблица 5).",
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pr5_trends_chart.png"),
        "Рисунок 3. Ключевые индикаторы отчётов GDC 2025–2026 и их значение для Very Wild Marry's",
        width_mm=164,
    )

    add_table_caption(doc, "Таблица 5. Оценка релевантности технологических трендов для Very Wild Marry's")
    add_styled_table(
        doc,
        ["Тренд / технология", "Состояние в индустрии (2025–2026)", "Применимость в Very Wild Marry's", "Приоритет"],
        [
            [
                "Cross-platform\n(PC + Mobile + Steam Deck)",
                "81% разработчиков на ПК, 32% на Steam Deck (GDC 2026); мобайл даёт > 50% мировой выручки",
                "В проекте уже разделены PC_Renderer и Mobile_Renderer (Unity 6 URP); адаптация HUD под тач и геймпад откроет оба рынка",
                ("Высокий", True),
            ],
            [
                "Лёгкий модульный LiveOps",
                "42% студий уходят от тяжёлого Live-Service, выбирая компактные контентные обновления",
                "Использование ScriptableObject (новые клиенты, предметы, мировые ивенты) позволяет выпускать патчи раз в 3–4 недели без бэкенда",
                ("Высокий", True),
            ],
            [
                "Accessibility (доступность UX)",
                "Стандарт качества сторов и Steam: масштабируемый шрифт, субтитры, настройка чувствительности",
                "Уже есть TextMeshPro, настройки чувствительности, громкости и RU/EN; добавить подсказки и режим комфортной камеры",
                ("Высокий", True),
            ],
            [
                "Generative AI (внутренний пайплайн)",
                "40% применяют в коде/QA/прототипах, но 55% против GenAI в финальном арте (GDC 2026)",
                "Применять только для рутины (проверка локализации, анализ отзывов, тесты), сохраняя 100% ручной low-poly/toon стиль",
                "Средний",
            ],
            [
                "Cloud Gaming / Web3",
                "Облачный стриминг растёт для тяжёлых AAA; Web3 остаётся узконишевым сегментом",
                "Для лёгкой low-poly игры (< 300 МБ) облачный стриминг и Web3 избыточны и несут лишние риски модерации сторов",
                "Низкий\n(не внедрять)",
            ],
        ],
        col_widths_mm=[34, 48, 64, 24],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.CENTER],
        font_size_pt=9.0,
    )

    # ==========================================================================
    # РАЗДЕЛ 5: ПРАКТИЧЕСКИЕ РЕКОМЕНДАЦИИ И ЗАКЛЮЧЕНИЕ
    # ==========================================================================
    add_heading_main(doc, "5. Практические рекомендации (Actionable Insights)")
    add_body(
        doc,
        "Каждый аналитический вывод исследования переведён в конкретное продуктовое или "
        "маркетинговое действие для развития Very Wild Marry's с измеримым ожидаемым эффектом "
        "(Таблица 6).",
    )

    add_table_caption(doc, "Таблица 6. План практических рекомендаций по итогам рыночного исследования")
    add_styled_table(
        doc,
        ["Направление", "Инсайт исследования", "Конкретное действие для Very Wild Marry's", "Ожидаемый эффект"],
        [
            [
                "Геймплей и темп первых 3 минут",
                "Провал D1 в симуляторах связан с затянутым обучением и скучным стартом (GameAnalytics)",
                "Сделать интерактивный 60-секундный туториал прямо у стойки и запускать первое смешное событие (свинья/возврат) уже на 2-й минуте",
                "Рост D1 Retention до целевых ≥ 35% (выше медианы 20–24%)",
            ],
            [
                "Монетизация и UX без негатива",
                "Главная причина 1★ у конкурентов — принудительные ролики посреди действия",
                "Отказаться от рекламы во время смены; использовать только добровольные Rewarded Video и пакет «No Ads» за 249–399 ₽",
                "Средний рейтинг ≥ 4,5★ и конверсия в платящих ≥ 2,5%",
            ],
            [
                "Мобильный UX и FPS",
                "Критика Internet Cafe Simulator на Android — дёрганая камера и лаги",
                "Оптимизировать Mobile_Renderer под 60 FPS на бюджетных Android, добавить настраиваемую чувствительность и автонаведение подбора",
                "Снижение оттока первых 5 минут на 15–20%",
            ],
            [
                "Виральность и маркетинг",
                "Физический юмор и бытовые мемы ПВЗ дают органический охват в Shorts и VK Клипах",
                "Добавить быструю кнопку скриншота/рекорда смены и строить креативы вокруг контраста «выдача посылки vs внезапный хаос»",
                "Доля органического и вирального трафика ≥ 50% установок",
            ],
            [
                "Контент-поддержка (Лёгкий LiveOps)",
                "42% студий избегают тяжёлого Live-Service; игроки любят голосовать за обновления",
                "Выпускать раз в месяц компактный патч (1 новый тип клиента или мировой ивент) по итогам опроса в сообществе VK/Telegram",
                "Удержание D7 ≥ 12% и D30 ≥ 4% (верхний квартиль P75)",
            ],
        ],
        col_widths_mm=[30, 44, 58, 38],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.0,
    )

    add_heading_main(doc, "Заключение")
    add_body(
        doc,
        "Проведённое исследование потребительского рынка подтвердило коммерческую и "
        "аудиторную перспективность игры Very Wild Marry's. Сочетание узнаваемого бытового "
        "сеттинга ПВЗ, выразительного ручного low-poly / toon-стиля и динамичных комических "
        "событий позволяет проекту избежать прямой конкуренции с перенасыщенными idle-тайкунами "
        "и устранить ключевые недостатки прямых аналогов (Supermarket Simulator и Internet Cafe "
        "Simulator) — рутинность мидгейма, стоковую графику и агрессивную рекламу.",
    )
    add_body(
        doc,
        "Сформированный профиль целевого игрока (JTBD и карта эмпатии), учёт трендов GDC "
        "2025–2026 (кроссплатформенность ПК + Mobile, лёгкий модульный LiveOps, доступность UX "
        "и ручная стилизация) и матрица практических рекомендаций задают чёткую основу для "
        "следующего этапа — оценки рисков и финансовой эффективности продвижения проекта.",
    )

    add_heading_main(doc, "Список использованных источников")
    sources = [
        "1. Лекция 5. Исследование потребительского рынка игровых приложений: учебно-методические материалы курса СДО Московского Политеха, 2026.",
        "2. Game Developers Conference (GDC). State of the Game Industry 2025 & 2026 Reports — gdconf.com.",
        "3. GameAnalytics & Adjust. Mobile & PC Gaming Benchmarks 2025–2026 (Retention, Session Length, Monetization).",
        "4. Sensor Tower & Newzoo. State of Gaming / Global Games Market Report 2025–2026; открытая статистика SteamDB / SteamCharts и RuStore / Mediascope.",
        "5. Проектная документация Very Wild Marry's (GDD.docx, GameDesign.md, LandfallVisualResearch.md).",
    ]
    for s in sources:
        add_body(doc, s, space_after_pt=2)

    doc.save(OUT_DOCX)
    print(f"Saved PR5 DOCX: {OUT_DOCX}")


if __name__ == "__main__":
    build()
