# Проверка меша лавы — 4 ноября 2026

Меш: `Assets/Game/GameEvents/Content/Volcano/Art/LavaPoolMesh.asset`, GUID `d87c8ce30b05a2b4c9dd558f378ef506`. Низкий цилиндр 2 × 0.045 × 2 м, 130 вершин, 128 треугольников. `LavaPool.prefab/Lava Mesh` ссылается на этот ассет и ToonLava.mat; исходный радиус экземпляра применяется владельцем поля.

При проверке обнаружена невидимая поверхность: без частиц и света `LavaMeshPreview.Run` показывал 0 видимых точек из 69. На том же меше эталонный URP/Unlit показывал 69/69. Причина локализована в кастомном шейдере: отсутствовал DepthNormalsOnly для normal prepass/depth priming используемого Forward+ renderer. Добавлен normal pass; все проходы используют общий vertex transform и layout UnityPerMaterial. Настройки рендера проекта не менялись.

Официальный Unity CLI, команда `run_script`, проверил настоящий префаб:

- `LavaMeshPreview.Run`: видимы 65/69 точек; целевой порог >80%, результат успешный. Частицы и свет выключены, постобработка выключена.
- `LavaMeshPreview.Presentation`: 69/69, успешный результат с Bloom и локальным светом. DOF/motion blur отключены только временным preview Volume, чтобы показать сам материал. Частицы выключены.
- Нативная проверка ссылки MeshFilter, размеров и ShaderUtil: успешна, shader messages отсутствуют.
- Свежая Console после cursor 1532: новых errors нет.
- Активная сцена после проверки не изменена (`sceneDirty=false`).

Артефакты: [видимость](LavaMeshVisibility.json), [свечение](LavaMeshGlow.json), [нативные ссылки](LavaMeshFinal.json), [Console](LavaMeshConsole.json), [снимок со свечением](Lava-Mesh-Glow.png).

Play Mode не переключался по просьбе пользователя. Это проверка меша и материала в настоящем рендере Editor; полный игровой прогон последней версии вулкана остаётся непроверенным. Более ранние PlayMode-отчёты в этой папке относятся к предыдущим версиям контента.
