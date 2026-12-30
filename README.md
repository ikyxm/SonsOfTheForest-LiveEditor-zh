# 森林之子 · 实时编辑器 汉化版

**Sons Of The Forest - Live Editor（中文汉化版）**

上游项目：[Nitro70/SonsOfTheForest-LiveEditor](https://github.com/Nitro70/SonsOfTheForest-LiveEditor)（v1.1.0，MIT 许可）

本仓库是 Live Editor 的完整汉化版本：控制端界面、状态提示、游戏内插件的报错与提示、安装脚本和说明文档均已译为中文，并包含可复现的汉化源码。

---

## 这是什么

Live Editor 是《森林之子》（Sons Of The Forest）的一个实时修改工具，由两部分组成：

- **游戏内插件**（`LiveEditor.dll`）：基于 RedLoader，无界面、不在屏幕上绘制任何内容；
- **控制端应用**（`LiveEditorApp.exe`）：独立窗口程序，通过本机 TCP 与插件通信。

在游戏运行、存档已加载的情况下打开控制端，所有操作立即生效——**无需保存，也无需重新加载**。支持：

- **物品**：按 ID / 名称 / 内部名搜索 308 件物品，添加到背包、从背包移除、镀索拉菲石镀层、生成到世界（准星处 / 面前，自动 / 直接 / Bolt 网络 / 控制台等多种生成方式）；
- **控制台**：浏览 362 条游戏内控制台命令，直接执行并查看输出；
- **物品数据**：编辑已持有物品的单件实例数据（镀层、暂停腐败、箭矢升级、GPS 定位 / 脉冲 / 提示音、断肢新鲜、弹药数、外观变体等）；
- **玩家**：实时查看并修改生命、耐力、水分、饱食、精力、活力、疾病、力量等状态；
- **工具与作弊**：解锁全部生成限制、解锁控制台、一键开关数十项作弊（无敌、隐身、无限耐力、无限材料、瞬间建造等）；
- **日志**：查看每次操作的结果明细。

## 界面截图

| 物品 | 物品数据 | 工具与作弊 |
| --- | --- | --- |
| ![物品页签](screenshots/items-tab.png) | ![物品数据页签](screenshots/item-data-tab.png) | ![工具与作弊页签](screenshots/tools-tab.png) |

## 下载与安装

### 方式一：下载发行包（推荐）

到本仓库的 [Releases](../../releases) 页面下载：

- `SonsOfTheForest-LiveEditor-zh-v1.1.0.zip` —— 完整安装包（解压后运行 `INSTALL.bat` 即可）；
- 或单独下载 `LiveEditorApp.exe`、`LiveEditor.dll`、`manifest.json` 手动放置。

安装步骤：

1. **关闭游戏**；
2. 运行 `INSTALL.bat`（全程无提问、无需管理员权限，会自动找到游戏目录；未安装 RedLoader 时自动安装）；
3. 启动《森林之子》并加载一个存档；
4. 从桌面打开 **SOTF Live Editor**，程序会自动连接游戏。

> 多人模式：你必须是主机，或已启用作弊。

如果安装程序找不到游戏，可设置环境变量后再运行，或在 `LiveEditorApp.exe` 同目录放置内容为游戏路径的 `gamedir.txt`：

```bat
setx SOTF_GAME_DIR "D:\Steam\steamapps\common\Sons Of The Forest"
```

### 方式二：从源码构建

需要 [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0)，且本机已安装《森林之子》与 RedLoader（插件工程需要引用游戏目录 `_Redloader\net6` 下的程序集）：

```powershell
.\build.ps1 -Dotnet "C:\Program Files\dotnet\dotnet.exe" -GameDir "D:\Steam\steamapps\common\Sons Of The Forest"
```

产物输出到 `_build\`：

| 产物 | 放置位置 |
| --- | --- |
| `_build\LiveEditorApp.exe` | `<游戏目录>\LiveEditorApp\LiveEditorApp.exe` |
| `_build\LiveEditor.dll` | `<游戏目录>\Mods\LiveEditor.dll` |
| `plugin\LiveEditor\manifest.json` | `<游戏目录>\Mods\LiveEditor\manifest.json` |

也可以直接运行 `installer\INSTALL.bat` 把 `app\`、`mod\` 安装进游戏。若希望恢复上游「构建即部署到 Mods」的行为，去掉 `plugin\LiveEditor\LiveEditor.csproj` 中 `DeployToMods` 目标上的 `Condition` 即可。

## 汉化范围

| 部分 | 汉化情况 |
| --- | --- |
| 控制端界面（`app/`） | 窗口标题、全部页签、按钮、表头、下拉框、悬停提示、说明文字、状态栏与日志提示、玩家状态名、模式名 |
| 游戏内插件（`plugin/`） | 返回给控制端的错误消息、提示与模块跳过原因（协议字段、命令名、错误码、JSON 键保持英文） |
| 安装与文档 | `INSTALL.bat` 全部提示、`installer/README.txt`、`manifest.json` 描述、参考手册的章节标题与说明 |
| 保持原样 | 物品内部名 / 类型等游戏内部标识、插件写入 RedLoader 日志的诊断信息、参考手册中的物品表与英文命令描述 |

更详细的说明见 [`docs/汉化说明.md`](docs/汉化说明.md)。

## 目录结构

```text
.
├─ app/                        控制端应用源码（WPF，.NET 6）
│  ├─ global.json
│  └─ LiveEditorApp/
├─ plugin/                     游戏内插件源码（RedLoader，.NET 6）
│  ├─ global.json
│  └─ LiveEditor/
├─ installer/
│  ├─ INSTALL.bat              安装脚本（批处理 + PowerShell 混写，已汉化）
│  └─ README.txt               安装与卸载说明（已汉化）
├─ tools/                      上游维护工具（协议测试客户端、参考数据生成脚本等）
├─ reference/                  上游导出的游戏数据（物品 / 命令 JSON 与文本）
├─ docs/
│  └─ 汉化说明.md               汉化范围、构建方法与注意事项
├─ screenshots/                界面截图
├─ SOTF_ITEM_IDS_AND_CONSOLE_COMMANDS.txt   物品 ID 与控制台命令参考手册（中文说明版）
├─ build.ps1                   一键构建脚本
├─ LICENSE                     MIT（Copyright © 2026 Nitro70）
└─ README.md
```

## 与上游的差异

- 所有面向用户的界面文字、插件消息、安装提示与说明文档译为中文；
- `MainWindow.xaml` 字体设置为 `Microsoft YaHei UI, Segoe UI`，下拉框使用 `Tag` 携带协议值，界面文案与协议值解耦；
- `plugin/LiveEditor/LiveEditor.csproj` 的 `DeployToMods` 目标增加 `Condition`，避免构建时自动覆盖游戏目录；
- 新增 `build.ps1` 一键构建脚本与本中文 README；
- 功能与协议行为与上游 v1.1.0 保持一致。

## 许可与致谢

本项目基于 [Nitro70/SonsOfTheForest-LiveEditor](https://github.com/Nitro70/SonsOfTheForest-LiveEditor)，遵循 [MIT License](LICENSE)。原项目版权归 Nitro70 所有；汉化修改同样以 MIT 许可发布。

非官方爱好者作品，与 Endnight Games 无关。游戏内物品名称来自游戏自身的本地化数据，随游戏语言显示。
