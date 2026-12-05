# 主插件：LiteUnlockerMain

**目录：** [源码](../source/) · [默认配置](../config.ini) · [可复制产物](../output/LiteUnlockerMain/)。复制整个 output/ 的内容到目标启动器的 Plugins/。

**目录 / DLL：**`Plugins/LiteUnlockerMain/SimpleUnlocker.dll`。启动器首次运行时从内嵌资源安装，默认启用。清单与默认值由 [PluginCatalog](../../../UnlockerGUI/PluginCatalog.cs) 生成；配置在同目录 `config.ini`。禁用 DLL 后再次运行启动器会更新 `.dll.disabled` 文件而保留禁用状态。

## 入口与运行

`DllMain` → [`MainWorker`](../source/dllmain.cpp) → [`Config::Load`](../source/Config.cpp) → [`Hooks::Init`](../source/Hooks.cpp)。工作线程不在加载器锁内安装 Hook；它监视自身 `config.ini`，在修改后重新读取并同步可选的秘境地图 Hook。主插件用特征码扫描游戏模块、解析部分相对调用并对固定偏移作字节验证；某项入口缺失时该项不生效。安装结果写入同目录 `diag.json`，文本日志写入 `unlocker.log`。`diag.json` 是**主插件**的诊断，只反映主插件状态。

## 功能入口与原理

| 功能 | 关键配置节 | 原生入口与处理 |
| --- | --- | --- |
| 解锁帧率 / 关闭垂直同步 | `FpsUnlock`、`TargetFps`、`FpsPrimary`、`FpsAlternate`、`FpsToggleHotkey`、`VSync` | [`hk_GetFrameCount`](../source/Hooks.cpp) 处理游戏自报帧计数；`hk_ChangeFov` 在游戏更新路径调用已解析的 `SetFrameCount`，按目标 FPS 设置帧数，并可调用 `SetSyncCount(false)`。游戏前台的组合键在 `LogicHotkeys::Poll` 中切换主/备选值，写回 `TargetFps`。 |
| 视角 | `FovUnlock`、`FovValue`、`FovTransitionSpeed`、`FovLimitCheck` | `hk_ChangeFov` 将原生传入值逐帧向目标值过渡；过场保护仍按配置决定是否放行原生镜头值。 |
| 队伍和大招动画 | `RemoveTeamAnim`、`DisableUltimateAnim` | `hk_OpenTeam` 跳过已识别的队伍切换过渡；`hk_EventCamera` 对已验证的事件镜头入口直接返回，避免大招镜头移动。 |
| 隐藏 UID | `HideUID` | 游戏更新路径每隔约 2 秒查找 UID 水印 UI 对象并设为不可见；不改变账户或服务器 UID。 |
| 视觉效果 | `DisableFog`、`DisableCharFade` | `hk_DisplayFog` 复制雾参数并关闭本地雾标志；`hk_PlayerPerspective` 将角色透明度参数设为完全不透明。 |
| 随身合成 / 烹饪 | `RedirectCraft`、`CraftKey`、`AutoCook`、`AutoCookKey` | 前台按键请求转交游戏更新线程；合成使用 `CraftPartner` 打开页面，并可在 `hk_CraftEntry` 中改写合成台入口；烹饪由 [`Cooking.cpp`](../source/Cooking.cpp) 特征扫描、临时补丁与页面调用实现。热键值仍是 Windows 虚拟键码，界面显示按键名称。 |
| 秘境奖励来源跳转地图 | `EnableDomainMap` | [`DomainMap::SetHookEnabled`](../source/DomainMap.cpp) 校验指定国服 7.2 构建和调用链后，仅放行秘境内奖励来源对应的地图跳转，其余路径交给原函数。 |

默认设置以 [PluginCatalog](../../../UnlockerGUI/PluginCatalog.cs) 和交付的 [config.ini](../config.ini) 为准。`FpsAlternate=0` 表示不启用备选挡位；`CraftKey` 和 `AutoCookKey` 分别预设 F12、F10，但对应功能关闭时不触发。

## 版本边界与详细记录

主插件的基础 Hook 依赖游戏函数特征码，隐藏 UID 使用经过入口字节验证的固定偏移；版本变化可能只使部分功能失效。秘境地图单独要求指定国服 7.2 EXE，国际服或其他构建不会照搬该入口。不同游戏环境仍需分别验证。帧率和秘境地图的历史研究分别见 [FPS 挡位](../../../docs/README_FPS_TOGGLE.md) 与 [秘境地图](../../../docs/README_DOMAIN_MAP.md)。
