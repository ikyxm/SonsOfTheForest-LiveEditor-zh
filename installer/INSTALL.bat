@echo off & powershell -NoProfile -ExecutionPolicy Bypass -Command "$Self='%~f0'; $s=[IO.File]::ReadAllText($Self); Invoke-Expression ($s.Substring($s.IndexOf([char]10)+1))" & exit /b
# ============================================================================
#  森林之子 - 实时编辑器 : 安装程序（汉化版）
#
#  自动查找游戏、在缺失时安装 RedLoader、把模组放进 Mods\、安装控制端应用
#  并创建桌面快捷方式。全程无需交互。
#
#  本文件是批处理 / PowerShell 混写脚本：cmd 只执行第 1 行，第 1 行重新读取
#  本文件并把第一个换行之后的所有内容当作 PowerShell 执行 —— 因此只有第 1
#  行需要符合批处理语法，其余每一行都是普通 PowerShell。
# ============================================================================

$ErrorActionPreference = 'Stop'
try { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 } catch { }

# $Self 由上面的批处理行设置。Invoke-Expression 没有自己的脚本文件，所以这里
# $MyInvocation.MyCommand.Path 为空 —— 路径只能由 cmd 传入。下面的兜底逻辑
# 用于直接以 .ps1 方式运行本文件的情况。
if (-not $Self) { $Self = $MyInvocation.MyCommand.Path }
$Root         = Split-Path -Parent $Self
$RedLoaderTag = '0.8.6'   # GitHub API 不可达时使用的固定版本
$Failed       = $false

function Say  ($m) { Write-Host $m }
function Step ($m) { Write-Host "  $m" -ForegroundColor Gray }
function Good ($m) { Write-Host "  [成功] $m" -ForegroundColor Green }
function Warn ($m) { Write-Host "  [!]    $m" -ForegroundColor Yellow }
function Fail ($m) { Write-Host "  [失败] $m" -ForegroundColor Red; $script:Failed = $true }

Say ""
Say "  森林之子 - 实时编辑器（Sons Of The Forest - Live Editor）"
Say "  ========================================================="
Say ""

# ---------------------------------------------------------------- 查找游戏
function Test-GameDir([string]$d) { $d -and (Test-Path (Join-Path $d 'SonsOfTheForest.exe')) }

function Find-Game {
    $rel = 'steamapps\common\Sons Of The Forest'

    if (Test-GameDir $env:SOTF_GAME_DIR) { return $env:SOTF_GAME_DIR }

    # Steam 自己的库列表：先读注册表里的根目录，再读 libraryfolders.vdf 中的每个路径。
    $roots = @()
    foreach ($k in @(
            @{ P = 'HKCU:\Software\Valve\Steam';             N = 'SteamPath' },
            @{ P = 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam'; N = 'InstallPath' },
            @{ P = 'HKLM:\SOFTWARE\Valve\Steam';             N = 'InstallPath' })) {
        try {
            $v = (Get-ItemProperty -Path $k.P -Name $k.N -ErrorAction Stop).($k.N)
            if ($v) { $roots += ($v -replace '/', '\') }
        } catch { }
    }
    foreach ($steam in ($roots | Select-Object -Unique)) {
        $p = Join-Path $steam $rel
        if (Test-GameDir $p) { return $p }
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s*"([^"]+)"')) {
                $p = Join-Path ($m.Groups[1].Value -replace '\\\\', '\') $rel
                if (Test-GameDir $p) { return $p }
            }
        }
    }

    # 不是 Steam 注册的副本：在每个就绪磁盘的常见位置探测。
    # 只探测固定列表，不遍历整个文件系统，因此几乎是瞬时的。
    $cands = @($rel, "SteamLibrary\$rel", "Steam\$rel", "Games\$rel",
               "Program Files (x86)\Steam\$rel", "Program Files\Steam\$rel")
    foreach ($drv in [IO.DriveInfo]::GetDrives()) {
        if (-not $drv.IsReady) { continue }
        if ($drv.DriveType -notin 'Fixed', 'Removable') { continue }
        foreach ($c in $cands) {
            $p = Join-Path $drv.RootDirectory.FullName $c
            if (Test-GameDir $p) { return $p }
        }
    }
    return $null
}

Step "正在查找《森林之子》……"
$sw = [Diagnostics.Stopwatch]::StartNew()
$Game = Find-Game
$sw.Stop()

if (-not $Game) {
    Fail "在所有磁盘上都找不到《森林之子》。"
    Say ""
    Say "  请将环境变量 SOTF_GAME_DIR 设为游戏安装目录，然后重新运行本安装程序，例如："
    Say "      setx SOTF_GAME_DIR ""D:\Games\Sons Of The Forest"""
    Say ""
    Start-Sleep -Seconds 20
    exit 1
}
Good "$Game  （用时 $([int]$sw.ElapsedMilliseconds) 毫秒）"

if (Get-Process -Name 'SonsOfTheForest' -ErrorAction SilentlyContinue) {
    Fail "游戏正在运行。请先关闭游戏，再重新运行本安装程序。"
    Start-Sleep -Seconds 15
    exit 1
}

# ----------------------------------------------------------------- RedLoader
# 已安装时保持不动：能用的加载器没必要覆盖，模组只需要它存在即可。
if (Test-Path (Join-Path $Game '_Redloader\net6\RedLoader.dll')) {
    Good "RedLoader 已安装，跳过"
} else {
    Step "正在下载 RedLoader……"
    $url = "https://github.com/ToniMacaroni/RedLoader/releases/download/$RedLoaderTag/Redloader.zip"
    try {
        $rel = Invoke-RestMethod -Uri 'https://api.github.com/repos/ToniMacaroni/RedLoader/releases/latest' `
                                 -Headers @{ 'User-Agent' = 'SOTF-LiveEditor-Installer' } -TimeoutSec 20
        $asset = $rel.assets | Where-Object { $_.name -match '\.zip$' } | Select-Object -First 1
        if ($asset) { $url = $asset.browser_download_url }
    } catch {
        Warn "GitHub API 不可用，改用固定版本 $RedLoaderTag"
    }

    $tmp = Join-Path ([IO.Path]::GetTempPath()) ("sotf-redloader-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $tmp -Force | Out-Null
    $zip = Join-Path $tmp 'Redloader.zip'
    try {
        (New-Object Net.WebClient).DownloadFile($url, $zip)
        Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $tmp 'x') -Force
        # 用复制而不是直接解压到游戏目录：游戏目录里已有文件，
        # Expand-Archive 不会覆盖已存在的目录树。
        Copy-Item (Join-Path $tmp 'x\*') -Destination $Game -Recurse -Force
        Good "RedLoader 安装完成"
    } catch {
        Fail "RedLoader 安装失败：$($_.Exception.Message)"
    } finally {
        Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# ----------------------------------------------------------------------- 模组
Step "正在安装模组……"
try {
    $modsDir = Join-Path $Game 'Mods'
    New-Item -ItemType Directory -Path (Join-Path $modsDir 'LiveEditor') -Force | Out-Null
    Copy-Item (Join-Path $Root 'mod\LiveEditor.dll') -Destination $modsDir -Force
    $mf = Join-Path $Root 'mod\manifest.json'
    if (Test-Path $mf) { Copy-Item $mf -Destination (Join-Path $modsDir 'LiveEditor') -Force }
    Good "已安装 Mods\LiveEditor.dll"
} catch {
    Fail "无法安装模组：$($_.Exception.Message)"
}

# ------------------------------------------------------------------- 控制端应用
Step "正在安装控制端应用……"
$appDir = Join-Path $Game 'LiveEditorApp'
try {
    New-Item -ItemType Directory -Path $appDir -Force | Out-Null
    Copy-Item (Join-Path $Root 'app\*') -Destination $appDir -Recurse -Force
    Good $appDir
} catch {
    Fail "无法安装控制端应用：$($_.Exception.Message)"
}

$exe = Join-Path $appDir 'LiveEditorApp.exe'
if (Test-Path $exe) {
    try {
        $lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'SOTF Live Editor.lnk'
        $sc = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
        $sc.TargetPath = $exe
        $sc.WorkingDirectory = $appDir
        $sc.Description = '森林之子 - 实时编辑器'
        $sc.Save()
        Good "已创建桌面快捷方式：SOTF Live Editor"
    } catch {
        Warn "无法创建桌面快捷方式（仍可直接从 $appDir 运行应用）"
    }
}

# ----------------------------------------------------------------------- 完成
Say ""
if ($Failed) {
    Say "  安装结束，但存在错误 —— 请查看上方红色提示行。"
    Start-Sleep -Seconds 25
} else {
    Write-Host "  全部完成。" -ForegroundColor Green
    Say ""
    Say "  1. 启动《森林之子》并加载一个存档。"
    Say "  2. 从桌面打开 'SOTF Live Editor'。"
    Say ""
    Say "  多人模式：你必须是主机，或已启用作弊。"
    Say ""
    Start-Sleep -Seconds 10
}
