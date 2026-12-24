# Источники ассетов

Проект собран из свободных ассетов; все они уже лежат в `Assets/Nurmadog/Resources`.
Исходники — в `Source/`.

## Модель человека

- **readyplayer.me.glb** — базовая гуманоидная модель (Wolf3D rig, 64 кости,
  18 встроенных текстур тела/одежды). Использована как основа для всех трёх бойцов и
  судьи. Кости переименованы в `mixamorig:*` для единообразия с библиотекой анимаций.
- Текстуры `base_character.glb` / `model.glb` (Mimic, Y Bot) — референс пропорций,
  в сборку не входят.

## Анимации

- **gameopen** (`MolochDaGod/gameopen`, `artifacts/animator/public/anim/animations/`) —
  источник 26 клипов: `fight-idle`, `standing-idle`, `standing-walk-*`, `standing-run-*`,
  `standing-block`, `standing-melee-punch`, `outward-slash`, `uppercut_pistol`,
  `standing-react-small-from-front`, `stunned`, `falling`, `fallen`, `kip-up`,
  `standing-land-to-standing-idle`, `idle-crouching`, `kneeling-idle`, `front-flip`,
  `standing-idle-01`.
  Клипы ретаргетированы на единый скелет (см. `Source/Tools/build_anims2.py`).
- Полная библиотека (293 FBX) лежит в `Source/AnimationLibrary/` для расширения набора.

## Звук

- **Robj1925/free-sfx-library** (CC0 / PD / Unlicense): отсчёт `count_1..count_10`,
  удары `punch-hit-*`, свист `whoosh-*`, блок, падения, толпа, аплодисменты,
  клик UI, колокол, амбиенты меню и больницы, дыхание, хрипы.

## Текстуры окружения

- `ring_canvas`, `office_wall`, `office_floor`, `poster`, `crowd`, `referee_label` —
  сгенерированы процедурно (Pillow) для этого проекта, внешних прав нет.

## Движок

- Unity **2022.3.62f2** (LTS), Built-in Render Pipeline.
- `ProjectSettings/` — из открытого проекта `REDSIM/FlexiCurve` (Unity 2022.3).

## Скрипты сборки

- Blender 5.0.1 (bpy) — сборка моделей и ретаргет анимаций; скрипты в `Source/Tools/`.
