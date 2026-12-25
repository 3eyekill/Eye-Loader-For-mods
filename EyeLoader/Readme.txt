EyeLoader
Русский
EyeLoader автоматически определяет папку выбранной игры. Для Steam он сначала сам находит исполняемый файл игры; если подходящих EXE несколько, попросит выбрать нужный.

Для Unity-игр с BepInEx моды устанавливаются в ПапкаИгры\BepInEx\plugins. Поддерживаются:

отдельные .dll;
папки модов;
ZIP с BepInEx\plugins\...;
ZIP с plugins\...;
ZIP, в котором DLL и файлы зависимостей лежат в корне или общей папке.
Архивы с готовой структурой BepInEx распаковываются в корень игры с сохранением путей. Простые DLL-архивы помещаются в отдельную папку плагина. После установки EyeLoader показывает точный путь назначения. Для BepInEx сначала установи совместимый загрузчик. Не используй моды от другой игры или другой версии игры. .rar и .7z нужно предварительно распаковать.

MelonLoader не включён. Поддержка BepInEx, UE4SS, ASI и простого копирования файлов зависит от типа игры. EyeLoader блокирует установку, если обнаруживает распространённые компоненты античита.

Сборка на Windows
Распакуй архив и запусти Setup.ps1 через PowerShell. Скрипт собирает EyeLoader.exe с системным компилятором .NET Framework и создаёт ярлык на рабочем столе. Требуется Windows с .NET Framework 4.x и C# compiler (csc.exe).

English
EyeLoader detects the selected game's install folder. For Steam games it tries to find the game executable automatically; if multiple candidates are equally likely, it asks you to choose one.

For Unity games using BepInEx, mods are installed into GameFolder\BepInEx\plugins. Supported inputs are standalone DLL files, mod folders, ZIP archives containing BepInEx\plugins\..., ZIP archives containing plugins\..., and ZIPs with plugin DLLs and dependencies in a root or common folder. Archives with a BepInEx directory preserve their relative paths. Simple DLL archives are placed into a dedicated plugin subfolder. EyeLoader displays the exact destination path.

Install a compatible BepInEx loader first. Do not mix mods from different games or game versions. Extract .rar and .7z archives before importing. MelonLoader is not included.

Build on Windows by running Setup.ps1 in PowerShell. It uses the .NET Framework C# compiler (csc.exe) and creates a desktop shortcut. Windows with .NET Framework 4.x and the C# compiler is required.