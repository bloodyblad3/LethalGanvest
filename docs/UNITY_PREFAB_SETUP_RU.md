# Настройка Ganvest в Unity по результатам аудита

Аудит от 20.12.2026 подтвердил:

- Unity Editor: `2022.3.9f1` — подходит.
- FBX импортирован, все 6 клипов на месте: `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death`.
- Тип рига `Generic` — оставляем.
- `avatarSetup=NoAvatar` — setup-скрипт переключит на `CreateFromThisModel` и повторно импортирует FBX.
- Рабочий базовый prefab найден: `Assets/ModAssets/ExampleEnemy/ExampleEnemyObj.prefab`.
- Сейчас Unity не видит `GanvestCompany.GanvestEnemyAI`: в `Assets/Plugins` отсутствует `GanvestCompany.dll`.

## 1. Собрать DLL для Unity Editor

Сначала собери Debug DLL. Она нужна Unity только для того, чтобы распознать и сериализовать компонент `GanvestEnemyAI`; для игры затем будет собран отдельный Release DLL с NetcodePatcher.

Открой PowerShell в `D:\LethalMods\GanvestCompany\Plugin` и выполни:

```powershell
dotnet tool restore
dotnet build .\GanvestCompany.csproj -c Debug /p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Lethal Company"
```

Если Lethal Company установлена в другом месте, замени `GameDir` на фактический каталог игры.

Скопируй файл:

```text
Plugin\bin\Debug\netstandard2.1\GanvestCompany.dll
```

в:

```text
UnityProject\Assets\Plugins\GanvestCompany.dll
```

Дождись, пока Unity завершит компиляцию. В Console не должно быть ошибок загрузки `GanvestCompany.dll`.

## 2. Автоматически подготовить prefab и Animator

В Unity выбери:

`Ganvest Company > Setup Enemy Prefab + Animator`

Скрипт `Assets/Editor/SetupGanvestEnemy.cs`:

1. Проверит наличие базового ExampleEnemy prefab, EnemyType и Ganvest FBX.
2. Переключит FBX на Generic + Create From This Model и включит loop для Idle/Walk/Run/Dance.
3. Создаст Animator Controller со state-машиной из шести клипов и trigger-параметрами.
4. Создаст отдельный prefab `Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab` на основе ExampleEnemy.
5. Заменит только старую визуальную модель; сетевые, навигационные, collision, scan, map-dot и audio children сохранит.
6. Удалит `ExampleEnemyAI`, добавит `GanvestEnemyAI`, назначит Animator, renderers и `EnemyAICollisionDetect.mainScript`.
7. Установит Behaviour States в порядке `Wandering`, `Hunting`, `Dancing` и `AIIntervalTime = 0.2`.
8. Создаст `GanvestEnemyType.asset`, привяжет prefab и назначит AssetBundle label `ganvestcompany`.

## 3. Проверить результат перед сборкой

Открой `Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab` и проверь в Inspector:

- на корне есть `GanvestEnemyAI`, `NetworkObject`, `NavMeshAgent`;
- в `GanvestEnemyAI` поле Animator ссылается на Animator новой модели;
- `EnemyAICollisionDetect.mainScript` ссылается на `GanvestEnemyAI`;
- `ScanNode`, `MapDot`, `Collision`, `CreatureVoice`, `CreatureSFX`, `Eye`, `TurnCompass`, `AttackArea` сохранены;
- новая модель стоит на полу и не слишком большая/маленькая;
- в Animator Controller есть `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death` и triggers `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `KillEnemy`.

Автоматический setup сохраняет локальные position/rotation/scale старой визуальной модели. Это стартовая привязка, не гарантия правильного масштаба нового FBX — размер модели нужно визуально проверить в prefab.

## 4. Собрать Windows AssetBundle и Release DLL

Когда prefab проверен, выбери:

`Ganvest Company > Build Windows AssetBundle`

Bundle должен появиться здесь:

```text
UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany
```

Затем из PowerShell в корне `D:\LethalMods\GanvestCompany` собери Release:

```powershell
.\tools\build-release.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Lethal Company"
```

Скрипт восстановит NetcodePatcher, соберёт и пропатчит Release DLL, затем развернёт DLL и AssetBundle в папку плагина выбранной установки игры.

Голосовые WAV-файлы устанавливаются отдельно в `BepInEx\plugins\GanvestCompany\Audio\` с точными именами `pepe.wav`, `shneine.wav`, `fa.wav`.

## Важно

Этот этап автоматизирует подготовку Unity assets, но не заменяет запуск Unity на твоём ПК. Я не могу подтвердить здесь реальную компиляцию DLL, отсутствие ошибок в Unity Console, готовность AssetBundle или работу врага в игре: в моей среде нет .NET SDK, Unity Editor и игровых DLL. После запуска setup пришли новый `Ganvest_Unity_Audit.txt` — по нему можно проверить prefab уже после изменений, до теста в игре.
