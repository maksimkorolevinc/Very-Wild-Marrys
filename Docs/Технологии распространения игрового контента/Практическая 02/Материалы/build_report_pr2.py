import os
import shutil
import docx
from docx.shared import Mm, Pt
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import qn, nsdecls

TEMPLATE_PATH = r"c:\Projects\Very Wild Berries\Docs\Методы оптимизации игровых проектов\Лабораторная 05\Отчёт_ЛР5.docx"
BASE_DIR = r"c:\Projects\Very Wild Berries\Docs\Технологии распространения игрового контента\Практическая 02"
MAT_DIR = os.path.join(BASE_DIR, "Материалы")
OUT_DOCX = os.path.join(BASE_DIR, "ТРИК_ПР2_Королев._М.А._231-336.docx")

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


def set_cell_margins(cell, top=60, bottom=60, left=95, right=95):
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


def add_listing(doc, caption_text, code_text):
    p_cap = doc.add_paragraph(caption_text, style="Caption")
    p_cap.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_cap.paragraph_format.space_before = Pt(8)
    p_cap.paragraph_format.space_after = Pt(4)
    p_cap.paragraph_format.keep_with_next = True

    table = doc.add_table(rows=1, cols=1)
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    set_table_borders(table, color="595959", sz="4")

    total_dxa = int(170 * 56.6929)
    tblPr = table._tbl.tblPr
    for old in tblPr.findall(qn("w:tblW")):
        tblPr.remove(old)
    tblW = OxmlElement("w:tblW")
    tblW.set(qn("w:w"), str(total_dxa))
    tblW.set(qn("w:type"), "dxa")
    tblPr.append(tblW)

    row = table.rows[0]
    set_row_cant_split(row)
    cell = row.cells[0]
    cell.width = Mm(170)
    set_cell_shading(cell, "FAFBFB")
    set_cell_margins(cell, top=80, bottom=80, left=120, right=120)

    p = cell.paragraphs[0]
    p.style = doc.styles["Normal"]
    p.alignment = WD_ALIGN_PARAGRAPH.LEFT
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    p.paragraph_format.line_spacing = 1.08
    r = p.add_run(code_text.strip("\n"))
    r.font.name = "Consolas"
    r.font.size = Pt(9.0)

    sp = doc.add_paragraph(style="Normal")
    sp.paragraph_format.space_before = Pt(0)
    sp.paragraph_format.space_after = Pt(4)


def add_figure(doc, img_path, caption_text, width_mm=166):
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


def add_styled_table(doc, headers, rows, col_widths_mm, col_aligns=None, font_size_pt=9.5):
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
        set_cell_margins(cell, top=65, bottom=65, left=90, right=90)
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
            set_cell_margins(cell, top=55, bottom=55, left=90, right=90)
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

    # 1. Update Title Page
    p0 = doc.paragraphs[0]._element
    p1 = doc.paragraphs[1]._element
    r_date = replace_textbox_text(p0, "18.11.2026", "17.12.2026")
    r_type = replace_textbox_text(p0, "ЛАБОРАТОРНАЯ", "ПРАКТИЧЕСКАЯ РАБОТА № _____")
    r_grp = replace_textbox_text(p0, "231-337", "Выполнил(а): студент(ка) группы 231-336")
    r_topic = replace_textbox_text(p1, "Оптимизация работы", "Локализация игрового контента")
    r_disc = replace_textbox_text(p1, "Методы оптимизации", "Технологии распространения игрового контента")
    r_num = replace_textbox_text(p1, "5", "2")
    print(f"Title replacements -> date:{r_date}, type:{r_type}, grp:{r_grp}, topic:{r_topic}, disc:{r_disc}, num:{r_num}")

    # 2. Clear body after P1 except final <w:sectPr>
    body = doc.element.body
    for el in list(body)[2:]:
        if el.tag.split("}")[-1] != "sectPr":
            body.remove(el)

    # 3. Report content
    add_heading_main(doc, "Цель работы и выбор целевого региона")
    add_body(
        doc,
        "Реализовать и верифицировать двуязычную локализацию игрового проекта Very Wild Berries "
        "(Unity 6000.6.0f1, Universal Render Pipeline) на русский (ru-RU) и английский (en-US) языки "
        "в соответствии с выбранным в практической работе № 1 приоритетным регионом международного "
        "масштабирования (США). Обеспечить перевод главного меню, настроек, игрового HUD, диалогов, "
        "системных сообщений и графических вывесок 3D-интерьера с сохранением выбора пользователя "
        "между запусками.",
        bold_prefix="Цель работы. ",
    )
    add_body(
        doc,
        "Согласно теоретическому материалу курса (Лекция 2), локализация игрового контента "
        "включает языковую, культурную и графическую адаптацию, а выход на рынок США (английский "
        "язык) обеспечивает наибольший глобальный охват и платёжеспособность аудитории при условии "
        "корректного перевода интерфейса и замены региональных графических указателей. В проекте "
        "Very Wild Berries вместо тяжеловесного конвейера Unity Localization Package на базе "
        "Addressables спроектирован собственный легковесный модуль Game.Localization (с отдельной "
        "сборкой Game.Localization.asmdef в папке Assets/Game/Localization): он обеспечивает "
        "синхронное переключение языков без задержек подгрузки, интегрируется со всеми TextMeshPro "
        "экранами, ScriptableObject-конфигами (диалоги, товары, персонажи) и поддерживает "
        "экспорт/ведение пар переводов при последующем подключении CAT-платформ (SmartCAT, POEditor).",
    )

    # ==========================================================================
    # РАЗДЕЛ 1
    # ==========================================================================
    add_heading_main(doc, "1. Подготовка проекта и система переключения языка")
    add_body(
        doc,
        "Подсистема локализации выделена в самостоятельный модуль Assets/Game/Localization/Runtime "
        "с собственной сборкой Game.Localization.asmdef, к которой подключены модули UI, диалогов, "
        "терминала заказов, магазина, актёров и 3D-мира (всего 29 C#-скриптов проекта). Все "
        "текстовые элементы интерфейса переведены на компонент TextMeshProUGUI со шрифтовым атласом "
        "LiberationSans SDF, содержащим полные наборы глифов кириллицы и латиницы.",
    )

    add_table_caption(doc, "Таблица 1. Архитектура подсистемы локализации проекта Very Wild Berries")
    add_styled_table(
        doc,
        ["Компонент / скрипт", "Расположение", "Назначение и роль в системе"],
        [
            [
                "GameLocale (GameLanguage)",
                "Assets/Game/Localization/Runtime/GameLocale.cs",
                "Центральный сервис локали: перечисление Russian/English, CultureInfo (ru-RU / en-US), "
                "сохранение в PlayerPrefs (VWM.Settings.Language), автозагрузка на старте и событие Changed.",
            ],
            [
                "LocalizedText",
                "Assets/Game/Localization/Runtime/LocalizedText.cs",
                "Сериализуемая структура (russian, english) со свойством Value и безопасным fallback "
                "на русский при пустом переводе; используется в UI, диалогах и ScriptableObject.",
            ],
            [
                "LocalizedLabels",
                "Assets/Game/Localization/Runtime/LocalizedLabels.cs",
                "Компонент автоматического обновления всех статических TMP_Text меток экрана или "
                "префаба по подписке на GameLocale.Changed (13 групп, 58 меток в Store.unity).",
            ],
            [
                "LanguageSettingView",
                "Assets/Game/UI/Runtime/MainMenu/LanguageSettingView.cs",
                "Визуальный переключатель языка («Русский» / «English») в окне SettingsMenu с "
                "цветовой индикацией активной локали, доступный из главного меню и меню паузы.",
            ],
            [
                "LocalizedWorldSigns и LocalizedDecal",
                "Localization/Runtime/LocalizedWorldSigns.cs,\nWorld/Runtime/LocalizedDecal.cs",
                "Графическая локализация 3D-среды: подмена материалов на 5 мировых вывесках "
                "интерьера и 2 URP-декалях (DecalProjector) при переключении языка.",
            ],
        ],
        col_widths_mm=[38, 52, 80],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.5,
    )

    add_body(
        doc,
        "Инициализация языка выполняется автоматически до загрузки сцен через атрибут "
        "RuntimeInitializeOnLoadMethod(SubsystemRegistration). При изменении языка метод "
        "SetLanguage записывает индекс выбранной локали в PlayerPrefs, вызывает PlayerPrefs.Save() "
        "и безопасно уведомляет всех подписчиков события GameLocale.Changed (Листинг 1).",
    )

    add_listing(
        doc,
        "Листинг 1. Управление локалью и сохранение выбора пользователя (GameLocale.cs)",
        """public static class GameLocale
{
    public const string PreferenceKey = "VWM.Settings.Language";
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public static GameLanguage Language { get; private set; }
    public static CultureInfo Culture => Language == GameLanguage.English ? English : Russian;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        Changed = null;
        Language = PlayerPrefs.GetInt(PreferenceKey, 0) == (int)GameLanguage.English
            ? GameLanguage.English : GameLanguage.Russian;
    }

    public static void SetLanguage(GameLanguage language)
    {
        if (Language == language) return;
        Language = language;
        PlayerPrefs.SetInt(PreferenceKey, (int)language);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static string Text(string russian, string english) =>
        Language == GameLanguage.English && !string.IsNullOrEmpty(english)
            ? english : russian ?? string.Empty;
}""",
    )

    add_body(
        doc,
        "Экран настроек SettingsMenu содержит встроенный блок выбора языка LanguageSettingView "
        "(кнопки «Русский» и «English» с мгновенной перерисовкой всех подписей и подсветкой "
        "активной кнопки). Переключение доступно как до старта смены (из главного меню), так и "
        "непосредственно во время игры через меню паузы без сброса игрового прогресса (Рисунок 1).",
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pair_02_settings.png"),
        "Рисунок 1. Экран настроек Very Wild Berries с переключателем языка (слева — ru-RU, справа — en-US)",
        width_mm=166,
    )

    # ==========================================================================
    # РАЗДЕЛ 2
    # ==========================================================================
    add_heading_main(doc, "2. Локализация элементов пользовательского интерфейса")
    add_body(
        doc,
        "Все статические подписи экранов главного меню, настроек, меню паузы, экрана окончания "
        "смены, телефонного магазина и терминала привязаны через компонент LocalizedLabels "
        "(Листинг 2). Каждый элемент хранит ссылку на TMP_Text и структуру LocalizedText с русской "
        "и английской версиями строки. Подписка в OnEnable и отписка в OnDisable исключают утечки "
        "ссылок и гарантируют мгновенное обновление текста на всех активных панелях.",
    )

    add_listing(
        doc,
        "Листинг 2. Структура переводов LocalizedText и автообновление UI (LocalizedLabels.cs)",
        """[Serializable]
public struct LocalizedText
{
    [SerializeField, TextArea] private string russian;
    [SerializeField, TextArea] private string english;
    public string Value => GameLocale.Text(russian, english);
}

[DisallowMultipleComponent]
public sealed class LocalizedLabels : MonoBehaviour
{
    [Serializable]
    private struct Label { public TMP_Text target; public LocalizedText caption; }

    [SerializeField] private Label[] labels = Array.Empty<Label>();

    private void OnEnable() { GameLocale.Changed += Refresh; Refresh(); }
    private void OnDisable() => GameLocale.Changed -= Refresh;

    private void Refresh()
    {
        foreach (var label in labels)
            if (label.target != null)
                label.target.text = label.caption.Value;
    }
}""",
    )

    add_body(
        doc,
        "Аудит сцены Store.unity показал наличие 13 групп LocalizedLabels, объединяющих 58 "
        "статических текстовых меток TextMeshPro (LiberationSans SDF). В таблице 2 приведены "
        "основные пары переводов пользовательских меню и системных экранов.",
    )

    add_table_caption(doc, "Таблица 2. Переводы основных экранов пользовательского интерфейса (Store.unity)")
    add_styled_table(
        doc,
        ["Экран / группа UI", "Элемент интерфейса", "Русский (ru-RU)", "English (en-US)"],
        [
            ["Главное меню\n(Main Menu)", "Кнопка запуска\nКнопка настроек\nКнопка выхода", "Играть\nНастройки\nВыйти из игры", "Play\nSettings\nQuit Game"],
            ["Меню настроек\n(Settings)", "Заголовок / громкость\nЗвуки / музыка\nЧувствительность мыши\nПолный экран / разрешение\nВыбор языка / выход", "Настройки / Общая громкость\nЗвуковые эффекты / Музыка\nЧувствительность мыши\nПолный экран / Разрешение\nЯзык / Назад", "Settings / Master Volume\nSound Effects / Music\nMouse Sensitivity\nFullscreen / Resolution\nLanguage / Back"],
            ["Меню паузы\n(PauseMenu)", "Заголовок\nПродолжить / Настройки\nВозврат в меню", "Пауза\nПродолжить / Настройки\nВыйти в меню", "Paused\nResume / Settings\nMain Menu"],
            ["Окончание смены\n(Game Over Screen)", "Заголовок экрана\nИтоговое время смены\nКнопки навигации", "Смена окончена\nВремя смены\nВ меню / Выйти из игры", "Shift Complete\nShift Time\nMain Menu / Quit Game"],
            ["Телефонный магазин\n(Phone Shop)", "Заголовки экранов\nПодтверждение покупки\nКнопки действий", "Телефон / Магазин / Покупка\nПОДТВЕРЖДЕНИЕ\nКупить / Отмена / Закрыть", "Phone / Shop / Purchase\nCONFIRM\nBuy / Cancel / Close"],
        ],
        col_widths_mm=[34, 42, 49, 45],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.0,
    )

    add_body(
        doc,
        "На рисунке 2 показан результат переключения языка в главном меню игры: одновременно с "
        "кнопками меню («Играть / Настройки / Выйти из игры» ↔ «Play / Settings / Quit Game») "
        "обновляются и видимые на заднем плане графические вывески пункта выдачи.",
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pair_01_main_menu.png"),
        "Рисунок 2. Главное меню Very Wild Berries и входные вывески 3D-сцены в локалях ru-RU и en-US",
        width_mm=166,
    )

    # ==========================================================================
    # РАЗДЕЛ 3
    # ==========================================================================
    add_heading_main(doc, "3. Локализация игровых элементов, системных сообщений и 3D-вывесок")
    add_body(
        doc,
        "Помимо статических меню, локализация охватывает динамические внутриигровые тексты и "
        "системные сообщения: шкалы игрового HUD (Стресс / Репутация), контекстные подсказки "
        "взаимодействия («Поднять» / «Pick Up»), всплывающие уведомления о результате действия "
        "(ActionFeedbackView: «ГОТОВО» / «DONE», «ОШИБКА» / «FAILED»), статусы и инструкции "
        "рабочего терминала заказов (OrderComputerView), реплики 7 диалогов покупателей и "
        "грабителей (DialogueDefinition / DialoguePresenter), а также карточки 10 предметов и "
        "9 предложений магазина в телефоне.",
    )
    add_body(
        doc,
        "Особое внимание уделено графической и культурной локализации окружения (раздел «Изменение "
        "графического и визуального контента» Лекции 2). Компонент LocalizedWorldSigns автоматически "
        "подменяет материалы на 5 поверхностях 3D-интерьера (входной баннер выдачи, напольная "
        "разметка зоны приёмки, лицевая панель стойки, вывеска примерочных и памятка «Свиней в "
        "примерочные не пускать» / «No pigs in the fitting rooms»), а компонент LocalizedDecal "
        "переключает материалы на двух URP-декалях служебных дверей («ТОЛЬКО ДЛЯ ПЕРСОНАЛА!» ↔ "
        "«STAFF ONLY!»). Это устраняет кириллические артефакты в 3D-мире при запуске английской версии.",
    )

    add_table_caption(doc, "Таблица 3. Локализация игровых элементов, системных сообщений и 3D-вывесок")
    add_styled_table(
        doc,
        ["Подсистема", "Элемент / материал", "Русский (ru-RU)", "English (en-US)"],
        [
            ["Игровой HUD", "Шкалы состояния\nПодсказка подбора", "Стресс / Репутация\nПоднять", "Stress / Reputation\nPick Up"],
            ["Системные сообщения\n(ActionFeedbackView)", "Успешное действие\nПровал действия", "ГОТОВО\nОШИБКА", "DONE\nFAILED"],
            ["Рабочий терминал\n(OrderComputerView)", "Статусы смены\nДействие возврата\nПодсказка управления", "ОЖИДАНИЕ КЛИЕНТА / ГОТОВ К ВЫДАЧЕ / ВОЗВРАТ ТОВАРА\nОформить возврат\nF · Работа с терминалом", "WAITING FOR CUSTOMER / READY FOR PICKUP / ORDER RETURN\nProcess Return\nF · Use Terminal"],
            ["Диалоги\n(DialoguePresenter,\n7 ассетов)", "Имя говорящего\nПример реплики\nКнопки диалога", "Покупатель\n«Здравствуйте! Я за своим заказом. Вот телефон с кодом.»\n[ЛКМ] Дальше / Пропустить", "Customer\n«Hi! I'm here for my order. Here's the code on my phone.»\n[LMB] Next / Skip"],
            ["Мировые вывески\n(LocalizedWorldSigns,\n5 поверхностей)", "Баннер входа\nПримерочные\nПамятка в зале\nЗона приёмки / стойка", "Выдача заказов →\nПримерочные\nСвиней в примерочные не пускать\nStore_Print_* (RU)", "Order pickup →\nFitting Rooms\nNo pigs in the fitting rooms\nStore_Print_*_English"],
            ["Мировые декали\n(LocalizedDecal, 2 шт.)", "Служебные двери\n(DecalProjector)", "ТОЛЬКО ДЛЯ ПЕРСОНАЛА!\n(Store_Decal_Staff_Only_Russian)", "STAFF ONLY!\n(Staff_Only_1_Decal)"],
        ],
        col_widths_mm=[35, 35, 51, 49],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT],
        font_size_pt=9.0,
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pair_03_gameplay.png"),
        "Рисунок 3. Игровой HUD, активный диалог покупателя и локализованные вывески зала («Примерочные» ↔ «Fitting Rooms»)",
        width_mm=166,
    )

    add_figure(
        doc,
        os.path.join(MAT_DIR, "pair_04_gameover.png"),
        "Рисунок 4. Системный экран окончания смены («Смена окончена» ↔ «Shift Complete»)",
        width_mm=166,
    )

    # ==========================================================================
    # РАЗДЕЛ 4
    # ==========================================================================
    add_heading_main(doc, "4. Тестирование и верификация локализации")
    add_body(
        doc,
        "Проверка корректности локализации проведена в Unity 6000.6.0f1 на игровой сцене "
        "Assets/Game/Scenes/Game/Store.unity тремя взаимодополняющими способами: автоматическими "
        "PlayMode-тестами NUnit (LocalizationPlayModeTests), программной проверкой геометрии всех "
        "активных текстовых компонентов TextMeshProUGUI и визуальным контролем парных снимков "
        "Game View в обеих локалях.",
    )
    add_body(
        doc,
        "Автоматический тестовый набор LocalizationPlayModeTests выполнен через Unity CLI "
        "(результат: 2 из 2 тестов пройдены за 2,84 с, ошибок 0). Тест "
        "LanguageButtonsUpdateBothMenusAndSaveTheChoice подтвердил переключение языка кнопками "
        "в главном меню и в меню паузы с сохранением значения в PlayerPrefs (0 — Russian, 1 — English). "
        "Тест AnOpenDialogueAndReturnKeepTheirStateWhileTextAndSignsChange подтвердил смену языка "
        "на лету прямо во время открытого диалога и оформления возврата № 0431: текст реплики, "
        "имя говорящего («Покупатель» → «Customer»), статус терминала («ВОЗВРАТ ТОВАРА» → «ORDER "
        "RETURN»), кнопка возврата, системный попап («ОШИБКА» → «FAILED»), все 5 мировых вывесок "
        "и 2 декали обновились синхронно без сброса состояния диалога и номера заказа.",
    )
    add_body(
        doc,
        "Дополнительный скрипт верификации границ UI проанализировал 184 активных компонента "
        "TextMeshProUGUI на четырёх экранах в русской и английской локалях (проверка свойств "
        "isTextTruncated, isTextOverflowing и сопоставление preferredWidth с шириной RectTransform): "
        "зафиксировано 0 переполнений и 0 обрезаний текста, кодировка кириллицы и латиницы в "
        "LiberationSans SDF отображается без дефектов.",
    )

    add_table_caption(doc, "Таблица 4. Результаты тестирования и соответствие критериям оценки")
    add_styled_table(
        doc,
        ["Критерий оценки (СДО)", "Способ проверки в Store.unity", "Фактический результат", "Статус"],
        [
            [
                "Главное меню переведено на оба языка",
                "PlayMode-тест + парный снимок Game View (Рис. 2)",
                "Все кнопки меню («Играть/Настройки/Выйти из игры» ↔ «Play/Settings/Quit Game») и настройки переведены",
                ("Выполнено", True),
            ],
            [
                "Игровой интерфейс отображает правильный язык",
                "PlayMode-тест + парный снимок HUD, диалога и зала (Рис. 3)",
                "Обновляются HUD (Стресс/Репутация), диалоги (7 ассетов), терминал, магазин, 5 вывесок и 2 декали",
                ("Выполнено", True),
            ],
            [
                "Системные сообщения переводятся корректно",
                "PlayMode-тест (ActionFeedbackView, OrderComputerView) + Рис. 4",
                "Переводятся «Смена окончена» ↔ «Shift Complete», «ГОТОВО/ОШИБКА» ↔ «DONE/FAILED», статусы терминала",
                ("Выполнено", True),
            ],
            [
                "Выбор языка сохраняется между запусками",
                "Проверка PlayerPrefs (VWM.Settings.Language) + Initialize()",
                "Запись/чтение индекса подтверждены (RU = 0, EN = 1); локаль восстанавливается при старте",
                ("Выполнено", True),
            ],
            [
                "Текст не выходит за границы кнопок",
                "Автопроверка 184 TMP_Text (isTextTruncated/Overflowing) + визуальный контроль",
                "Зафиксировано 0 выходов за границы и 0 обрезаний текста на всех проверенных экранах RU и EN",
                ("Выполнено", True),
            ],
        ],
        col_widths_mm=[38, 46, 62, 24],
        col_aligns=[WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.LEFT, WD_ALIGN_PARAGRAPH.CENTER],
        font_size_pt=9.0,
    )

    # ==========================================================================
    # ЗАКЛЮЧЕНИЕ И ИСТОЧНИКИ
    # ==========================================================================
    add_heading_main(doc, "Заключение")
    add_body(
        doc,
        "В рамках практической работы реализована и верифицирована двуязычная система "
        "локализации игрового проекта Very Wild Berries (русский и английский языки для "
        "подготовки выхода на рынок США). Созданная архитектура Game.Localization на базе "
        "TextMeshPro (LiberationSans SDF), центрального сервиса GameLocale с сохранением в "
        "PlayerPrefs, компонента динамического обновления LocalizedLabels и средств графической "
        "локализации 3D-среды (LocalizedWorldSigns, LocalizedDecal) охватывает 58 статических "
        "меток в 13 UI-группах, динамические системные сообщения, 7 диалогов, 10 предметов, "
        "9 предложений магазина, 5 мировых вывесок и 2 URP-декали.",
    )
    add_body(
        doc,
        "Автоматические PlayMode-тесты LocalizationPlayModeTests (2/2 пройдены за 2,84 с), "
        "инструментальная проверка 184 текстовых компонентов (0 переполнений) и визуальная "
        "оценка парных снимков Game View подтвердили полное выполнение всех критериев задания.",
    )

    add_heading_main(doc, "Список использованных источников")
    sources = [
        "1. Лекция 2. Локализация игрового контента: учебно-методические материалы курса СДО Московского Политеха, 2026.",
        "2. Unity Technologies. Unity Localization Package Documentation (com.unity.localization) & TextMeshPro Manual — docs.unity3d.com.",
        "3. Исходный код модуля локализации Very Wild Berries: Assets/Game/Localization/Runtime/ (GameLocale.cs, LocalizedText.cs, LocalizedLabels.cs, LocalizedWorldSigns.cs), LocalizedDecal.cs, LanguageSettingView.cs и LocalizationPlayModeTests.cs.",
    ]
    for s in sources:
        add_body(doc, s, space_after_pt=2)

    doc.save(OUT_DOCX)
    print(f"Saved PR2 DOCX: {OUT_DOCX}")


if __name__ == "__main__":
    build()
