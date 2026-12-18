import os
import shutil
import docx
from docx.shared import Mm, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import qn, nsdecls

TEMPLATE_PATH = r"c:\Projects\Very Wild Berries\Docs\Методы оптимизации игровых проектов\Лабораторная 05\Отчёт_ЛР5.docx"
BASE_DIR = r"c:\Projects\Very Wild Berries\Docs\Технологии распространения игрового контента\Практическая 01"
MAT_DIR = os.path.join(BASE_DIR, "Материалы")
OUT_DOCX = os.path.join(BASE_DIR, "ТРИК_ПР1_Королев._М.А._231-336.docx")

W_NS = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"
NS = {"w": W_NS}


def replace_textbox_text(paragraph_el, match_substr, new_text):
    """Replace full paragraph text inside matching w:txbxContent blocks (both Choice & Fallback)."""
    replaced = 0
    for txbx in paragraph_el.findall(".//w:txbxContent", NS):
        for p in txbx.findall("w:p", NS):
            t_nodes = p.findall(".//w:t", NS)
            full = "".join(t.text or "" for t in t_nodes)
            if match_substr in full:
                if t_nodes:
                    t_nodes[0].text = new_text
                    # preserve spaces if needed
                    t_nodes[0].set("{http://www.w3.org/XML/1998/namespace}space", "preserve")
                    for extra in t_nodes[1:]:
                        extra.text = ""
                    replaced += 1
    return replaced


def set_cell_shading(cell, fill_hex):
    tcPr = cell._tc.get_or_add_tcPr()
    for old in tcPr.findall(qn("w:shd")):
        tcPr.remove(old)
    shd = parse_xml(f'<w:shd {nsdecls("w")} w:fill="{fill_hex}"/>')
    tcPr.append(shd)


def set_cell_margins(cell, top=65, bottom=65, left=105, right=105):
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


def add_figure(doc, img_path, caption_text, width_mm=158):
    p_img = doc.add_paragraph(style="Normal")
    p_img.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_img.paragraph_format.space_before = Pt(8)
    p_img.paragraph_format.space_after = Pt(4)
    p_img.paragraph_format.keep_with_next = True
    run = p_img.add_run()
    run.add_picture(img_path, width=Mm(width_mm))

    p_cap = doc.add_paragraph(caption_text, style="Caption")
    p_cap.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_cap.paragraph_format.space_before = Pt(2)
    p_cap.paragraph_format.space_after = Pt(8)


def add_styled_table(doc, headers, rows, col_widths_mm, col_aligns=None, font_size_pt=10.5):
    table = doc.add_table(rows=1 + len(rows), cols=len(headers))
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    set_table_borders(table, color="595959", sz="4")

    # Set explicit table width
    total_dxa = int(sum(col_widths_mm) * 56.6929)
    tblPr = table._tbl.tblPr
    for old in tblPr.findall(qn("w:tblW")):
        tblPr.remove(old)
    tblW = OxmlElement("w:tblW")
    tblW.set(qn("w:w"), str(total_dxa))
    tblW.set(qn("w:type"), "dxa")
    tblPr.append(tblW)

    # Set tblLayout fixed so Word respects column widths precisely
    for old in tblPr.findall(qn("w:tblLayout")):
        tblPr.remove(old)
    tblLayout = OxmlElement("w:tblLayout")
    tblLayout.set(qn("w:type"), "fixed")
    tblPr.append(tblLayout)

    # Header row
    hdr_row = table.rows[0]
    set_row_header(hdr_row)
    set_row_cant_split(hdr_row)
    for ci, htext in enumerate(headers):
        cell = hdr_row.cells[ci]
        cell.width = Mm(col_widths_mm[ci])
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        set_cell_shading(cell, "EAF0F0")
        set_cell_margins(cell, top=70, bottom=70, left=95, right=95)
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

    # Data rows
    for ri, rdata in enumerate(rows):
        row = table.rows[ri + 1]
        set_row_cant_split(row)
        for ci, val in enumerate(rdata):
            cell = row.cells[ci]
            cell.width = Mm(col_widths_mm[ci])
            cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
            set_cell_margins(cell, top=60, bottom=60, left=95, right=95)
            # Optional light tint for total/summary row
            is_bold_row = False
            text_val = val
            if isinstance(val, tuple):
                text_val, is_bold_row = val
            if is_bold_row:
                set_cell_shading(cell, "F4F7F7")

            p = cell.paragraphs[0]
            p.style = doc.styles["Normal"]
            align = WD_ALIGN_PARAGRAPH.LEFT
            if col_aligns and ci < len(col_aligns):
                align = col_aligns[ci]
            p.alignment = align
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(0)
            p.paragraph_format.line_spacing = 1.08
            r = p.add_run(str(text_val))
            r.bold = is_bold_row
            r.font.name = "Times New Roman"
            r.font.size = Pt(font_size_pt)

    # Small spacing paragraph after table
    sp = doc.add_paragraph(style="Normal")
    sp.paragraph_format.space_before = Pt(0)
    sp.paragraph_format.space_after = Pt(4)
    return table


def build():
    os.makedirs(BASE_DIR, exist_ok=True)
    shutil.copy2(TEMPLATE_PATH, OUT_DOCX)
    doc = docx.Document(OUT_DOCX)

    # 1. Update Title Page (Paragraph 0 and Paragraph 1)
    p0 = doc.paragraphs[0]._element
    p1 = doc.paragraphs[1]._element

    r_date = replace_textbox_text(p0, "18.11.2026", "17.12.2026")
    r_type = replace_textbox_text(p0, "ЛАБОРАТОРНАЯ", "ПРАКТИЧЕСКАЯ РАБОТА № _____")
    r_grp = replace_textbox_text(p0, "231-337", "Выполнил(а): студент(ка) группы 231-336")
    r_topic = replace_textbox_text(
        p1,
        "Оптимизация работы",
        "Разработка комплексного плана продвижения игрового\u00A0приложения",
    )
    r_disc = replace_textbox_text(
        p1,
        "Методы оптимизации",
        "Технологии распространения игрового контента",
    )
    r_num = replace_textbox_text(p1, "5", "1")
    print(f"Title replacements -> date:{r_date}, type:{r_type}, grp:{r_grp}, topic:{r_topic}, disc:{r_disc}, num:{r_num}")

    # 2. Remove all body elements after P1 except final <w:sectPr>
    body = doc.element.body
    children = list(body)
    for el in children[2:]:
        tag = el.tag.split("}")[-1]
        if tag != "sectPr":
            body.remove(el)

    # 3. Populate report body
    add_heading_main(doc, "Цель работы и характеристика игрового приложения")
    add_body(
        doc,
        "Разработать структурированный и обоснованный комплексный план продвижения мобильной "
        "версии игрового приложения Very Wild Berries с учётом специфики приоритетных географических "
        "регионов, сегментации целевой аудитории, конкурентной среды, продуктового позиционирования, "
        "маркетинговых каналов, бюджета и календарного плана-графика реализации.",
        bold_prefix="Цель работы. ",
    )
    add_body(
        doc,
        "Very Wild Berries — сатирический трёхмерный симулятор сотрудника пункта выдачи заказов "
        "(ПВЗ) от первого лица, разрабатываемый на движке Unity 6 (Universal Render Pipeline) в рамках "
        "выпускной квалификационной работы. В архитектуре рендеринга проекта предусмотрены раздельные "
        "профили PC_Renderer и Mobile_Renderer, что позволяет выпустить оптимизированную мобильную "
        "версию (Android / iOS) параллельно с ПК-изданием и использовать единую стилизованную "
        "low-poly 3D-графику с toon-освещением (в духе Content Warning и Gamble With Your Friends).",
        bold_prefix="Описание продукта. ",
    )
    add_body(
        doc,
        "Базовый игровой цикл объединяет рутинное обслуживание клиентов и нарастающий комедийный "
        "хаос: игрок принимает поставки коробок, сканирует телефоны покупателей и выдаёт заказы, "
        "оформляет возвраты из примерочной или из дома на рабочем терминале, убирает грязь, "
        "управляет показателями стресса и репутации, защищает посылки от воров и свиней, отбивается "
        "от вооружённых грабителей и реагирует на внезапные мировые события. Снижение репутации до "
        "нуля завершает смену. Сессионная структура с короткими насыщенными событиями хорошо "
        "адаптируется под мобильный формат (5–10 минут на смену).",
    )

    shot_path = os.path.join(MAT_DIR, "GameView.png")
    if os.path.exists(shot_path):
        add_figure(
            doc,
            shot_path,
            "Рисунок 1. Игровой процесс Very Wild Berries: стойка выдачи заказов, терминал и взаимодействие с посетителем",
            width_mm=152,
        )

    # ==========================================================================
    # ЭТАП 1
    # ==========================================================================
    add_heading_main(doc, "1. Исследование рынка и анализ регионов")
    add_body(
        doc,
        "Для исследования рыночного потенциала применены отраслевые инструменты, рассмотренные в "
        "теоретическом курсе: анализ поискового спроса по регионам (Google Trends), оценка объёмов "
        "загрузок и выручки мобильных игр по категориям и странам (Sensor Tower, data.ai / App Annie), "
        "анализ ПК-референсов жанра симуляторов профессий (Steam Spy), а также открытые отраслевые "
        "отчёты Newzoo, Mediascope, НАФИ, РВИ и статистика магазина приложений RuStore за 2025–2026 гг.",
    )

    add_heading_sub(doc, "1.1. Выбор перспективных регионов и пользовательские предпочтения")
    add_body(
        doc,
        "Жанр симуляторов (Simulation) стабильно входит в число мировых лидеров по числу загрузок "
        "на мобильных платформах (порядка 9,8 млрд установок в год по данным Sensor Tower), при этом "
        "современный рынок перешёл в фазу приоритета монетизации и удержания (LTV / Retention) над "
        "валовым набором трафика. С учётом культурной специфики сеттинга ПВЗ и платёжеспособности "
        "рынков выделены три перспективных географических направления: Россия и страны СНГ (этап "
        "первичного запуска), США (этап международного масштабирования) и страны Западной и "
        "Центральной Европы — Германия, Польша и Великобритания (вторая волна зарубежной экспансии).",
    )

    add_table_caption(doc, "Таблица 1. Сравнительный анализ перспективных географических регионов")
    add_styled_table(
        doc,
        ["Параметр", "Россия и СНГ (приоритет 1)", "США (приоритет 2)", "Западная и Центр. Европа (приоритет 3)"],
        [
            [
                "Ключевые города и агломерации",
                "Москва, Санкт-Петербург, Казань, Екатеринбург, Новосибирск, Минск, Алматы",
                "Нью-Йорк, Лос-Анджелес, Чикаго, Даллас, Хьюстон, Сиэтл",
                "Берлин, Мюнхен, Варшава, Краков, Лондон, Манчестер",
            ],
            [
                "Масштаб рынка (открытые данные)",
                "Рынок игр РФ ~200–230 млрд ₽; 106–110 млн геймеров (70–81% на смартфонах); MAU RuStore > 68–73 млн",
                "Крупнейший мобильный рынок мира по расходам игроков (~$24 млрд/год по Sensor Tower)",
                "Зрелый рынок с высокой культурой job-симуляторов (особенно DACH и Польша)",
            ],
            [
                "Предпочитаемые платформы и сторы",
                "Доминирует Android (~75%); ключевые витрины — RuStore (основной биллинг), Google Play, App Store",
                "iOS лидирует по выручке (> 55% IAP), Google Play даёт объём; каналы — App Store, Google Play",
                "Сбалансированное распределение Android / iOS (в Германии и Польше выше Android, в UK — iOS)",
            ],
            [
                "Модели монетизации",
                "Гибридная F2P: rewarded-видео + недорогие IAP (99–499 ₽) через RuStore Pay / СБП и веб-оплату",
                "Гибридказуальная F2P: IAP ($1,99–9,99), отключение рекламы, косметика, rewarded-видео, Live Ops",
                "Гибридная F2P и умеренный премиум; высокая чувствительность к навязчивой рекламе",
            ],
            [
                "Культурная специфика темы ПВЗ",
                "ПВЗ (Wildberries, Ozon) — массовый бытовой феномен и мем-культура; название считывается мгновенно",
                "Преобладает курьерская доставка до двери и постаматы (Amazon Locker); нужна адаптация под Parcel Shop",
                "Развита сеть точек выдачи (DHL Paketshop, InPost, Evri ParcelShop), тематика понятна аудитории",
            ],
        ],
        col_widths_mm=[31, 47, 46, 46],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_heading_sub(doc, "1.2. Анализ конкурентов")
    add_body(
        doc,
        "Конкурентная среда разделяется на глобальных лидеров 3D-симуляторов работы от первого "
        "лица, гибридказуальные тайкуны управления магазином, комедийные симуляторы с хаотичными "
        "событиями и локальные инди-проекты на тему ПВЗ. Ни один из прямых конкурентов не сочетает "
        "узнаваемый быт пункта выдачи (примерочные, возвраты, сканер, очередь) с выразительной "
        "low-poly / toon-стилизацией и физическим комедийным экшеном.",
    )

    add_table_caption(doc, "Таблица 2. Анализ основных конкурентов в выбранных регионах")
    add_styled_table(
        doc,
        ["Конкурент / сегмент", "Сильные стороны", "Слабые стороны", "Маркетинг и позиционирование"],
        [
            [
                "Supermarket Manager / Store Simulator (моб. клоны хита Steam)",
                "Десятки млн загрузок, отработанный цикл от 1-го лица, высокий органический спрос в поиске",
                "Однообразный реалистичный визуал из стоковых ассетов, агрессивная межстраничная реклама, слабый юмор",
                "Агрессивное ASO по ключам «Supermarket Simulator», массовый UA в TikTok и рекламных сетях",
            ],
            [
                "My Mini Mart / Idle Outlet Rush (гибридказуальные тайкуны)",
                "Высокая полировка UX, короткие сессии, сильный Live Ops и отлаженная гибридная монетизация",
                "Вид сверху без погружения от 1-го лица, предсказуемый цикл без комедийных конфликтов и физики",
                "Опора на Playable Ads, масштабные закупки в AppLovin / Google Ads / Unity Ads",
            ],
            [
                "Internet Cafe / Gas Station Simulator (мобильные порты)",
                "Узнаваемый бренд с ПК, наличие юмора, воров и внезапных событий, сильный стриминговый охват",
                "Устаревшая графика и тяжёлая оптимизация на средних смартфонах, неудобное мобильное управление",
                "Трафик перетекает с YouTube/Twitch-обзоров ПК-версии; ставка на органику по бренду",
            ],
            [
                "Локальные «Симуляторы ПВЗ» (RuStore / Google Play)",
                "Попадание в локальный мем и высокий CTR в РФ, низкая стоимость привлечения аудитории",
                "Примитивная 2D/3D-графика, малое число механик, отсутствие глубокой системы ивентов и возвратов",
                "Короткие видео в VK Клипах, TikTok и Telegram-каналах; минимальный платный бюджет",
            ],
        ],
        col_widths_mm=[36, 44, 46, 44],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_heading_sub(doc, "1.3. Практическое задание: SWOT-анализ для двух регионов")
    add_body(
        doc,
        "На основе собранных открытых данных (Mediascope, НАФИ, РВИ, RuStore, Sensor Tower, "
        "Newzoo) проведён SWOT-анализ запуска мобильного приложения Very Wild Berries на двух "
        "контрастных рынках: в России (с охватом стран СНГ) и в США.",
    )

    add_table_caption(doc, "Таблица 3. SWOT-анализ запуска Very Wild Berries в регионе «Россия и СНГ»")
    add_styled_table(
        doc,
        ["Сильные стороны (Strengths)", "Слабые стороны (Weaknesses)"],
        [
            [
                "1. Высокая культурная релевантность: ПВЗ знакомы большинству горожан, название и интерьер вызывают мгновенную эмоцию.\n"
                "2. Визуальное превосходство над локальными клонами благодаря единому low-poly / toon-стилю и физике рэгдолла.\n"
                "3. Низкий порог входа в RuStore (MAU > 68–73 млн) с поддержкой российских платежей (СБП, карты Мир).\n"
                "4. Готовый профиль Mobile_Renderer на Unity 6 URP снижает издержки портирования.",
                "1. Ограниченный маркетинговый бюджет инди-разработчика на старте.\n"
                "2. Ограничения прямого биллинга в Google Play и App Store для пользователей из РФ (усложнение монетизации на iOS).\n"
                "3. Необходимость адаптации FPS-управления (бросок, сканирование, терминал) под сенсорный экран.\n"
                "4. Отсутствие сформированной базы подписчиков до начала pre-launch кампании.",
            ],
        ],
        col_widths_mm=[85, 85],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )
    add_styled_table(
        doc,
        ["Возможности (Opportunities)", "Угрозы (Threats)"],
        [
            [
                "1. Ежегодный рост мобильного сегмента в РФ на 20–30% и стратегический фокус RuStore на игровом контенте (фичеринг отечественных инди).\n"
                "2. Высокий вирусный потенциал в VK Клипах, Telegram и YouTube Shorts за счёт абсурдных игровых ситуаций.\n"
                "3. Кросс-промо с ПК-версией (Steam / VK Play) и тематическими стримерами.\n"
                "4. Интеграция отечественных рекламных сетей (Рекламная сеть Яндекса, VK Ads, AppMetrica).",
                "1. Риск юридических претензий со стороны крупных маркетплейсов при чрезмерном визуальном сходстве товарных знаков (требуется строго сатирическая стилизация).\n"
                "2. Быстрое появление дешёвых клонов после вирального успеха в сторах.\n"
                "3. Низкий средний чек (ARPU) на мобильном рынке РФ по сравнению с Tier-1 странами.\n"
                "4. Фрагментация дешёвых Android-устройств и риск негативных отзывов при просадках FPS.",
            ],
        ],
        col_widths_mm=[85, 85],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_table_caption(doc, "Таблица 4. SWOT-анализ запуска Very Wild Berries в регионе «США»")
    add_styled_table(
        doc,
        ["Сильные стороны (Strengths)", "Слабые стороны (Weaknesses)"],
        [
            [
                "1. Востребованный визуальный код (эстетика игр Landfall — Content Warning, TABS, PEAK), популярный у западной инди-аудитории.\n"
                "2. Уникальное сочетание рутинного симулятора с комедийным экшеном выделяет игру среди «серьёзных» клонов Supermarket Simulator.\n"
                "3. Проверенный потенциал коротких смешных клипов для TikTok и YouTube Shorts.\n"
                "4. Низкие требования к железу благодаря low-poly геометрии и оптимизации Unity URP.",
                "1. Сеттинг российского ПВЗ с примерочными менее знаком аудитории США (нужна культурная локализация под Parcel Pickup / Package Store).\n"
                "2. Высокая стоимость привлечения пользователя (CPI в США кратно выше мирового среднего $0,56 — $1,5–3,5 для симуляторов).\n"
                "3. Необходимость качественной английской локализации интерфейса, шуток и вывесок (текстуры с кириллицей требуют замены).\n"
                "4. Малая стартовая глубина Live Ops для удержания платёжеспособных игроков дольше D14.",
            ],
        ],
        col_widths_mm=[85, 85],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )
    add_styled_table(
        doc,
        ["Возможности (Opportunities)", "Угрозы (Threats)"],
        [
            [
                "1. Максимальный в мире объём потребительских трат (~$24 млрд/год) и высокий ARPU на платформе iOS (Apple App Store).\n"
                "2. Зрелая инфраструктура Apple Search Ads, Google App Campaigns и AppLovin для точного масштабирования при положительном ROAS.\n"
                "3. Мощная экосистема англоязычных инди-стримеров на Twitch и YouTube, регулярно освещающих комедийные симуляторы.\n"
                "4. Использование гибридказуальной монетизации (rewarded + косметика) для окупаемости трафика.",
                "1. Перенасыщенность категории Simulation в App Store и Google Play, высокая конкуренция со студиями с миллионными UA-бюджетами.\n"
                "2. Строгая модерация контента в App Store / Google Play (возрастной рейтинг из-за сцен с дробовиком, пивом и сигаретами — необходимы дипломно-безопасные или локализованные настройки рейтинга 12+/16+).\n"
                "3. Ограничения атрибуции iOS (SKAdNetwork / ATT), усложняющие оптимизацию рекламы.\n"
                "4. Быстрое выгорание рекламных креативов на Tier-1 рынке.",
            ],
        ],
        col_widths_mm=[85, 85],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_body(
        doc,
        "SWOT-анализ показывает оптимальную двухэтапную стратегию: первичный запуск (Soft Launch и "
        "основной релиз) целесообразно провести в России и СНГ через RuStore и Google Play для "
        "получения недорогого трафика, проверки удержания (D1/D7) и отладки мобильного управления, "
        "а выход в США и Европу выполнять на втором этапе — после локализации визуальных вывесок, "
        "адаптации возрастного рейтинга и подтверждения unit-экономики.",
        bold_prefix="Вывод по этапу 1. ",
    )

    # ==========================================================================
    # ЭТАП 2
    # ==========================================================================
    add_heading_main(doc, "2. Определение и сегментация целевой аудитории")
    add_body(
        doc,
        "На основе данных Mediascope (около 40% мобильных игроков запускают игры ежедневно, "
        "проводя в них в среднем 1,5 часа в день) и жанровой специфики симуляторов целевая "
        "аудитория Very Wild Berries разделена на три сегмента: основное ядро, вторичный "
        "платёжеспособный сегмент и вирусный сегмент контент-мейкеров.",
    )

    add_table_caption(doc, "Таблица 5. Сегментация и детальный портрет целевой аудитории")
    add_styled_table(
        doc,
        ["Характеристика", "Сегмент А — Ядро (~50%)\n«Студенты и молодёжь»", "Сегмент Б — Вторичный (~30%)\n«Горожане после работы»", "Сегмент В — Вирусный (~20%)\n«Клипмейкеры и стримеры»"],
        [
            [
                "Демография",
                "16–25 лет; пол 60% М / 40% Ж; студенты, начинающие специалисты; доход низкий/средний; города 500 тыс.+",
                "26–35 лет; пол 50% М / 50% Ж; офисные и удалённые сотрудники, специалисты сферы услуг; доход средний+",
                "14–22 года; пол 70% М / 30% Ж; школьники, студенты, микростримеры; доход карманный / от блогинга",
            ],
            [
                "Интересы и образ жизни",
                "Инди-игры, мемы, онлайн-шопинг на маркетплейсах, совместные обсуждения игр с друзьями",
                "Регулярные заказы в ПВЗ, поездки в транспорте, короткий отдых вечером, казуальные и менеджмент-игры",
                "Комедийные песочницы (Content Warning, TABS, Lethal Company), монтаж роликов, тренды",
            ],
            [
                "Медиапотребление",
                "VK (сообщества и VK Клипы), Telegram-каналы об играх и мемах, YouTube, Twitch",
                "Telegram, YouTube (фоновые видео и обзоры), Дзен, DTF, рекомендации RuStore / App Store",
                "TikTok, YouTube Shorts, VK Клипы, Twitch, Discord-серверы инди-сообществ",
            ],
            [
                "Потребности и «боли»",
                "Устали от однообразных кликеров с жёстким донатом; хотят живой юмор, хаос и понятный бытовой сеттинг",
                "Нужна быстрая разгрузка от дневного стресса (5–10 мин на смену) без сложных правил и рекламы каждые 30 секунд",
                "Нужен постоянный генератор смешных непредсказуемых сцен (рэгдолл, броски, ограбления, свиньи) для роликов",
            ],
            [
                "Поведение в монетизации",
                "Готовы смотреть rewarded-видео за бонусы и второй шанс; точечные покупки дешёвой косметики (99–199 ₽)",
                "Основной источник прямой выручки: покупка «No Ads» (249–399 ₽) и стартовых наборов удобства",
                "Низкая прямая оплата, но максимальный K-factor: приводят органических игроков через шеры и стримы",
            ],
        ],
        col_widths_mm=[31, 47, 46, 46],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_body(
        doc,
        "Общей «болью» для всех сегментов является усталость от шаблонных мобильных симуляторов, "
        "перегруженных принудительными рекламными роликами и лишённых индивидуальности. Very Wild "
        "Berries решает эту задачу за счёт высокой плотности комических микрособытий, честного "
        "физического взаимодействия с объектами (заряжаемый бросок, рэгдолл, уборка, возвраты) и "
        "коротких самодостаточных смен, в которых каждый запуск генерирует новую смешную историю.",
    )

    # ==========================================================================
    # ЭТАП 3
    # ==========================================================================
    add_heading_main(doc, "3. Разработка маркетинговой стратегии")

    add_heading_sub(doc, "3.1. Продуктовое направление, монетизация и УТП")
    add_body(
        doc,
        "В соответствии с рыночными трендами категории Simulation (Sensor Tower, 2025–2026) "
        "выбрана гибридказуальная модель распространения (Hybridcasual Free-to-Play): бесплатная "
        "установка снимает барьер входа для виральной молодёжной аудитории, а доход формируется из "
        "двух сбалансированных потоков — вознаграждаемой рекламы (Rewarded Video: восстановление "
        "репутации раз за смену, ускоренная поставка, бонус к кассе) и мягких внутриигровых "
        "покупок (отключение принудительной рекламы «No Ads», косметические темы оформления ПВЗ, "
        "скины сканера и рабочей формы). В РФ/СНГ оплата интегрируется через RuStore Pay (СБП и "
        "российские карты), на международных рынках — через стандартный биллинг Google Play и App Store.",
    )
    add_body(
        doc,
        "«Первый стилизованный 3D-симулятор сотрудника ПВЗ от первого лица, в котором повседневная "
        "выдача посылок и оформление возвратов превращаются в комедийный хаос с непредсказуемыми "
        "покупателями, ворами, свиньями и ограблениями — узнаваемый мир маркетплейсов в эстетике "
        "low-poly/toon без навязчивого paywall».",
        bold_prefix="Уникальное торговое предложение (РФ и СНГ): ",
    )
    add_body(
        doc,
        "«Комедийный low-poly симулятор пункта выдачи посылок от первого лица (Parcel Pickup Chaos "
        "Simulator), объединяющий понятный менеджмент очереди с физическими трюками и абсурдными "
        "катастрофами в духе вирусных инди-хитов».",
        bold_prefix="Адаптированное УТП (международный рынок — США / ЕС): ",
    )

    add_heading_sub(doc, "3.2. Выбор каналов продвижения, план действий и KPI")
    add_body(
        doc,
        "Маркетинговый микс строится вокруг органического и вирального усиления (ASO + короткие "
        "вертикальные видео + микроинфлюенсеры), поддержанного точечной платной закупкой трафика "
        "и публикациями в профильных игровых медиа. Выбор VK и Telegram в качестве основных соцсетей "
        "для этапа запуска в РФ обусловлен их максимальным охватом целевой аудитории, встроенными "
        "инструментами монетизации и соблюдением законодательных ограничений на территории РФ.",
    )

    add_table_caption(doc, "Таблица 6. Каналы продвижения, план действий и ключевые показатели эффективности (KPI)")
    add_styled_table(
        doc,
        ["Канал продвижения", "План действий и форматы", "Ключевые KPI (3 мес.)"],
        [
            [
                "1. ASO (RuStore, Google Play, App Store)",
                "Название: «Very Wild Berries: Симулятор ПВЗ» (EN: «Wild Parcel: Pickup Store Sim»). "
                "Ключи: симулятор ПВЗ, выдача заказов, маркетплейс, симулятор кассира, комедия 3D. "
                "Иконка: контрастный ягодный фон + коробка и удивлённый покупатель. 5 скриншотов с "
                "крупными титрами (стойка, возврат, вор/свинья, ограбление, хаос) + 25-сек. трейлер. "
                "Два цикла A/B-тестов иконки и первого скриншота.",
                "Конверсия просмотр → установка ≥ 30%; доля органики ≥ 30% (≥ 3 600 установок); "
                "средний рейтинг ≥ 4,5★; попадание в топ-20 категории «Симуляторы» RuStore.",
            ],
            [
                "2. Социальные сети (VK Клипы, Telegram, YouTube Shorts; на этапе США — TikTok)",
                "Ведение официального сообщества VK и Telegram-канала: 4–5 коротких роликов в неделю "
                "(15–30 с) с фокусом на первые 2 секунды («Покупатель пришёл с возвратом, а в зал "
                "забежала свинья»), девлоги разработки, интерактивные голосования за новых клиентов и "
                "скины, репосты пользовательских клипов.",
                "≥ 250 тыс. суммарных просмотров клипов; ERR ≥ 5%; CTR по ссылке в стор ≥ 2,5%; "
                "≥ 2 880 установок из соцсетей; база сообщества ≥ 2 500 подписчиков.",
            ],
            [
                "3. Партнёрские программы (блогеры YouTube, Twitch, VK, Telegram)",
                "10–12 точечных интеграций с микро- и мид-инфлюенсерами (10–150 тыс. подписчиков), "
                "освещающими симуляторы и инди-комедии. Формат: 15-минутный геймплей / челлендж "
                "«Выживи 3 смены в ПВЗ» + персональный промокод на скин фирменной кепки для трекинга "
                "атрибуции.",
                "Эффективный CPI ≤ 40–45 ₽; ≥ 1 920 установок; ≥ 40 тыс. суммарных просмотров "
                "обзоров; доля активаций промокодов ≥ 25%.",
            ],
            [
                "4. Таргетированная и контекстная реклама (VK Реклама, РСЯ, RuStore Ads; США — ASA / Google Ads)",
                "Тест 3 гипотез креативов (юмористический конфликт, ASMR-сканирование коробок, "
                "экшен-ограбление) на сегменты А и Б. Оптимизация ставок по событию «Завершённая "
                "первая смена» (AppMetrica / Adjust). На этапе США — запуск брендовых и жанровых "
                "ключей в Apple Search Ads.",
                "CPI ≤ 48–50 ₽ (РФ) / ≤ $1,80 (США); ≥ 2 160 платных установок; "
                "D1 Retention ≥ 35%, D7 Retention ≥ 12%; окупаемость креативов по ROAS D30 ≥ 40%.",
            ],
            [
                "5. PR и профильные игровые СМИ (DTF, StopGame, App2Top, IXBT, фичеринг RuStore)",
                "Публикация живого девлог-разбора «Как дипломный проект на Unity 6 превратился в "
                "сатирический симулятор ПВЗ», рассылка пресс-кита в редакции, подача заявки в "
                "редакционные подборки RuStore «Инди недели» и «Сделано в России».",
                "≥ 5 публикаций / упоминаний в профильных СМИ; ≥ 1 попадание в подборку RuStore; "
                "≥ 1 440 бесплатных установок из PR- и фичеринг-источников.",
            ],
        ],
        col_widths_mm=[38, 82, 50],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_heading_sub(doc, "3.3. Практическое задание: контент-план на первую неделю после запуска")
    add_body(
        doc,
        "В качестве флагманского канала для контент-плана первой релизной недели выбрана связка "
        "«Сообщество VK + VK Клипы» (с дублированием анонсов и ссылок в Telegram-канал), поскольку "
        "данный канал даёт максимальный органический охват ядра целевой аудитории в РФ и прямую "
        "атрибуцию переходов в RuStore и Google Play.",
    )

    add_table_caption(doc, "Таблица 7. Контент-план для канала VK (сообщество + VK Клипы) на 1-ю неделю после релиза")
    add_styled_table(
        doc,
        ["День", "Формат и рубрика", "Тема и краткий сценарий", "Призыв к действию (CTA)", "Целевой KPI"],
        [
            [
                "День 1\n(Пн)",
                "VK Клип (25 с) + закреплённый релизный пост",
                "«Мы открылись!»: динамичная нарезка смены в ПВЗ — сканирование, очередь, бросок коробки, "
                "свинья и ограбление под энергичный бит.",
                "«Заступай на первую смену — ссылка на RuStore и Google Play в описании»",
                "≥ 15 000 просмотров; CTR ≥ 3,5%; ≥ 350 установок",
            ],
            [
                "День 2\n(Вт)",
                "VK Клип (18 с) — юмор / геймплей",
                "«Когда клиент вернулся из примерочной с возвратом, а сзади уже грабитель»: живой "
                "геймплейный фрагмент с комичной реакцией и титрами.",
                "«Пиши в комментариях, сколько минут ты продержался в смене»",
                "≥ 12 000 просмотров; ERR ≥ 6%; ≥ 80 комментариев",
            ],
            [
                "День 3\n(Ср)",
                "Пост-карточки (5 слайдов) — гайд новичка",
                "«5 способов не потерять репутацию в первый день»: как быстро искать номер коробки, "
                "прогонять свиней, работать с терминалом возвратов и сбивать стресс.",
                "«Сохраняй памятку и делись с другом, который работает в ПВЗ»",
                "≥ 150 сохранений и репостов; рост D1 → D3 вовлечения",
            ],
            [
                "День 4\n(Чт)",
                "Интерактивный пост-опрос + короткий пост",
                "Голосование комьюнити «Какого безумного клиента добавить в патче 1.1?» (3 варианта "
                "с эскизами low-poly моделей).",
                "«Голосуй в опросе и предлагай свою идею — лучшую добавим в игру»",
                "≥ 300 голосов; ≥ 50 предложений; удержание ядра",
            ],
            [
                "День 5\n(Пт)",
                "VK Клип (20 с) — челлендж и конкурс",
                "Запуск челленджа #СменаВVeryWildBerries: запиши самый смешной бросок посылки или "
                "ограбление в ПВЗ и выложи клип с тегом.",
                "«3 лучших ролика получат промокод на набор No Ads + эксклюзивный скин»",
                "≥ 20 UGC-роликов; ≥ 18 000 просмотров; охват друзей",
            ],
            [
                "День 6\n(Сб)",
                "Кросс-пост со стримером + анонс эфира",
                "Репост нарезки партнёрского блогера и анонс вечернего стрима с разработчиком "
                "(ответы на вопросы, разбор рекордов игроков).",
                "«Заходи на стрим в 19:00 и активируй промокод из чата»",
                "≥ 120 зрителей онлайн; ≥ 250 активаций промокода",
            ],
            [
                "День 7\n(Вс)",
                "Пост-итоги недели + тизер обновления",
                "«Итоги первой недели работы ПВЗ»: инфографика (сколько коробок выдано, сколько "
                "свиней прогнано), благодарность игрокам и список исправлений по отзывам.",
                "«Оцени игру в RuStore — это помогает нам попасть в подборку недели»",
                "≥ 100 новых отзывов в сторе; удержание оценки ≥ 4,5★",
            ],
        ],
        col_widths_mm=[17, 30, 56, 36, 31],
        col_aligns=[
            WD_ALIGN_PARAGRAPH.CENTER,
            WD_ALIGN_PARAGRAPH.LEFT,
            WD_ALIGN_PARAGRAPH.LEFT,
            WD_ALIGN_PARAGRAPH.LEFT,
            WD_ALIGN_PARAGRAPH.LEFT,
        ],
        font_size_pt=9.0,
    )

    # ==========================================================================
    # ЭТАП 4
    # ==========================================================================
    add_heading_main(doc, "4. Планирование бюджета, ресурсов и сроков")

    add_heading_sub(doc, "4.1. Распределение маркетингового бюджета")
    add_body(
        doc,
        "Планирование выполнено на горизонт 3 месяцев (12 недель: подготовка к релизу, запуск в "
        "РФ/СНГ, оптимизация и подготовка к выходу в США). Суммарный маркетинговый бюджет принят "
        "на реалистичном для студенческого инди-проекта / микростудии уровне 300 000 рублей. "
        "При целевом показателе 12 000 установок за квартал (с учётом органики ASO, коротких видео "
        "и PR) расчётная усреднённая стоимость привлечения одного игрока (blended CPI) составляет "
        "25 рублей.",
    )

    add_table_caption(doc, "Таблица 8. Распределение маркетингового бюджета на 3 месяца")
    add_styled_table(
        doc,
        ["Статья расходов", "Назначение и состав работ", "Сумма, ₽", "Доля, %"],
        [
            [
                "Таргетированная и контекстная реклама (UA)",
                "Тестирование и масштабирование кампаний в VK Рекламе, РСЯ и RuStore Ads (цель: ~2 160 платных установок при CPI ~48,6 ₽)",
                "105 000",
                "35%",
            ],
            [
                "Работа с блогерами и стримерами",
                "10–12 интеграций с микро- и мид-блогерами YouTube / Twitch / Telegram / VK (средний чек 6–8 тыс. ₽; цель: ~1 920 установок)",
                "75 000",
                "25%",
            ],
            [
                "Производство контента и ASO-графика",
                "Монтаж релизного трейлера, 12–15 рекламных видеокреативов, 2 комплекта иконок и скриншотов для A/B-тестов",
                "45 000",
                "15%",
            ],
            [
                "Резервный фонд",
                "Оперативное масштабирование самой результативной рекламной связки и покрытие непредвиденных расходов",
                "30 000",
                "10%",
            ],
            [
                "Инструменты аналитики, ASO и трекинга",
                "Подписки на ASO-аналитику (ASOdesk / AppMagic базовый тариф), трекинг ссылок и расширенные отчёты (AppMetrica / Firebase — бесплатно)",
                "24 000",
                "8%",
            ],
            [
                "PR, посевы и комьюнити-активности",
                "Посевы в профильных Telegram-каналах об инди-играх, призовой фонд UGC-конкурсов и промо-наборов",
                "21 000",
                "7%",
            ],
            [
                ("Итого за 3 месяца", True),
                ("Комплексная кампания запуска (прогноз: 12 000 установок, blended CPI ≈ 25 ₽)", True),
                ("300 000", True),
                ("100%", True),
            ],
        ],
        col_widths_mm=[42, 84, 24, 20],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.CENTER],
        font_size_pt=9.5,
    )

    budget_img = os.path.join(MAT_DIR, "budget_chart.png")
    if os.path.exists(budget_img):
        add_figure(
            doc,
            budget_img,
            "Рисунок 2. Структура маркетингового бюджета и прогноз привлечения установок по каналам (3 месяца)",
            width_mm=164,
        )

    add_heading_sub(doc, "4.2. Распределение человеческих ресурсов и ролей")
    add_body(
        doc,
        "Для сохранения экономической эффективности инди-команды часть управленческих и "
        "продуктовых функций выполняется автором проекта, а узкоспециализированные задачи "
        "(настройка рекламных кабинетов, монтаж видеокреативов и ASO-аудит) закрываются "
        "проектным привлечением специалистов на частичную занятость.",
    )

    add_table_caption(doc, "Таблица 9. Распределение ролей и зон ответственности в команде продвижения")
    add_styled_table(
        doc,
        ["Роль", "Формат занятости", "Ключевые обязанности и зона ответственности"],
        [
            [
                "Руководитель проекта / Разработчик (автор)",
                "Полная (внутренняя)",
                "Утверждение стратегии и бюджета, интеграция SDK аналитики (AppMetrica / Firebase) и "
                "биллинга RuStore Pay, публикация билдов, участие в девлогах на DTF и стримах, выпуск патчей по фидбэку.",
            ],
            [
                "Маркетолог / ASO-специалист",
                "Частичная (проектно)",
                "Сбор семантического ядра (RU/EN), оформление страниц в RuStore / Google Play / App Store, "
                "A/B-тесты иконок, переговоры с блогерами, подача заявок на фичеринг и контроль KPI.",
            ],
            [
                "Контент-мейкер / SMM-монтажёр",
                "Частичная (проектно)",
                "Запись геймплейных сцен, монтаж трейлера, 12–15 рекламных креативов и ежедневных "
                "VK Клипов / Shorts, ведение сообщества VK и Telegram, модерация UGC-конкурса.",
            ],
            [
                "Таргетолог / UA-менеджер",
                "Проектная (с 5-й нед.)",
                "Настройка и ведение рекламных кампаний в VK Рекламе, РСЯ и RuStore Ads, ежедневный "
                "контроль CPI / CTR, отключение неэффективных связок и масштабирование лучших креативов.",
            ],
            [
                "Продуктовый аналитик (совмещение)",
                "Совмещается с разработчиком / маркетологом",
                "Контроль воронки обучения, Retention D1/D7/D14, конверсии в просмотр rewarded-видео "
                "и покупки IAP, еженедельный отчёт по ROMI и готовности к Soft Launch в США.",
            ],
        ],
        col_widths_mm=[38, 32, 100],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_heading_sub(doc, "4.3. Календарный план-график реализации")
    add_body(
        doc,
        "Календарный план охватывает 12 недель и разбит на три последовательные фазы: Pre-launch "
        "(недели 1–4 — подготовка аналитики, ASO, креативов и прогрев аудитории), Launch в РФ/СНГ "
        "(недели 5–8 — релиз, релизная неделя контента, волна блогеров и старт платного UA) и "
        "Post-launch / подготовка выхода в США (недели 9–12 — оптимизация воронки, масштабирование "
        "из резерва и локализация ассетов на английский язык).",
    )

    add_table_caption(doc, "Таблица 10. Календарный план-график маркетинговых активностей (12 недель)")
    add_styled_table(
        doc,
        ["Этап / период", "Основные задачи", "Контрольный результат (Milestone)"],
        [
            [
                "Pre-launch\n(Недели 1–4)",
                "Интеграция AppMetrica, Firebase и RuStore Pay; сбор ASO-семантики; запись трейлера и "
                "первых 10 клипов; старт сообщества VK и Telegram; публикация девлога на DTF; "
                "договорённости с 10–12 блогерами; заявка на фичеринг в RuStore.",
                "Опубликованная страница предрегистрации, ≥ 500 подписчиков в соцсетях, готовый "
                "пак из 12 креативов и подтверждённый график выходов у блогеров.",
            ],
            [
                "Launch в РФ/СНГ\n(Недели 5–8)",
                "Публичный релиз в RuStore и Google Play; выполнение контент-плана 1-й недели (табл. 7); "
                "волна интеграций у блогеров; запуск тестовых кампаний VK Реклама / РСЯ; A/B-тест "
                "иконки; сбор отзывов и выпуск патча 1.1 по голосованию комьюнити.",
                "≥ 6 500 установок за 4 недели, CPI ≤ 50 ₽, D1 Retention ≥ 35%, D7 ≥ 12%, "
                "рейтинг в сторе ≥ 4,5★.",
            ],
            [
                "Оптимизация и подготовка США\n(Недели 9–12)",
                "Масштабирование лучших рекламных связок за счёт резервного фонда (30 тыс. ₽); вторая "
                "волна микростримеров; обновление креативов против выгорания; полная EN-локализация "
                "текстов, вывесок ПВЗ и ASO-карточки под США; подготовка билда для App Store (iOS).",
                "Суммарно ≥ 12 000 установок (blended CPI ≈ 25 ₽), подтверждённая монетизация "
                "и готовый локализованный билд для Soft Launch в США.",
            ],
        ],
        col_widths_mm=[30, 86, 54],
        col_aligns=[WD_ALIGN_PARAGRAPH.CENTER, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    gantt_img = os.path.join(MAT_DIR, "timeline_gantt.png")
    if os.path.exists(gantt_img):
        add_figure(
            doc,
            gantt_img,
            "Рисунок 3. Календарный план-график реализации маркетинговой кампании Very Wild Berries (12 недель)",
            width_mm=164,
        )

    # ==========================================================================
    # ЗАКЛЮЧЕНИЕ
    # ==========================================================================
    add_heading_main(doc, "Заключение")
    add_body(
        doc,
        "В результате выполнения практической работы разработан комплексный план продвижения "
        "мобильной версии игрового приложения Very Wild Berries. На основе открытых отраслевых "
        "исследований (Sensor Tower, Newzoo, Mediascope, НАФИ, РВИ, RuStore) определены три "
        "перспективных региона и выполнен сравнительный SWOT-анализ для рынков России/СНГ и США, "
        "обосновывающий поэтапный выход: первичный запуск и валидация экономики на домашнем рынке "
        "с последующим масштабированием в Tier-1 регионы.",
    )
    add_body(
        doc,
        "Целевая аудитория сегментирована на три группы (молодёжное ядро 16–25 лет, работающие "
        "горожане 26–35 лет и вирусный сегмент клипмейкеров), сформулированы УТП для РФ и "
        "международного рынка, выбрана гибридказуальная F2P-модель монетизации и составлена "
        "пятикомпонентная стратегия каналов с измеримыми KPI, включая подробный контент-план "
        "для VK на первую неделю после релиза. Бюджет кампании в размере 300 000 рублей на 12 "
        "недель распределён по шести статьям, увязан с составом команды и календарным графиком "
        "и ориентирован на достижение 12 000 установок при blended CPI около 25 рублей.",
    )

    add_heading_main(doc, "Список использованных источников")
    sources = [
        "1. Лекция 1. Технологии распространения игрового контента: учебно-методические материалы курса СДО Московского Политеха, 2026.",
        "2. Sensor Tower. State of Gaming / State of Mobile 2025–2026: отраслевой отчёт по глобальному и американскому рынку мобильных игр.",
        "3. Newzoo. Global Games Market Report 2025–2026: объём мирового рынка видеоигр, динамика CPI и монетизации.",
        "4. RuStore, Mediascope, НАФИ, РВИ. Открытые данные по аудитории мобильного гейминга и динамике российского магазина приложений RuStore (2025–2026).",
        "5. Документация проекта Very Wild Berries (GameDesign.md, LandfallVisualResearch.md, проект Unity 6 URP).",
    ]
    for s in sources:
        add_body(doc, s, space_after_pt=2)

    doc.save(OUT_DOCX)
    print(f"Saved report successfully: {OUT_DOCX}")


if __name__ == "__main__":
    build()
