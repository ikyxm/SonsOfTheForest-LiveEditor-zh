森林之子 - 实时编辑器（SONS OF THE FOREST - LIVE EDITOR）
====================================================================

如何安装

  运行  INSTALL.bat

就这么简单。全程无提问，也不需要管理员权限。

安装程序会：
  - 在任意磁盘上自动找到游戏（通过 Steam 的注册表项及其库列表，
    大约只需 50 毫秒）
  - 如果尚未安装 RedLoader，则自动安装
  - 把模组放到  <游戏目录>\Mods\LiveEditor.dll
  - 把控制端应用放到  <游戏目录>\LiveEditorApp\
  - 在桌面创建名为“SOTF Live Editor”的快捷方式

运行前请先关闭游戏。


如何使用

  1. 启动《森林之子》并加载一个存档。
  2. 从桌面打开“SOTF Live Editor”。

它会自动连接。你所做的任何修改都会立即作用于正在运行的游戏——
无需保存，也无需重新加载。

多人模式下，你必须是主机，或者已启用作弊。


如果找不到你的游戏

告诉它游戏在哪里，然后重新运行 INSTALL.bat：

  setx SOTF_GAME_DIR "D:\Games\Sons Of The Forest"

应用本身也有覆盖方式：在 LiveEditorApp.exe 旁边新建一个名为
gamedir.txt 的文件，把游戏文件夹路径写进去。


卸载

从游戏目录中删除以下内容：
  Mods\LiveEditor.dll
  Mods\LiveEditor\
  LiveEditorApp\

本工具不会向你的存档写入任何内容，因此无论如何你的存档都不受影响。


目录说明

  INSTALL.bat   安装程序
  mod\          游戏内插件（无界面——不会在屏幕上绘制任何内容）
  app\          控制窗口（自包含，无需安装 .NET）

源码、完整文档以及物品 ID / 控制台命令参考：
https://github.com/Nitro70/SonsOfTheForest-LiveEditor

MIT 许可。非官方爱好者作品，与 Endnight Games 无关。
