# LiteUnlocker 1.2.1

LiteUnlocker 是 Windows x64 游戏启动器及主插件。主插件提供帧率、视角、画面和部分界面行为设置。项目基于 [原始 LiteUnlocker](https://github.com/wannabeabetterman/LiteUnlocker) 与 [FufuLauncher.UnlockerIsland](https://github.com/FufuLauncher/FufuLauncher.UnlockerIsland) 的相关实现修改；许可和来源见 [LICENSE](LICENSE) 与 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

修改或注入游戏客户端可能违反服务条款，并存在账号封禁、崩溃和功能失效风险。特征码及 Hook 依赖游戏版本；请仅用于学习、研究和本地测试。

## 下载与使用

从 [1.2.1 Release](https://github.com/Tan90Plays/Genshin_impact-LiteUnlocker/releases/tag/v1.2.1) 下载 `LiteUnlocker1.2.1.zip`。解压后保持 EXE 和 `Plugins/` 同级，运行 EXE 并选择游戏程序。启动器会加载 `Plugins/LiteUnlockerMain/config.ini`，可在主插件卡片里编辑设置。单独运行 EXE 时，运行目录为 `%LocalAppData%\LiteUnlocker\runtime\`。

## 主插件功能

- 解锁帧率、关闭垂直同步，并设置主/备选帧率及游戏前台切换热键。
- 修改视角，控制过渡速度及过场镜头保护。
- 调整队伍切换和大招镜头动画、UID 水印、雾效与角色半透明效果。
- 通过快捷键打开随身合成台或烹饪界面。
- 在已验证的特定国服 7.2 构建中，允许从秘境奖励来源跳转地图。

主插件的完整配置与运行边界见 [开发说明](PluginPackages/LiteUnlockerMain/development/README.md)。`Type = key` 使用 Windows 虚拟键码，`Type = enum` 的有限选项由 `Options` 声明。配置界面可编辑这两种类型。历史变化见 [更新日志](docs/CHANGELOG.md)。

## 编译

需要 Visual Studio 2022 C++ Build Tools（MSVC v143、Windows SDK）和 .NET 8 SDK。在 PowerShell 中执行：

```powershell
.\package-release.ps1
```

脚本构建 `Launcher.dll`、`SimpleUnlocker.dll`、`LiteUnlocker1.2.1.exe`、`LiteUnlocker1.2.1.zip` 和 SHA-256 校验文件。源码位于 `Launcher/`、`UnlockerGUI/`、`PluginPackages/LiteUnlockerMain/source/`；启动器设计见 [设计文档](docs/LAUNCHER_DESIGN.md)。

功能在游戏更新后可能失效。主插件的部分入口有版本和字节校验；校验失败时对应功能停用。发行版构建及配置界面检查已通过，实际游戏环境仍需按具体版本验证。