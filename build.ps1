# 汉化版源码构建脚本（需要 .NET 6 SDK，且本机已安装《森林之子》与 RedLoader）
#
# 用法示例：
#   .\build.ps1 -Dotnet "D:\dotnet6\dotnet.exe" -GameDir "D:\Steam\steamapps\common\Sons Of The Forest"
#
# 产物：
#   ..\_build\LiveEditorApp.exe        （复制到 项目目录\app\LiveEditorApp.exe）
#   ..\_build\LiveEditor.dll           （复制到 项目目录\mod\LiveEditor.dll）
param(
    [string]$Dotnet  = "dotnet",
    [string]$GameDir = "",
    [string]$OutDir  = (Join-Path $PSScriptRoot "..\_build")
)

$ErrorActionPreference = 'Stop'
$pluginProj = Join-Path $PSScriptRoot 'plugin\LiveEditor\LiveEditor.csproj'
$appProj    = Join-Path $PSScriptRoot 'app\LiveEditorApp\LiveEditorApp.csproj'

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

# 1) 构建游戏内插件（DeployMods=false：不自动覆盖游戏目录，产物手动复制）
$args1 = @('build', $pluginProj, '-c', 'Release', '-p:DeployMods=false')
if ($GameDir) { $args1 += "-p:GameDir=$GameDir" }
& $Dotnet @args1
if ($LASTEXITCODE -ne 0) { throw "插件构建失败" }
Copy-Item (Join-Path $PSScriptRoot 'plugin\LiveEditor\bin\Release\LiveEditor.dll') -Destination (Join-Path $OutDir 'LiveEditor.dll') -Force

# 2) 发布自包含单文件控制端应用
& $Dotnet publish $appProj -c Release -r win-x64 --self-contained -o (Join-Path $OutDir 'app')
if ($LASTEXITCODE -ne 0) { throw "应用发布失败" }
Copy-Item (Join-Path $OutDir 'app\LiveEditorApp.exe') -Destination (Join-Path $OutDir 'LiveEditorApp.exe') -Force -ErrorAction SilentlyContinue

Write-Host "构建完成，产物位于 $OutDir"
