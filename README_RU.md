# Ganvest Company — Unity integration pack

Этот набор закрывает следующий шаг после `Ganvest_Unity_Audit.txt`: в Unity пока нет `GanvestCompany.dll`, поэтому нет компонента `GanvestEnemyAI`, отдельного Ganvest prefab и собственного `EnemyType`.

## Состав

- `Plugin/` — исходники runtime-плагина, AI, конфигурации и сборки.
- `UnityProject/Assets/Editor/SetupGanvestEnemy.cs` — мастер создания prefab/Animator/EnemyType на базе найденного `ExampleEnemyObj.prefab`.
- `UnityProject/Assets/Editor/BuildGanvestBundle.cs` — проверка prefab и сборка Windows x64 AssetBundle.
- `docs/UNITY_PREFAB_SETUP_RU.md` — пошаговая инструкция.
- `tools/build-release.ps1` — финальная Release-сборка, NetcodePatcher и копирование в BepInEx.

## Важно

Пакет не содержит готового `GanvestCompany.dll` и AssetBundle: они должны быть собраны на Windows против установленных игровых библиотек и Unity 2022.3.9f1. Не копируй Debug DLL в папку игры для игрового теста — она нужна только как Editor reference, чтобы Unity увидел класс `GanvestEnemyAI`.

Начни с `docs/UNITY_PREFAB_SETUP_RU.md`. Скрипт setup берет базовый prefab по пути из аудита и не удаляет его: Ganvest будет создан отдельным prefab в `Assets/ModAssets/GanvestCompany/`.
