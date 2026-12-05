# LiteUnlocker 启动器开发设计

## 组成

LiteUnlocker 1.2.1 由 .NET 8 WinForms 界面、原生 `Launcher.dll` 和主插件 `SimpleUnlocker.dll` 组成。界面选择游戏程序、编辑主插件配置并调用原生启动器；原生启动器创建挂起的游戏进程，加载插件 DLL，再恢复游戏主线程。主插件在自己的工作线程安装 Hook。

| 目录 | 用途 |
| --- | --- |
| `UnlockerGUI/` | 启动界面、插件卡片、配置编辑与运行目录管理 |
| `Launcher/` | 游戏进程启动与 DLL 注入 |
| `PluginPackages/LiteUnlockerMain/` | 主插件配置、源码、开发说明与可复制产物 |
| `Plugin/` | 主插件共用的快捷键解析、Hook 保护和 MinHook 静态库 |

## 运行目录

EXE 同级存在 `Plugins/` 时使用便携模式；单独运行 EXE 时使用 `%LocalAppData%\LiteUnlocker\runtime\`。启动器首次运行时安装 `Plugins/LiteUnlockerMain/`，其中 `config.ini` 与 `SimpleUnlocker.dll` 同级。旧版根目录配置会归档后迁移；游戏路径保存在 `launcher.json`。便携 ZIP 预置主插件目录。

原生加载器按插件目录读取 `[General] File`，只加载指向该目录中 DLL 的有效配置。禁用时 DLL 改名为 `.dll.disabled`，新状态在下次启动游戏时生效。主插件的 `diag.json` 和日志位于同一插件目录。

## 配置协议

每个配置节以 `Name`、`Type`、`Value` 描述选项。快捷键的 `Type = key` 对应十进制 Windows 虚拟键码，`0` 表示不绑定；有限选项的 `Type = enum` 使用 JSON `Options`。配置界面编辑值时保留其他元数据。主插件可继续读取此前保存的字符串组合键，以便升级后保留原设置。

## 构建与验证

`SimpleUnlocker.sln` 列出界面、原生启动器和主插件。Windows x64、Visual Studio 2022 C++ Build Tools、.NET 8 SDK 是构建环境。运行根目录 `package-release.ps1` 会生成主插件产物、自包含 EXE、便携 ZIP 和 SHA-256 校验文件。

构建和配置界面检查已通过。Hook 的实际效果受游戏版本、函数入口与进程布局影响；固定地址和特征码在游戏更新后必须重新验证。
