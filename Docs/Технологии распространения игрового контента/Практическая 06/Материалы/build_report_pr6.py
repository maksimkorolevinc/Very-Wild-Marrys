import os
import shutil
import docx
from docx.shared import Mm, Pt
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import qn, nsdecls

TEMPLATE_PATH = r"c:\Projects\Very Wild Berries\Docs\Методы оптимизации игровых проектов\Лабораторная 05\Отчёт_ЛР5.docx"
BASE_DIR = r"c:\Projects\Very Wild Berries\Docs\Технологии распространения игрового контента\Практическая 06"
MAT_DIR = os.path.join(BASE_DIR, "Материалы")
OUT_DOCX = os.path.join(BASE_DIR, "ТРИК_ПР6_Королев._М.А._231-336.docx")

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


def set_cell_margins(cell, top=58, bottom=58, left=88, right=88):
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


def add_styled_table(doc, headers, rows, col_widths_mm, col_aligns=None, font_size_pt=9.2):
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
        set_cell_margins(cell, top=62, bottom=62, left=85, right=85)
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
            set_cell_margins(cell, top=52, bottom=52, left=85, right=85)
            is_bold = False
            tint = None
            text_val = val
            if isinstance(val, tuple):
                text_val = val[0]
                is_bold = val[1]
                if len(val) > 2:
                    tint = val[2]
            if tint:
                set_cell_shading(cell, tint)
            elif is_bold:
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
    r_topic = replace_textbox_text(p1, "Оптимизация работы", "Оценка рисков и эффективности продвижения игрового\u00A0контента")
    r_disc = replace_textbox_text(p1, "Методы оптимизации", "Технологии распространения игрового контента")
    r_num = replace_textbox_text(p1, "5", "6")
    print(f"PR6 Title -> date:{r_date}, type:{r_type}, grp:{r_grp}, topic:{r_topic}, disc:{r_disc}, num:{r_num}")

    body = doc.element.body
    for el in list(body)[2:]:
        if el.tag.split("}")[-1] != "sectPr":
            body.remove(el)

    # ==========================================================================
    # ЦЕЛЬ РАБОТЫ
    # ==========================================================================
    add_heading_main(doc, "Цель работы и исходные параметры оценки")
    add_body(
        doc,
        "Провести систематическую оценку рисков запуска и продвижения игрового проекта Very Wild "
        "Marry's, спроектировать систему отслеживания ключевых метрик эффективности (Retention, "
        "Session Length, CPI, ARPU, LTV, Conversion Rate), выполнить сценарный расчёт возврата "
        "инвестиций (ROI) и точки безубыточности, а также разработать план управления критичными "
        "рисками.",
        bold_prefix="Цель работы. ",
    )
    add_body(
        doc,
        "Расчёты согласованы с комплексным планом продвижения (Практическая работа № 1) и "
        "результатами рыночного исследования (Практическая работа № 5): объект — гибридказуальная "
        "F2P-версия симулятора ПВЗ Very Wild Marry's с первичным запуском в РФ/СНГ (RuStore, "
        "Google Play) и последующим масштабированием в США; бюджет продвижения на 3 месяца — "
        "300 000 ₽; дополнительные затраты на подготовку мобильного релиза, SDK, локализацию и "
        "тестирование — 100 000 ₽ (совокупные инвестиции проекта — 400 000 ₽); горизонт оценки "
        "доходов и ROI — 6 месяцев с момента запуска.",
        bold_prefix="Базовые допущения. ",
    )

    # ==========================================================================
    # РАЗДЕЛ 1: КАРТА РИСКОВ
    # ==========================================================================
    add_heading_main(doc, "1. Идентификация и оценка рисков проекта")
    add_body(
        doc,
        "В соответствии с методикой управления рисками (Лекция 6) идентифицированы 12 ключевых "
        "рисков Very Wild Marry's по шести категориям. Для каждого риска оценена вероятность "
        "наступления P (1–5) и степень влияния на цели проекта I (1–5). Интегральный балл P × I "
        "позволил выделить три критичных риска (правило Парето 80/20), на которых концентрируется "
        "основное внимание команды: R1 (20 баллов), R2 (20 баллов) и R3 (16 баллов) (Таблица 1, Рисунок 1).",
    )

    add_table_caption(doc, "Таблица 1. Карта рисков игрового проекта Very Wild Marry's (R1–R12)")
    add_styled_table(
        doc,
        ["Код", "Категория", "Описание риска", "P", "I", "P×I", "Уровень"],
        [
            [("R1", True, "FDE2E2"), "Продуктовый / UX", "Низкое удержание D1/D7 из-за неудобного сенсорного FPS-управления (бросок, сканер, терминал)", "4", "5", ("20", True, "FDE2E2"), ("Критический", True, "FDE2E2")],
            [("R2", True, "FDE2E2"), "Юридический / Сторы", "Претензии к визуальному сходству бренда ПВЗ или отклонение билда модерацией (дробовик/алкоголь)", "4", "5", ("20", True, "FDE2E2"), ("Критический", True, "FDE2E2")],
            [("R3", True, "FDE2E2"), "Маркетинговый", "Рост платного CPI выше 50 ₽ в РФ / $1,8 в США и недобор органического охвата", "4", "4", ("16", True, "FDE2E2"), ("Критический", True, "FDE2E2")],
            ["R4", "Технический", "Просадки FPS и вылеты по памяти на бюджетных Android-смартфонах", "3", "4", "12", "Средний"],
            ["R5", "Организационный", "Срыв сроков релизной недели или перерасход бюджета малой инди-команды", "3", "4", "12", "Средний"],
            ["R6", "Рыночный", "Быстрое появление дешёвых клонов ПВЗ-симулятора после вирального успеха", "4", "3", "12", "Средний"],
            ["R7", "Монетизация", "Низкая конверсия в IAP (< 1,5%) из-за платёжных ограничений на iOS в РФ", "3", "3", "9", "Средний"],
            ["R8", "Маркетинговый", "Быстрое выгорание рекламных видеокреативов в VK Рекламе и РСЯ", "3", "3", "9", "Средний"],
            ["R9", "Технический / SDK", "Сбои интеграции биллинга RuStore Pay или рекламной медиации", "2", "4", "8", "Средний"],
            ["R10", "Продуктовый", "Негативные отзывы на резкий скачок сложности (ограбления, потеря репутации)", "3", "2", "6", "Низкий"],
            ["R11", "Локализация", "Ошибки культурной адаптации и кириллические артефакты при запуске в США", "2", "3", "6", "Низкий"],
            ["R12", "Рыночный", "Охлаждение интереса аудитории к жанру job-симуляторов до завершения кампании", "2", "2", "4", "Низкий"],
        ],
        col_widths_mm=[13, 28, 77, 9, 9, 12, 22],
        col_aligns=[
            WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT,
            WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER,
        ],
        font_size_pt=8.7,
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pr6_risk_matrix.png"),
        "Рисунок 1. Матрица рисков Very Wild Marry's по координатам «Вероятность × Влияние» (выделены Топ-3 критичных риска)",
        width_mm=164,
    )

    # ==========================================================================
    # РАЗДЕЛ 2: КЛЮЧЕВЫЕ МЕТРИКИ И ДАШБОРД
    # ==========================================================================
    add_heading_main(doc, "2. Система ключевых метрик эффективности и дашборд")
    add_body(
        doc,
        "Для объективной оценки хода продвижения и сравнения плановых показателей с фактическими "
        "(Лекция 6) сформирована система из семи взаимосвязанных KPI, покрывающих всю воронку "
        "жизненного цикла игрока: привлечение (CPI), вовлечённость (Session Length), удержание "
        "(D1/D7 Retention), монетизацию (Conversion Rate, ARPU/LTV) и качество продукта (рейтинг "
        "в сторах). Сбор событий реализуется через бесплатные уровни AppMetrica (приоритет для "
        "РФ/RuStore) и Google Analytics for Firebase (для глобального рынка), а сводная аналитика "
        "агрегируется в едином дашборде Google Sheets / Looker Studio (Таблица 2, Рисунок 2).",
    )

    add_table_caption(doc, "Таблица 2. Ключевые показатели эффективности (KPI) и регламент отслеживания")
    add_styled_table(
        doc,
        ["Метрика", "Что измеряет", "Бенчмарк рынка", "Цель проекта", "Инструмент и частота"],
        [
            ["Day 1 Retention", "Доля игроков, вернувшихся на следующий день после установки", "20–24% (медиана Simulation)", "≥ 35%", "AppMetrica / Firebase — ежедневно"],
            ["Day 7 Retention", "Устойчивость интереса и глубины игрового цикла через неделю", "3,5–5% (P75: 8–11%)", "≥ 12%", "AppMetrica / Firebase — еженедельно"],
            ["Session Length", "Средняя длительность одной игровой сессии (1–2 смены)", "4–6 мин (глубокие: 8–12)", "7–10 мин", "AppMetrica / Firebase — ежедневно"],
            ["Blended CPI", "Усреднённая стоимость привлечения одной установки (платные + органика)", "35–60 ₽ (РФ) / $1,5+ (США)", "≤ 25 ₽ (платн. ≤ 48 ₽)", "VK Ads, RuStore Console, AppMetrica — ежедневно"],
            ["Conversion Rate", "Доля игроков, совершивших хотя бы одну IAP-покупку («No Ads», скины)", "1,5–2,5% (Simulation)", "≥ 2,5%", "RuStore Pay / Play Console — еженедельно"],
            ["LTV (6 мес.) / ARPU", "Суммарный доход с одного игрока за 6 мес. (Rewarded Ads + IAP)", "ARPDAU $0,02–0,08", "≥ 48 ₽ (ARPU/мес ≥ 24 ₽)", "Сводная модель Google Sheets — еженедельно"],
            ["Рейтинг в сторах", "Средняя пользовательская оценка и доля критических отзывов", "4,0–4,3★ у аналогов", "≥ 4,5★ (краши < 1%)", "RuStore / Google Play Console — ежедневно"],
        ],
        col_widths_mm=[28, 48, 30, 28, 36],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=8.7,
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pr6_kpi_dashboard.png"),
        "Рисунок 2. Макет дашборда мониторинга KPI, целевой кривой удержания и структуры LTV Very Wild Marry's",
        width_mm=164,
    )

    # ==========================================================================
    # РАЗДЕЛ 3: РАСЧЁТ ROI И ТОЧКИ БЕЗУБЫТОЧНОСТИ
    # ==========================================================================
    add_heading_main(doc, "3. Расчёт ROI и точки безубыточности")
    add_body(
        doc,
        "Возврат инвестиций (ROI) рассчитывается по формуле ROI = (Доход − Затраты) / Затраты × "
        "100%. По критерию методического пособия проект считается коммерчески успешным при "
        "ROI > 100%. Полный бюджет запуска включает две группы затрат: 100 000 ₽ на подготовку "
        "мобильной версии (интеграция SDK аналитики и биллинга, локализация вывесок, тестирование "
        "на Android-устройствах, регистрационные сборы сторов) и 300 000 ₽ на 3-месячную кампанию "
        "продвижения (из ПР1) — итого 400 000 ₽.",
    )
    add_body(
        doc,
        "Оценка доходов выполнена на горизонте 6 месяцев (3 месяца активного набора + 3 месяца "
        "органического хвоста и первичного выхода в США) для трёх сценариев — пессимистичного, "
        "базового и оптимистичного (Таблица 3). В базовом сценарии 67% выручки формирует "
        "вознаграждаемая реклама (32 ₽ с игрока за 6 мес.), а 33% — внутриигровые покупки "
        "(16 ₽ на установку при конверсии 2,5% и среднем чеке платящего ARPPU 640 ₽), что даёт "
        "валовой LTV = 48 ₽ и чистый LTV (после 15% комиссии сторов с IAP-части по программе "
        "малых разработчиков) = 32 + 16 × 0,85 = 45,6 ₽.",
    )

    add_table_caption(doc, "Таблица 3. Сценарный расчёт доходов, ROI и окупаемости Very Wild Marry's (горизонт 6 мес.)")
    add_styled_table(
        doc,
        ["Показатель", "Пессимистичный сценарий", "Базовый сценарий (целевой)", "Оптимистичный сценарий"],
        [
            ["Установки за 6 месяцев, шт.", "8 000", "18 000", "32 000"],
            ["Blended CPI (к маркетингу 300 тыс. ₽)", "37,5 ₽", "16,7 ₽ (за 3 мес.: 25 ₽)", "9,4 ₽"],
            ["Конверсия в IAP (CR) / ARPPU", "1,6% / 500 ₽", "2,5% / 640 ₽", "3,6% / 750 ₽"],
            ["Валовой LTV (Ads + IAP), ₽", "35,0 ₽ (27 + 8)", "48,0 ₽ (32 + 16)", "65,0 ₽ (38 + 27)"],
            ["Валовой доход за 6 месяцев, ₽", "280 000 ₽", "864 000 ₽", "2 080 000 ₽"],
            ["Общие затраты (разработка + маркетинг)", "400 000 ₽", "400 000 ₽", "400 000 ₽"],
            ["Чистая прибыль / убыток (валовой), ₽", ("−120 000 ₽", True, "FDE2E2"), ("+464 000 ₽", True, "E2EFE5"), ("+1 680 000 ₽", True, "E2EFE5")],
            ["Project ROI (к затратам 400 тыс. ₽)", ("−30,0%", True, "FDE2E2"), ("+116,0%", True, "E2EFE5"), ("+420,0%", True, "E2EFE5")],
            ["Marketing ROI (к бюджету 300 тыс. ₽)", "−6,7%", "+188,0%", "+593,3%"],
            ["Чистый доход после 15% комиссии на IAP", "270 400 ₽ (ROI −32,4%)", "820 800 ₽ (ROI +105,2%)", "1 950 400 ₽ (ROI +387,6%)"],
        ],
        col_widths_mm=[56, 36, 40, 38],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER],
        font_size_pt=8.9,
    )

    add_body(
        doc,
        "Точка безубыточности (Break-even Point) в базовом сценарии (LTV 48 ₽ валовой / 45,6 ₽ "
        "чистый): окупаемость маркетингового бюджета (300 000 ₽) наступает на уровне 6 250 "
        "установок (чистыми — 6 579), что соответствует 7–8-й неделе запуска; полная окупаемость "
        "всех затрат проекта (400 000 ₽) достигается при 8 334 установках (чистыми — 8 772), то "
        "есть на 9–10-й неделе кампании (Рисунок 3). Даже при учёте комиссии сторов базовый "
        "Project ROI составляет +105,2%, что превосходит целевой порог 100%.",
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pr6_roi_scenarios.png"),
        "Рисунок 3. Сценарный анализ дохода и ROI (слева) и кривая точки безубыточности в базовом сценарии (справа)",
        width_mm=164,
    )

    # ==========================================================================
    # РАЗДЕЛ 4: ПЛАН УПРАВЛЕНИЯ РИСКАМИ
    # ==========================================================================
    add_heading_main(doc, "4. План управления и реагирования на критичные риски")
    add_body(
        doc,
        "Для трёх критичных рисков (R1–R3) и двух наиболее значимых рисков средней зоны (R4–R5) "
        "разработан проактивный регламент управления: превентивные меры, индикатор раннего "
        "предупреждения, план экстренного реагирования, ответственный и периодичность пересмотра "
        "(Таблица 4). Полный аудит карты рисков проводится еженедельно в фазе Launch (недели 5–8) "
        "и каждые 2 месяца в фазе стабильного оперирования.",
    )

    add_table_caption(doc, "Таблица 4. План предотвращения, мониторинга и реагирования на ключевые риски")
    add_styled_table(
        doc,
        ["Риск", "Превентивные меры", "Мониторинг и триггер", "План реагирования (при срабатывании)", "Ответственный / пересмотр"],
        [
            [
                "R1: Низкий D1/D7 из-за UX управления (20)",
                "Закрытый UX-плейтест на 15–20 игроках до релиза; автонаведение подбора, адаптивный джойстик и 60-сек. туториал",
                "Ежедневно в AppMetrica: триггер D1 < 25% или отток на обучении > 35%",
                "Срочный патч 1.0.1 за 48 ч (упрощение управления и подсказок), временная пауза платного UA до роста D1 ≥ 30%",
                "Разработчик / ежедневно в Launch",
            ],
            [
                "R2: Бренд ПВЗ и модерация сторов (20)",
                "Строго вымышленная айдентика («Wild Marry's» без логотипов реальных брендов); опция безопасных расходников под рейтинг 12+/16+",
                "Премодерация в RuStore / Play Console / App Store до старта рекламы",
                "Быстрая подмена спорных материалов/иконки из готового резервного пака и повторная подача билда за 24–48 ч",
                "Руководитель + Маркетолог / перед каждым релизом",
            ],
            [
                "R3: Рост CPI > 50 ₽ и слабый охват (16)",
                "Подготовка 12–15 разноплановых видеокреативов и 10–12 микроблогеров; резервный фонд 30 000 ₽ (10% бюджета)",
                "Ежедневно по кабинетам VK Ads / РСЯ: триггер CPI > 55 ₽ в течение 3 дней",
                "Отключение дорогих связок, перенос бюджета на VK Клипы/органику и микроблогеров с промокодами (CPI ≤ 40 ₽)",
                "Таргетолог + Маркетолог / каждые 3 дня",
            ],
            [
                "R4: Просадки FPS на Android (12)",
                "Профилирование Mobile_Renderer на бюджетных устройствах (2–4 ГБ ОЗУ), пресет «Низкое качество», пулинг эмиттеров",
                "Crash-rate и ANR в RuStore / Firebase: триггер > 1,5% сессий",
                "Автоматическое снижение теней/постобработки на слабых GPU и выпуск хотфикса производительности",
                "Разработчик / еженедельно",
            ],
            [
                "R5: Срыв сроков и бюджета (12)",
                "Жёсткий 12-недельный план-график (ПР1), фиксация сметы 300 тыс. ₽ и 10% буфер времени/средств",
                "Еженедельный контроль чекпоинтов (Milestones) и расхода бюджета в Google Sheets",
                "Перенос второстепенных фич в патч 1.1, сохранение базового релизного окна и приоритетных каналов",
                "Руководитель проекта / раз в неделю",
            ],
        ],
        col_widths_mm=[24, 39, 32, 47, 28],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=8.4,
    )

    # ==========================================================================
    # РАЗДЕЛ 5: ФИНАЛЬНАЯ ОЦЕНКА, ВЫВОДЫ И РЕКОМЕНДАЦИИ
    # ==========================================================================
    add_heading_main(doc, "5. Итоговая оценка, главные выводы и рекомендации")
    add_body(
        doc,
        "Экономическая устойчивость проекта: при реалистичном базовом прогнозе (18 000 "
        "установок за 6 месяцев, LTV 48 ₽) Very Wild Marry's достигает точки безубыточности на "
        "8 334 установках (8 772 чистыми с учётом комиссии сторов) и обеспечивает Project ROI "
        "+116,0% (+105,2% чистыми) и Marketing ROI +188,0%, что подтверждает окупаемость выбранной "
        "стратегии продвижения.",
        bold_prefix="Вывод 1. ",
    )
    add_body(
        doc,
        "Главная зона уязвимости — первые минуты мобильного UX и соответствие требованиям "
        "площадок: риски R1 и R2 обладают максимальным интегральным баллом (20 из 25) и способны "
        "обнулить эффект любого рекламного бюджета, поэтому их устранение должно предшествовать "
        "запуску платного привлечения трафика (Pre-launch, недели 1–4).",
        bold_prefix="Вывод 2. ",
    )
    add_body(
        doc,
        "Необходимость непрерывного data-driven цикла: внедрение дашборда AppMetrica / "
        "Firebase с ежедневным контролем D1 Retention и CPI позволяет за 48–72 часа перенаправлять "
        "резерв (30 000 ₽) в наиболее результативные каналы, не допуская развития пессимистичного "
        "сценария (ROI −30%).",
        bold_prefix="Вывод 3. ",
    )

    add_table_caption(doc, "Таблица 5. Сводная контрольная ведомость оценки рисков и эффективности проекта")
    add_styled_table(
        doc,
        ["Блок оценки", "Ключевой результат по Very Wild Marry's", "Рекомендация к действию"],
        [
            ["Карта рисков", "Идентифицировано 12 рисков; Топ-3 критичных: R1 (20), R2 (20), R3 (16)", "Закрыть R1/R2 на Pre-launch до траты бюджета на UA"],
            ["Метрики и дашборд", "Настроены 7 KPI (D1 ≥ 35%, D7 ≥ 12%, CPI ≤ 25 ₽, LTV ≥ 48 ₽)", "Проверять воронку ежедневно первые 30 дней после релиза"],
            ["ROI и безубыточность", "Базовый ROI +116% (чист. +105,2%); безубыточность — 8 334–8 772 уст.", "Масштабировать трафик на США только после D7 ≥ 12% в РФ"],
            ["План пересмотра", "Еженедельно в фазе Launch, далее — каждые 2 месяца", "Вести единый журнал рисков (Trello / Google Sheets)"],
        ],
        col_widths_mm=[34, 72, 64],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.0,
    )

    add_heading_main(doc, "Заключение")
    add_body(
        doc,
        "В результате выполнения практической работы построена целостная система управления "
        "рисками и оценки эффективности продвижения игрового проекта Very Wild Marry's. "
        "Выполненная категоризация 12 рисков с выделением критической тройки, проектирование "
        "дашборда из семи ключевых KPI, сценарный расчёт ROI (от −30% в пессимистичном до "
        "+420% в оптимистичном сценарии при базовом +116%) и регламент оперативного реагирования "
        "формируют практическую основу для безопасного и коммерчески обоснованного запуска игры.",
    )

    add_heading_main(doc, "Список использованных источников")
    sources = [
        "1. Лекция 6. Оценка рисков и эффективности продвижения игрового контента: учебно-методические материалы курса СДО Московского Политеха, 2026.",
        "2. GameAnalytics & Adjust. Mobile Gaming Benchmarks 2025–2026 (Retention, Session Duration, Conversion Rate, ARPDAU).",
        "3. Sensor Tower & RuStore. Отраслевые данные по монетизации, комиссиям и стоимости привлечения трафика (CPI) на рынках РФ и США (2025–2026).",
        "4. Материалы практических работ № 1 и № 5 по проекту Very Wild Marry's (бюджет 300 000 ₽, рыночное исследование и бенчмарки конкурентов).",
    ]
    for s in sources:
        add_body(doc, s, space_after_pt=2)

    doc.save(OUT_DOCX)
    print(f"Saved PR6 DOCX: {OUT_DOCX}")


if __name__ == "__main__":
    build()
