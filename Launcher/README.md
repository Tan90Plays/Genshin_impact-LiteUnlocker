# 启动器原生模块

Launcher.cpp 实现游戏进程创建与按插件清单注入 DLL。WinForms 界面位于 ../UnlockerGUI/；两部分的生命周期、运行目录、配置协议和构建流程见 ../docs/LAUNCHER_DESIGN.md。

完整构建从仓库根目录运行 package-release.ps1。Launcher.dll 会作为资源嵌入启动器 EXE；插件源码和可复制产物位于 ../PluginPackages/<插件 ID>/。
