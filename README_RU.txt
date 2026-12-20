GANVEST COMPANY — ANIMATION REWORK v14.2
========================================

Изменения по замечаниям
----------------------
1. Пальцы: отдельные кости пальцев получают ключи на каждом семпле.
   Сгибание пальцев меняется во времени с небольшим разносом фаз, поэтому
   ладони больше не остаются неподвижно раскрытыми.
2. Ступни: для ориентации стоп используется стабильная ось roll,
   перпендикулярная направлению стопы. Ранее использовался BACK, почти
   параллельный направлению стопы; при пересечении порога это могло вызывать
   скачок ориентации. Также уменьшен угол подъёма носка.
3. Dance: новая циклическая хореография в духе мема Six-Seven: чередование
   поднятой/опущенной руки, согнутые локти, пружинящие колени, перенос веса
   из стороны в сторону и попеременные короткие притопы. Это авторская
   интерпретация движения, не копирование чужой анимационной записи.
4. Attack удалён: Ganvest не наносит прямой урон. Вместо него остаётся 9 клипов:
   Idle, Walk, Run, Dance, Death, Observe, Summon, Talk, Stun.

Исходный blend и Unity FBX не перезаписываются. Скрипт создаёт резервную копию
и новые файлы v14_2.

Запуск PowerShell:
$Blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
$Blend = 'D:\LethalMods\GanvestCompany\Art\Blender\Ganvest_Cursed_Rigged_v14_1.blend'
$Script = 'D:\LethalMods\GanvestCompany\tools\rebuild_ganvest_animations_v14_2.py'
& $Blender --background $Blend --python $Script
if ($LASTEXITCODE -ne 0) { throw 'Ganvest v14.2 animation rebuild failed' }

Ожидаемые результаты рядом с входным blend:
Ganvest_Cursed_Rigged_v14_2.blend
Ganvest_Cursed_Rigged_v14_2.fbx
Ganvest_Animation_Rework_v14_2_AUDIT.txt

Важно: для генерации используем v14_1.blend как источник, чтобы исходный
проект и уже сгенерированные v14_1 файлы остались нетронутыми. Unity пока
не обновлять; сначала проверить в Blender Preview все пальцы и стопы.
