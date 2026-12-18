import os
import shutil
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
import matplotlib.patches as mpatches
import numpy as np

OUT_DIR = r"c:\Projects\Very Wild Berries\Docs\Технологии распространения игрового контента\Практическая 01\Материалы"
os.makedirs(OUT_DIR, exist_ok=True)

# Copy game screenshot for Figure 1
src_shot = r"c:\Projects\Very Wild Berries\Docs\Verification\StoreStyleStudy\OriginalPalette\GameView.png"
dst_shot = os.path.join(OUT_DIR, "GameView.png")
if os.path.exists(src_shot):
    shutil.copy2(src_shot, dst_shot)

plt.rcParams['font.family'] = 'DejaVu Sans'
plt.rcParams['axes.edgecolor'] = '#CBD5E1'
plt.rcParams['axes.linewidth'] = 0.8

# ==============================================================================
# Figure 2: Budget Distribution & Projected Installs (3 months, 300 000 RUB)
# ==============================================================================
fig, (ax1, ax2) = plt.subplots(1, 2, figsize=(11.5, 4.4), gridspec_kw={'width_ratios': [1.25, 1.0]})
fig.patch.set_facecolor('white')

categories = [
    "Таргетированная\nи контекстная реклама",
    "Инфлюенсеры\nи стримеры",
    "Производство контента\nи ASO-графика",
    "Резервный фонд\n(масштабирование)",
    "Аналитика, ASO\nи трекинг",
    "PR, посевы\nи конкурсы"
]
amounts = [105, 75, 45, 30, 24, 21]  # тыс. руб. (total 300)
shares = [a / 300 * 100 for a in amounts]
colors_1 = ['#2F5496', '#3B6CB7', '#5B8FD9', '#7A99AC', '#94B0C2', '#B2C6D5']

y_pos = np.arange(len(categories))
bars1 = ax1.barh(y_pos, amounts, height=0.62, color=colors_1, edgecolor='none')
ax1.set_yticks(y_pos)
ax1.set_yticklabels(categories, fontsize=9.2, color='#1E293B')
ax1.invert_yaxis()
ax1.set_xlim(0, 148)
ax1.set_xlabel("Сумма, тыс. руб.", fontsize=9.5, color='#334155', labelpad=6)
ax1.set_title("Распределение бюджета (итого 300 тыс. руб.)", fontsize=10.8, fontweight='bold', color='#1E293B', pad=10)
ax1.grid(axis='x', linestyle='--', alpha=0.45, color='#94A3B8')
ax1.set_axisbelow(True)
ax1.spines['top'].set_visible(False)
ax1.spines['right'].set_visible(False)

for bar, val, pct in zip(bars1, amounts, shares):
    ax1.text(val + 2.5, bar.get_y() + bar.get_height() / 2,
             f"{val} тыс. ₽ ({pct:.0f}%)",
             va='center', ha='left', fontsize=8.8, fontweight='bold', color='#1E293B')

# Right panel: Projected Installs by Source (total ~12 000 installs target)
channels = [
    "ASO и органика\n(RuStore / GP / AS)",
    "Короткие видео\n(VK Клипы / Shorts)",
    "Таргет и реклама\n(VK / РСЯ / RuStore)",
    "Блогеры и стримы\n(YouTube / Twitch)",
    "PR и фичеринг\n(DTF / подборки)"
]
installs = [3600, 2880, 2160, 1920, 1440]  # sum = 12 000 (30%, 24%, 18%, 16%, 12% = 100%)
colors_2 = ['#44546A', '#5B708B', '#2F5496', '#3B6CB7', '#7A99AC']

y_pos2 = np.arange(len(channels))
bars2 = ax2.barh(y_pos2, installs, height=0.60, color=colors_2, edgecolor='none')
ax2.set_yticks(y_pos2)
ax2.set_yticklabels(channels, fontsize=9.2, color='#1E293B')
ax2.invert_yaxis()
ax2.set_xlim(0, 4700)
ax2.set_xlabel("Прогноз установок за 3 мес., шт.", fontsize=9.5, color='#334155', labelpad=6)
ax2.set_title("Прогноз привлечения (цель: 12 000 установок)", fontsize=10.8, fontweight='bold', color='#1E293B', pad=10)
ax2.grid(axis='x', linestyle='--', alpha=0.45, color='#94A3B8')
ax2.set_axisbelow(True)
ax2.spines['top'].set_visible(False)
ax2.spines['right'].set_visible(False)

for bar, val in zip(bars2, installs):
    pct = val / sum(installs) * 100
    ax2.text(val + 80, bar.get_y() + bar.get_height() / 2,
             f"{val:,} ({pct:.0f}%)".replace(",", " "),
             va='center', ha='left', fontsize=8.8, fontweight='bold', color='#1E293B')

plt.tight_layout(w_pad=2.2)
fig.savefig(os.path.join(OUT_DIR, "budget_chart.png"), dpi=300, bbox_inches='tight', facecolor='white')
plt.close(fig)

# ==============================================================================
# Figure 3: 12-Week Marketing Campaign Gantt Chart
# ==============================================================================
fig, ax = plt.subplots(figsize=(11.2, 4.6))
fig.patch.set_facecolor('white')

tasks = [
    ("Аналитика, SDK и ASO-подготовка", [(1, 3, 'pre'), (5, 4, 'launch'), (9, 4, 'post')]),
    ("Производство трейлера и креативов", [(1, 4, 'pre'), (6, 2, 'launch'), (10, 2, 'post')]),
    ("Соцсети (VK Клипы, Telegram, Shorts)", [(2, 3, 'pre'), (5, 4, 'launch'), (9, 4, 'post')]),
    ("Пресс-релизы, DTF и заявка на фичеринг", [(3, 2, 'pre'), (5, 2, 'launch'), (9, 2, 'post')]),
    ("Интеграции с блогерами и стримерами", [(4, 1, 'pre'), (5, 3, 'launch'), (9, 3, 'post')]),
    ("Запуск и оптимизация рекламы (UA)", [(5, 4, 'launch'), (9, 4, 'post')]),
    ("EN-локализация и подготовка Soft Launch США", [(9, 4, 'post')]),
]

phase_colors = {
    'pre': '#7A99AC',
    'launch': '#2F5496',
    'post': '#44546A'
}

# Phase background shading
ax.axvspan(0.5, 4.5, color='#F1F5F9', alpha=0.85, zorder=0)
ax.axvspan(4.5, 8.5, color='#EBF2FA', alpha=0.85, zorder=0)
ax.axvspan(8.5, 12.5, color='#F3F6F6', alpha=0.85, zorder=0)

for idx, (label, segs) in enumerate(tasks):
    for start, dur, phase in segs:
        ax.barh(idx, dur - 0.14, left=start - 0.43, height=0.52,
                color=phase_colors[phase], edgecolor='white', linewidth=1.0, zorder=3)

ax.set_yticks(range(len(tasks)))
ax.set_yticklabels([t[0] for t in tasks], fontsize=9.4, color='#1E293B')
ax.invert_yaxis()

ax.set_xlim(0.5, 12.5)
ax.set_xticks(range(1, 13))
ax.set_xticklabels([f"Нед. {i}" for i in range(1, 13)], fontsize=8.8, color='#334155')
ax.grid(axis='x', linestyle=':', alpha=0.55, color='#94A3B8', zorder=1)
ax.spines['top'].set_visible(False)
ax.spines['right'].set_visible(False)

# Vertical milestone markers
ax.axvline(4.5, color='#2F5496', linestyle='--', linewidth=1.2, zorder=4)
ax.axvline(8.5, color='#44546A', linestyle='--', linewidth=1.2, zorder=4)

ax.text(2.5, -0.82, "Этап 1: Pre-launch\n(Нед. 1–4)", ha='center', va='center', fontsize=9.0, fontweight='bold', color='#475569')
ax.text(6.5, -0.82, "Этап 2: Launch (РФ/СНГ)\n(Нед. 5–8)", ha='center', va='center', fontsize=9.0, fontweight='bold', color='#2F5496')
ax.text(10.5, -0.82, "Этап 3: Оптимизация и США\n(Нед. 9–12)", ha='center', va='center', fontsize=9.0, fontweight='bold', color='#334155')

ax.set_ylim(len(tasks) - 0.35, -1.38)
ax.set_title("Календарный план-график маркетинговой кампании Very Wild Berries (12 недель)",
             fontsize=11, fontweight='bold', color='#1E293B', pad=12)

legend_handles = [
    mpatches.Patch(color='#7A99AC', label='Подготовка к релизу (Pre-launch)'),
    mpatches.Patch(color='#2F5496', label='Релиз и активный набор (Launch)'),
    mpatches.Patch(color='#44546A', label='Удержание, масштабирование и подготовка США'),
]
ax.legend(handles=legend_handles, loc='lower center', bbox_to_anchor=(0.5, -0.22),
          ncol=3, frameon=False, fontsize=8.8)

plt.tight_layout()
fig.savefig(os.path.join(OUT_DIR, "timeline_gantt.png"), dpi=300, bbox_inches='tight', facecolor='white')
plt.close(fig)
print("Charts generated successfully.")
