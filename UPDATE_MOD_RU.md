# Обновление Lethal Ganvest до последней версии

Эта инструкция обновляет локальную копию репозитория до актуального состояния ветки `main`, собирает мод и устанавливает его прямо в профиль **Thunderstore Mod Manager**, который используется для Lethal Company.

> Важно: GitHub Actions проверяет код и выполняет compile-only сборку, но не создаёт готовый игровой AssetBundle. Поэтому для полноценного обновления нужно локально выполнить шаг Unity ниже.

## 1. Закрой игру

Полностью закрой Lethal Company и останови запущенную сессию Thunderstore Mod Manager. Не собирай и не копируй DLL, пока игра запущена.

## 2. Обнови исходный код

Открой PowerShell и выполни:

```powershell
$Project = 'D:\LethalMods\GanvestCompany'

Set-Location $Project
git switch main
git pull --ff-only origin main
git lfs install
git lfs pull
```

Если Git сообщает о незакоммиченных локальных изменениях, сначала сохрани их или сделай резервную копию, затем повтори обновление. Не используй `git reset --hard`, если не собираешься терять эти изменения.

## 3. Пересобери AssetBundle в Unity

Открой папку:

```text
D:\LethalMods\GanvestCompany\UnityProject
```

Используй **Unity 2022.3.9f1**. После загрузки проекта выполни меню:

```text
Lethal Ganvest → Build Windows AssetBundle
```

Убедись, что сборка завершилась без ошибок. Файл AssetBundle должен появиться здесь:

```text
UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany
```

## 4. Собери и установи мод в свой профиль Thunderstore

У тебя BepInEx установлен внутри профиля Thunderstore Mod Manager, а не в папке игры. Поэтому используй именно эти пути. Команды ниже автоматически указывают MSBuild на игровые DLL и BepInEx из профиля.

```powershell
$Project = 'D:\LethalMods\GanvestCompany'
$GameDir = 'D:\games\SteamLibrary\steamapps\common\Lethal Company'

$BepInExDir = Join-Path $env:APPDATA 'Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self\BepInEx\core'
$ProfileBepInEx = Split-Path $BepInExDir -Parent
$PluginsDir = Join-Path $ProfileBepInEx 'plugins\GanvestCompany'

if (-not (Test-Path (Join-Path $GameDir 'Lethal Company_Data\Managed\Assembly-CSharp.dll'))) {
    throw 'Не найдена папка игры: проверь $GameDir.'
}
if (-not (Test-Path (Join-Path $BepInExDir 'BepInEx.dll'))) {
    throw 'Не найден BepInEx в профиле Thunderstore: проверь $BepInExDir.'
}

Set-Location $Project

dotnet tool restore --tool-manifest .\Plugin\.config\dotnet-tools.json
if ($LASTEXITCODE -ne 0) { throw 'Не удалось восстановить .NET tools.' }

dotnet build .\Plugin\GanvestCompany.csproj -c Release `
    "/p:GameDir=$GameDir" `
    "/p:BepInExDir=$BepInExDir" `
    "/p:PluginsDir=$PluginsDir"

if ($LASTEXITCODE -ne 0) { throw 'Release-сборка или NetcodePatcher завершились с ошибкой.' }

Get-ChildItem $PluginsDir
```

При успешной сборке MSBuild сам скопирует в активный профиль:

- `GanvestCompany.dll`;
- `ganvestcompany` (Windows AssetBundle);
- все WAV-файлы в `Audio\`.

Папка назначения:

```text
%APPDATA%\Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self\BepInEx\plugins\GanvestCompany
```

Если при сборке появится ошибка об отсутствующей игре или BepInEx, проверь первые две переменные и фактическое расположение файлов. Не копируй BepInEx в папку игры только ради обхода этой проверки: проект специально собирается с BepInEx из профиля Mod Manager.

## 5. Проверь настройки скримеров

Конфиг находится в:

```text
%APPDATA%\Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self\BepInEx\config\com.ganvestcompany.ganvestcompany.cfg
```

В разделе `[Jumpscare]` установи:

```ini
[Jumpscare]
Enabled = true
Volume = 1.0
Delay = 0.25
Cooldown = 30
```

BepInEx сохраняет уже существующие значения и не заменяет их новыми значениями по умолчанию после обновления DLL. Поэтому проверь конфиг вручную. В мультиплеере хост должен иметь включённый скример; каждый клиент, который хочет видеть его, также должен иметь `Enabled = true` и может выставить свою локальную громкость `Volume = 1.0`. Кулдаун задаётся сервером/хостом.

## 6. Запусти игру и проверь

1. Запусти профиль `self` в Thunderstore Mod Manager.
2. Убедись, что игра загружает `Lethal Ganvest` без ошибок BepInEx.
3. Проверь появление Ganvest, поведение Pepe и скримеры.
4. В мультиплеере обнови мод у хоста и у всех игроков до одной и той же сборки. Разные версии сетевого мода могут привести к несовместимости.

## Необязательно: создать ZIP для переноса на другой ПК

После успешной Release-сборки выполни:

```powershell
Set-Location 'D:\LethalMods\GanvestCompany'
.\tools\package-thunderstore.ps1 -Version 0.4.0
```

Готовый архив будет создан здесь:

```text
dist\bloodyblad3-LethalGanvest-0.4.0.zip
```

Архив содержит DLL, AssetBundle, аудио, Thunderstore manifest и README. Его можно перенести на другой компьютер и импортировать как локальный мод в Thunderstore Mod Manager.

## Важные текущие значения

- Jumpscare включён по умолчанию.
- Шанс скримера после подходящей проверки — **40%**.
- Проверки происходят с интервалом **25–35 секунд**.
- Радиус выбора игрока — **10 метров**.
- Общий кулдаун игрока — **30 секунд**.
- Громкость скримера по умолчанию — **1.0**.
- В звуковой подборке скримера `pepe.wav` выбирается в **40%** случаев, остальные 60% распределены поровну между `fa.wav`, `shneine.wav` и `watafa.wav`.
