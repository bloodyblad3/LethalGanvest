# Ganvest Company — подробный гайд по сборке и установке (Windows)

> **Статус проекта:** это прототип исходников, а не готовый мод. В архиве уже есть C#-код, статический 3D-блок-аут, Blender-генератор рига/анимаций, Unity-скрипт сборки AssetBundle и проверки. Но ещё нужно подготовить полный Unity-проект на базе `LC-ExampleEnemy`, экспортировать FBX, настроить prefab и `EnemyType`, добавить WAV-файлы, собрать AssetBundle и проверить мод в игре.
>
> **Важно:** папка `UnityProject` в исходном архиве GanvestCompany не является полным Unity-проектом. В ней находится наш Editor-скрипт `BuildGanvestBundle.cs`. Полный проект, игровые ассеты и prefab нужно взять из репозитория `Hamunii/LC-ExampleEnemy`.

## 0. Что установить

Удобнее выполнять все шаги на Windows, где установлена Steam-версия Lethal Company.

| Программа / компонент | Для чего | Ссылка |
|---|---|---|
| Git for Windows | Скачать шаблон проекта | https://git-scm.com/download/win |
| Python 3 | Запустить setup-скрипт шаблона и проверки | https://www.python.org/downloads/windows/ |
| .NET SDK 10 LTS | Собрать C#-плагин | https://dotnet.microsoft.com/en-us/download/dotnet/10.0 |
| Blender 4.5 LTS | Создать сцену, риг, анимации и FBX | https://www.blender.org/download/release/Blender4.5/ |
| Unity Hub | Установить нужную версию Unity | https://unity.com/download |
| Unity Editor 2022.3.9f1 | Собрать совместимый с игрой AssetBundle | https://unity.com/releases/editor/whats-new/2022.3.9f1 |
| Audacity | Обрезать голосовые клипы и экспортировать WAV | https://www.audacityteam.org/download/ |

Для Unity Editor нужна именно версия **2022.3.9f1**. В Unity Hub открой `Installs → Install Editor → Archive`, найди `2022.3.9f1` и установи её. Важно установить именно Editor, а не только Unity Hub.

В проекте также есть отдельная настройка NetcodePatcher: `-uv 2022.3.62`. Это аргумент другого инструмента, а не версия Unity Editor. Не меняй его на `2022.3.9f1`.

## 1. Скачать и распаковать GanvestCompany

1. Скачай `GanvestCompany-source.zip`.
2. Распакуй архив, например, в `D:\LethalMods\GanvestCompany`.
3. Проверь, что внутри есть `Plugin`, `Art`, `Audio`, `UnityProject`, `tools` и `docs`.

Ожидаемый путь к главной папке:

```text
D:\LethalMods\GanvestCompany\
```

Не запускай пока Release-сборку и не пытайся открыть неполную папку `UnityProject` через Unity Hub.

## 2. Подготовить Lethal Company и BepInEx

Для разработки удобно создать отдельный профиль в r2modman или Thunderstore Mod Manager, чтобы не смешивать тестовые моды с обычной игрой.

Установи в профиль:

- BepInExPack;
- HookGenPatcher;
- LethalLib;
- зависимости LethalLib, которые менеджер предложит установить (в текущем списке зависимостей также присутствует MonoDetour BepInEx 5).

Запусти Lethal Company **через этот профиль** хотя бы один раз, дождись главного меню и закрой игру. Это нужно, чтобы BepInEx и HookGenPatcher создали необходимые файлы, включая MMHOOK-библиотеки.

Убедись, что в активном профиле появилась папка `BepInEx`. Для последующей сборки понадобятся:

```text
BepInEx\core\BepInEx.dll
BepInEx\plugins\MMHOOK\
```

Путь к профилю зависит от выбранного менеджера и имени профиля. Если setup-скрипт не найдёт файлы автоматически, укажи их расположение вручную.

## 3. Скачать полный Unity-шаблон для врага

Открой PowerShell и выполни:

```powershell
New-Item -ItemType Directory -Force D:\LethalMods | Out-Null
Set-Location D:\LethalMods
git clone https://github.com/Hamunii/LC-ExampleEnemy.git
```

Запусти setup-скрипт из папки шаблона:

```powershell
Set-Location D:\LethalMods\LC-ExampleEnemy
py -3 .\SETUP-PROJECT.py
```

Скрипт выполняет несколько действий:

1. Ищет папку Lethal Company и активный BepInEx/r2modman-профиль.
2. Копирует игровые DLL, DLL BepInEx и MMHOOK в `UnityProject\Assets\Plugins`.
3. Выполняет `dotnet tool restore` для локальных инструментов шаблона.
4. Просит указать папку `BepInEx\plugins`, куда шаблон будет копировать свою тестовую сборку.

Если скрипт просит путь к игре, укажи папку, в которой находится `Lethal Company.exe`, например:

```text
C:\Program Files (x86)\Steam\steamapps\common\Lethal Company
```

Если просит путь к BepInEx, укажи папку BepInEx активного профиля, в которой есть `core` и `plugins`.

Если просит путь для тестовой установки плагина, укажи `BepInEx\plugins` активного профиля. Этот путь нужен setup-скрипту шаблона; наш собственный build-скрипт настраивается отдельно.

Если setup завершается ошибкой о недостающих `MMHOOK_*.dll`, проверь, что HookGenPatcher установлен именно в активный профиль и игра хотя бы раз запускалась через него.

## 4. Перенести полный Unity-проект в GanvestCompany

Нужно объединить полноценный Unity-проект из шаблона с нашим Editor-скриптом сборки AssetBundle.

В PowerShell выполни:

```powershell
$TemplateUnity = 'D:\LethalMods\LC-ExampleEnemy\UnityProject'
$GanvestUnity  = 'D:\LethalMods\GanvestCompany\UnityProject'
New-Item -ItemType Directory -Force $GanvestUnity | Out-Null
Copy-Item -Path "$TemplateUnity\*" -Destination $GanvestUnity -Recurse -Force
```

Эта команда копирует `Assets`, `Packages`, `ProjectSettings` и остальные части шаблона, сохраняя наш уникальный файл:

```text
GanvestCompany\UnityProject\Assets\Editor\BuildGanvestBundle.cs
```

Проверь, что файл на месте:

```powershell
Test-Path 'D:\LethalMods\GanvestCompany\UnityProject\Assets\Editor\BuildGanvestBundle.cs'
```

Ожидаемый результат: `True`.

Теперь `GanvestCompany\UnityProject` является полноценным проектом Unity, который можно открывать в Unity Hub. Оригинальную папку `LC-ExampleEnemy` не удаляй: она ещё понадобится как справочник по иерархии prefab и настройкам компонентов.

## 5. Создать FBX, скелет и анимации в Blender

В GanvestCompany уже есть два разных типа 3D-файлов:

- `Ganvest_Cursed_Blockout.glb` и `Ganvest_Cursed_Blockout.obj` — статические блок-ауты для просмотра;
- `create_ganvest_cursed.py` — Blender-сценарий, который создаёт отдельную сцену с первым вариантом рига и анимаций.

Для игрового персонажа используй именно FBX, который появится после запуска Blender-сценария.

### Вариант A — через командную строку

Открой PowerShell и перейди в корень GanvestCompany:

```powershell
Set-Location D:\LethalMods\GanvestCompany
```

Если Blender установлен в стандартную папку, запусти:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.5\blender.exe' --background --python '.\Art\Blender\create_ganvest_cursed.py'
```

Если Blender установлен в другом месте, замени путь к `blender.exe` на свой.

### Вариант B — через интерфейс Blender

1. Открой Blender 4.5 LTS.
2. Перейди во вкладку `Scripting`.
3. Нажми `Open` и выбери `Art\Blender\create_ganvest_cursed.py`.
4. Нажми `Run Script`.

После успешного выполнения рядом со скриптом должны появиться:

```text
Art\Blender\Ganvest_Cursed_Rigged.blend
Art\Blender\Ganvest_Cursed_Rigged.fbx
```

Сценарий создаёт первый вариант рига и действия `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death`.

**Это заготовка, а не окончательная анимация.** Скрипт назначает вершины ближайшим костям жёсткими весами. Поэтому перед импортом в игру открой `.blend`, выбери Armature, перейди в Pose Mode и проверь:

- руки не отрываются от плеч;
- кисти двигаются вместе с предплечьями;
- бёдра и голени не ломают геометрию;
- волосы, цепочка и детали куртки не проваливаются сквозь тело;
- цикл Walk/Run не скользит слишком сильно;
- Dance читается на расстоянии.

Если деформации выглядят плохо, поправь веса в Weight Paint и повторно экспортируй FBX. Не используй статический GLB/OBJ как финальную модель врага: в них нет игрового скелета и анимационного набора.

## 6. Сначала собрать Debug-DLL

Unity должен знать о классе `GanvestEnemyAI`, чтобы его можно было добавить компонентом к prefab. AssetBundle не может хранить C#-скрипты как замену DLL-компоненту, поэтому сначала собирается Debug-DLL и копируется в Unity `Assets\Plugins`.

Открой PowerShell в корне `GanvestCompany`. Укажи путь к установленной игре:

```powershell
$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company'
```

Выполни восстановление NuGet-пакетов и сборку Debug:

```powershell
dotnet restore .\Plugin\GanvestCompany.csproj
dotnet build .\Plugin\GanvestCompany.csproj -c Debug "/p:GameDir=$GameDir"
```

Ожидаемый файл:

```text
Plugin\bin\Debug\netstandard2.1\GanvestCompany.dll
```

Скопируй его в Unity-проект:

```powershell
Copy-Item '.\Plugin\bin\Debug\netstandard2.1\GanvestCompany.dll' '.\UnityProject\Assets\Plugins\GanvestCompany.dll' -Force
```

Если BepInEx установлен только внутри профиля r2modman и в папке игры нет `BepInEx\core\BepInEx.dll`, передай путь к BepInEx явно:

```powershell
$BepInExCore = 'C:\ПУТЬ\К\ПРОФИЛЮ\BepInEx\core'
dotnet build .\Plugin\GanvestCompany.csproj -c Debug "/p:GameDir=$GameDir" "/p:BepInExDir=$BepInExCore"
```

Если сборка Debug не прошла, не переходи к Unity: сначала устрани ошибки компиляции. В Unity должен попасть DLL именно от проекта GanvestCompany, а не DLL ExampleEnemy.

## 7. Открыть Unity-проект

1. Открой Unity Hub.
2. Нажми `Add` / `Open` → `Add project from disk`.
3. Выбери папку:

```text
D:\LethalMods\GanvestCompany\UnityProject
```

4. Запускай проект установленной версией Unity **2022.3.9f1**.
5. Дождись импорта ассетов и компиляции скриптов.
6. Открой вкладку `Window → General → Console` и проверь ошибки.

Если Unity показывает `Missing Script` или не видит `GanvestEnemyAI`, проверь, что `GanvestCompany.dll` лежит в `Assets\Plugins`, а в Console нет ошибок загрузки сборки. Не добавляй `GanvestEnemyAI.cs` вручную в Unity как отдельный скрипт: нужен класс из собранной DLL.

## 8. Импортировать модель и анимации

1. Создай папки:

```text
UnityProject\Assets\GanvestCompany\Models
UnityProject\Assets\GanvestCompany\Animations
UnityProject\Assets\GanvestCompany\Materials
UnityProject\Assets\GanvestCompany\Prefabs
```

2. Скопируй `Ganvest_Cursed_Rigged.fbx` в `Models`.
3. Вернись в Unity и дождись импорта.
4. Выбери FBX в Project и открой Inspector.
5. На вкладке `Rig` проверь, что скелет распознался. Для собственного скелета можно начать с `Generic`; если Humanoid Avatar корректно маппится, можно проверить и Humanoid. Для текущего блокаут-персонажа важнее, чтобы все клипы корректно проигрывались на том же риге.
6. На вкладке `Animation` проверь, что Unity видит `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death`.
7. Для `Idle`, `Walk`, `Run` и `Dance` включи `Loop Time`. Для `Attack` и `Death` выключи.
8. Нажми `Apply`.

Проверь модель в Scene: высота, направление взгляда, положение ног относительно пола и отсутствие перевёрнутых осей должны быть нормальными. Если модель смотрит спиной, поправь ориентацию при экспорте FBX или в корневом объекте визуальной модели, не вращая игровые точки навигации и коллизии.

## 9. Создать Animator Controller

1. В папке `Animations` нажми правой кнопкой → `Create → Animator Controller`.
2. Назови его `GanvestAnimator`.
3. Открой контроллер двойным щелчком.
4. Перетащи в него клипы Idle, Walk, Run, Dance, Attack и Death.
5. Сделай `Idle` стартовым состоянием (оранжевым).
6. Во вкладке `Parameters` создай параметры типа `Trigger` с точными именами:

```text
Walk
Run
Dance
Attack
KillEnemy
```

Названия чувствительны к регистру. Скрипт вызывает `Walk`, `Run`, `Dance` и `Attack`. Базовый `EnemyAI` использует trigger `KillEnemy` при смерти; свяжи его с клипом `Death`.

Минимальная схема переходов:

- `Any State → Walk` с условием `Walk`;
- `Any State → Run` с условием `Run`;
- `Any State → Dance` с условием `Dance`;
- `Any State → Attack` с условием `Attack`;
- `Any State → Death` с условием `KillEnemy`.

У `Walk`, `Run`, `Dance`, `Attack`, `Death` добавь обратные переходы в нужные состояния. Например, `Attack → Run` после окончания атаки, `Dance → Walk` после окончания танца. `Death` не должен возвращаться в обычные состояния. Проверь, что переходы не блокируются длинными Exit Time или неправильными условиями. Приоритет перехода в Death должен быть выше остальных.

## 10. Подготовить prefab Ганвеста

Не создавай врага с нуля из одного FBX. Возьми готовый prefab `ExampleEnemy` из проекта LC-ExampleEnemy и сделай его копию.

1. Найди prefab ExampleEnemy в Project.
2. Скопируй его в `Assets\GanvestCompany\Prefabs`.
3. Переименуй копию в `GanvestEnemy`.
4. Открой prefab в Prefab Mode.
5. Замени только визуальную модель на Ganvest FBX и назначь `GanvestAnimator`.
6. Убедись, что корневой объект содержит `GanvestEnemyAI` и `NetworkObject`.
7. Не удаляй рабочие компоненты и дочерние объекты шаблона.

В prefab должны сохраниться и быть правильно назначены:

- `NetworkObject` — сетевой объект;
- `NavMeshAgent` — перемещение по навигационной сетке;
- `GanvestEnemyAI` — наш AI-компонент из DLL;
- `Animator` — Ganvest-модель и `GanvestAnimator`;
- `CreatureSFX` и `CreatureVoice` — источники эффектов и голоса;
- `Eye` — точка зрения врага;
- `ScanNode` — объект сканирования, Tag `DoNotSet`, Layer `ScanNode`;
- `MapDot` — объект радара, Tag `DoNotSet`, Layer `MapRadar`;
- `Collision` — Tag `Enemy`, Layer `Enemies`, `EnemyAICollisionDetect`, Trigger Collider и Rigidbody;
- `TurnCompass` и `AttackArea` — вспомогательные точки, если они присутствуют в исходном prefab.

В компоненте `GanvestEnemyAI`/EnemyAI назначь ссылки на Animator, Agent, CreatureVoice, CreatureSFX и Eye в соответствующие поля Inspector. Сохрани исходные значения и компоненты базового prefab, если не уверен в назначении.

### Behaviour States

У AI-компонента выставь `AI Interval Time = 0.2` и создай ровно три состояния в указанном порядке:

| Индекс | Имя | Назначение |
|---:|---|---|
| 0 | Wandering | Обычное перемещение и поиск |
| 1 | Hunting | Преследование игрока |
| 2 | Dancing | Остановка и танец |

Порядок критичен: C#-код использует числовые индексы 0, 1 и 2.

## 11. Создать EnemyType

В окне Project:

1. Создай папку `Assets\GanvestCompany\EnemyData`.
2. Нажми по ней правой кнопкой мыши.
3. Выбери `Create → ScriptableObjects → EnemyType`.
4. Назови asset точно `GanvestEnemyType` (Unity создаст `GanvestEnemyType.asset`).
5. В поле `Enemy Prefab` перетащи prefab `GanvestEnemy`.
6. В `Enemy Name` укажи `Ganvest`.
7. Для первого теста поставь небольшой `Max Count`, например 1, и убедись, что `Spawning Disabled` выключено.
8. Отметь врага как indoor enemy, а не outside/daytime, если эти поля доступны в используемой версии шаблона.

Плагин загружает asset по имени `GanvestEnemyType` и регистрирует его через LethalLib. Asset-файл должен попасть в AssetBundle с тем же именем.

## 12. Подготовить голосовые клипы

Плагин ожидает три файла:

```text
Audio\pepe.wav
Audio\shneine.wav
Audio\fa.wav
```

Источники, ранее найденные в официальном Telegram-канале:

- https://t.me/cartelgunwest/5339
- https://t.me/cartelgunwest/5333

Точные таймкоды фраз заранее не подтверждены — прослушай ролики и выбери чистые фрагменты самостоятельно. Используй оригинальные записи только в пределах разрешённого использования. Для публичного релиза нужно разрешение на распространение аудио; иначе оставляй клипы только для личного теста или замени их на записи, права на которые у тебя есть.

### Экспорт в Audacity

Для каждого клипа:

1. Открой исходный аудио/видеофайл в Audacity (видео может потребовать FFmpeg для импорта).
2. Выдели только нужную фразу, без длинной паузы до и после.
3. Применяй короткие Fade In/Fade Out, если на краях слышны щелчки.
4. При необходимости нормализуй пиковый уровень примерно до `-1 dB`.
5. Выбери `File → Export Audio`.
6. Формат: `WAV (Microsoft)`.
7. Encoding: `Signed 16-bit PCM`.
8. Sample Rate: `44100 Hz`.
9. Channels: предпочтительно Mono.
10. Сохрани файл с точным именем в папку `GanvestCompany\Audio`.

Клип должен быть коротким (не более 8 секунд), не пустым и без лишней тишины. Audacity документирует экспорт WAV PCM, выбор mono/stereo, sample rate и Signed 16-bit PCM в своём руководстве.

Проверка из корня GanvestCompany:

```powershell
python .\tools\validate_audio.py
```

Когда все три клипа созданы, строгая проверка:

```powershell
python .\tools\validate_audio.py --strict
```

Успешный результат должен показать `3/3 required clips valid`.

## 13. Собрать Windows AssetBundle

После того как prefab и EnemyType готовы:

1. Сохрани все файлы Unity.
2. В Unity открой меню `Ganvest Company`.
3. Выбери `Build Windows AssetBundle`.
4. Дождись окончания сборки и проверь Unity Console.

Наш скрипт ищет `EnemyType` asset с именем файла `GanvestEnemyType`, назначает ему AssetBundle label `ganvestcompany` и собирает `StandaloneWindows64`.

Ожидаемый файл:

```text
UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany
```

Если появляется ошибка `Could not find EnemyType asset`, проверь имя файла и тип ScriptableObject. Если меню `Ganvest Company` отсутствует, проверь ошибки компиляции Unity и наличие `BuildGanvestBundle.cs` в `Assets\Editor`.

## 14. Собрать финальный Release DLL и установить мод

Сначала запусти проверки из корня GanvestCompany:

```powershell
python .\tools\validate_project.py
python .\tools\validate_audio.py --strict
```

`validate_project.py` — офлайн-проверка структуры и файлов. Она не заменяет настоящую компиляцию C# и проверку в игре.

### Вариант A — BepInEx установлен в папке самой игры

Открой PowerShell от имени обычного пользователя и выполни:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company'
.\tools\build-release.ps1 -GameDir $GameDir
```

Скрипт:

1. Проверяет путь к игре, BepInEx и наличие AssetBundle.
2. Восстанавливает локальный NetcodePatcher.
3. Собирает Release DLL.
4. Запускает NetcodePatcher для сетевых RPC.
5. Копирует DLL, AssetBundle и WAV-файлы в `BepInEx\plugins\GanvestCompany`.

Не отключай NetcodePatcher и не копируй в игру непатченную Debug-DLL.

### Вариант B — BepInEx находится только в профиле r2modman

Текущий `build-release.ps1` по умолчанию ищет BepInEx в папке самой игры. Если BepInEx есть только в профиле r2modman, выполни сборку напрямую, указав пути к профилю:

```powershell
$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company'
$BepInExCore = 'C:\ПУТЬ\К\ПРОФИЛЮ\BepInEx\core'
$ProfilePlugins = 'C:\ПУТЬ\К\ПРОФИЛЮ\BepInEx\plugins\GanvestCompany'

dotnet tool restore --tool-manifest '.\Plugin\.config\dotnet-tools.json'
dotnet build '.\Plugin\GanvestCompany.csproj' -c Release `
  "/p:GameDir=$GameDir" `
  "/p:BepInExDir=$BepInExCore" `
  "/p:PluginsDir=$ProfilePlugins"
```

Укажи реальные пути своего профиля. После успешной сборки плагин должен лежать в папке `GanvestCompany` внутри `BepInEx\plugins` активного профиля.

### Итоговая структура мода

```text
BepInEx\plugins\GanvestCompany\
├── GanvestCompany.dll
├── ganvestcompany
└── Audio\
    ├── pepe.wav
    ├── shneine.wav
    └── fa.wav
```

## 15. Первый запуск и проверка

1. Запусти игру через тот же BepInEx-профиль, в который установлен мод.
2. Дождись загрузки главного меню.
3. Открой `BepInEx\LogOutput.log`.
4. Найди сообщения Ganvest Company.

Ожидаемые признаки успешной загрузки:

```text
Loading Ganvest Company v0.2.0
Loaded 3/3 Ganvest voice clips.
Ganvest enemy registered successfully.
```

Формулировки могут немного различаться в зависимости от версии кода. Главный критерий — нет ошибок загрузки AssetBundle/EnemyType и есть лог успешной регистрации.

После первого запуска открой конфиг:

```text
BepInEx\config\com.ganvestcompany.ganvestcompany.cfg
```

Для первого теста временно увеличь `Spawning / Rarity` (например, до 100), чтобы повысить шанс естественного появления. Это spawn weight, а не гарантированная вероятность 100%. После проверки верни более низкое значение.

Проверь в одиночной игре:

- Ганвест появляется внутри комплекса;
- не проваливается сквозь пол и проходит по коридорам;
- ходит в состоянии Wandering;
- иногда начинает танцевать;
- может переключиться в Hunting и преследовать игрока;
- при контакте наносит урон;
- получает урон от лопаты и умирает;
- голос пространственный и слышен громче рядом с персонажем;
- после смерти не продолжает атаковать.

## 16. Проверка мультиплеера

Для теста минимум с двумя игроками:

1. Установи одинаковые версии BepInEx, LethalLib и GanvestCompany у хоста и клиента.
2. У обоих игроков должны быть одинаковые AssetBundle и WAV-файлы.
3. Запусти лобби и дождись появления врага.
4. Убедись, что оба игрока видят одного Ганвеста, а не двух независимых копий.
5. Проверь, что переключение Wandering/Hunting/Dancing синхронно.
6. Проверь, что реплики слышны обоим игрокам один раз и с правильным пространственным положением.
7. Проверь урон, смерть, оглушение и подключение второго игрока.

Не публикуй релиз до прохождения этих тестов. Офлайн-валидатор не может подтвердить работу игры или сетевого кода.

## 17. Частые ошибки

| Симптом | Что проверить |
|---|---|
| `BepInEx is missing` | Путь `GameDir`, BepInExPack и `BepInEx\core\BepInEx.dll` |
| Нет MMHOOK DLL | HookGenPatcher установлен; игра запускалась один раз после его установки |
| Unity не видит GanvestEnemyAI | Debug DLL лежит в `UnityProject\Assets\Plugins`; нет ошибок загрузки в Unity Console |
| `Missing Script` на prefab | DLL собрана из GanvestCompany, а не из шаблона; Assembly не переименовывалась |
| Нет меню `Ganvest Company` | `BuildGanvestBundle.cs` лежит в `Assets\Editor`; Unity Console без compile errors |
| AssetBundle отсутствует | Запущен `Build Windows AssetBundle`; файл есть в `BuildOutput\StandaloneWindows64` |
| `GanvestEnemyType` не найден | Тип `EnemyType`, имя файла точно `GanvestEnemyType.asset`, asset попал в bundle |
| Враг не появляется | `Spawning Disabled` выключен, `Max Count` больше нуля, враг indoor, spawn rarity больше нуля |
| Анимации не переключаются | Trigger-параметры названы точно `Walk`, `Run`, `Dance`, `Attack`, `KillEnemy` |
| Голос не слышен | Имена файлов, WAV PCM 16-bit, 44100 Hz, mono/stereo, папка `Audio` рядом с DLL |
| Release блокируется | Сначала собери AssetBundle; Release-цель проверяет его наличие до компиляции |
| NetcodePatcher завершился ошибкой | Выполни `dotnet tool restore`; не меняй параметры patcher без проверки совместимости |

## 18. Что считать готовым релизом

Ganvest Company можно считать готовым только когда выполнены все пункты:

- [ ] Blender-сцена открывается, риг не ломается, все шесть анимаций проверены.
- [ ] FBX импортируется в Unity без ошибок.
- [ ] Prefab сохраняет все обязательные игровые и сетевые компоненты.
- [ ] `GanvestEnemyType.asset` ссылается на правильный prefab.
- [ ] Windows AssetBundle создан и загружается игрой.
- [ ] `GanvestCompany.dll` успешно собрана и обработана NetcodePatcher.
- [ ] Три WAV-файла прошли `validate_audio.py --strict` и имеют необходимые права использования.
- [ ] Одиночный тест пройден.
- [ ] Тест минимум с двумя игроками пройден.
- [ ] В `BepInEx\LogOutput.log` нет ошибок загрузки, регистрации и сетевых RPC.

До выполнения этих пунктов проект остаётся прототипом, а не готовым к публикации модом.

## Полезные источники

- Lethal Company Modding Wiki — Custom Enemies: https://lethal.wiki/dev/apis/lethallib/custom-enemies/overview
- Unity Project / Enemy prefab: https://lethal.wiki/dev/apis/lethallib/custom-enemies/unity-project
- Coding Custom AI: https://lethal.wiki/dev/apis/lethallib/custom-enemies/coding-ai
- LC-ExampleEnemy (MIT): https://github.com/Hamunii/LC-ExampleEnemy
- LethalLib: https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/
- BepInExPack: https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/
- HookGenPatcher: https://thunderstore.io/c/lethal-company/p/Evaisa/HookGenPatcher/
- Audacity WAV export: https://manual.audacityteam.org/man/wav_export_options.html
