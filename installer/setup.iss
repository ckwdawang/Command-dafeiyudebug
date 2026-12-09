; 串口调试大肥鱼 — Inno Setup 安装脚本
;
; 使用前：
;   1. 安装 Inno Setup 6（https://jrsoftware.org/isdl.php）
;   2. 先在仓库根目录执行发布命令：
;      dotnet publish -c Release -r win-x64 --self-contained true ^
;        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
;        -p:EnableCompressionInSingleFile=true
;   3. 用 Inno Setup Compiler 打开本文件，点 Build → Compile
;
; 产物：dist\SerialDebugFish_Setup_v1.0.0.exe

#define AppName "串口调试大肥鱼"
#define AppVersion "1.0.0"
#define AppPublisher "ckwdawang"
#define AppExeName "串口调试大肥鱼.exe"

[Setup]
AppId={{8C4F1B2A-7E3D-4A91-B6C5-2F9E8D7A1B03}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\SerialDebugFish
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=SerialDebugFish_Setup_v{#AppVersion}
SetupIconFile=..\大肥鱼.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; 允许普通用户安装到自己的目录，不需要管理员权限
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
UninstallDisplayIcon={app}\{#AppExeName}
MinVersion=10.0.17763

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: unchecked

[Files]
Source: "..\bin\Release\net8.0-windows\win-x64\publish\SerialDemo.exe"; DestDir: "{app}"; DestName: "{#AppExeName}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\卸载 {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "立即启动 {#AppName}"; Flags: nowait postinstall skipifsilent
