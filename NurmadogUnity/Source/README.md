# Source material

Everything in this folder is **outside `Assets/`** — Unity ignores it. It is the
source material the shipped assets were built from, kept for provenance and so the
roster/animation set can be extended later.

```
Source/
  Models/readyplayer.me.glb    базовая гуманоидная модель (67 костей после переименования)
  AnimationLibrary/            293 исходных FBX-клипа (gameopen), из них 26 использованы
  Tools/build_body2.py         сборка тел Беля/Шрама/Серого (Blender → FBX)
  Tools/build_anims2.py        ретаргет клипов на единый скелет
  Tools/build_referee.py       сборка судьи (костюм + нашивка «Судя»)
  Tools/fix_loco.py            чистка локомоции (убрать смещение корня)
  Tools/verify_final.py        проверка костей/мешей/клипов после сборки
```

## Как пересобрать

Требуется Blender (тестировалось на 5.0.1) и `readyplayer.me.glb` из `Models/`.

1. `build_body2.py` — импортирует базовую модель, переименовывает кости в `mixamorig:*`,
   добавляет волосы/бороду/пятно/шрам, экспортирует `Sery.fbx`, `Beliy.fbx`, `Shram.fbx`
   в `Assets/Nurmadog/Resources/Characters/`.
2. `build_referee.py` — экспортирует `Referee.fbx` (тёмный костюм, нашивка «Судя»).
3. `build_anims2.py` — для каждого состояния импортирует `AnimationLibrary/<источник>.fbx`,
   переносит кривые на скелет Серого и экспортирует по одному FBX на клип в
   `Assets/Nurmadog/Resources/Animations/`.
4. `fix_loco.py` — чистит `walk_left`/`walk_right` (при необходимости).
5. `verify_final.py` — печатает количество костей, мешей и кривых по каждому файлу.

Ключи клипов в Unity — короткие имена (`idle_fight`, `u_punch_left_straight`, …);
`ClipLibrary` отрезает префикс `Armature|Armature|`.
