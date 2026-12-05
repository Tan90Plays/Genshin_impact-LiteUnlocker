#include "Config.h"
#include "LogicHotkeys.h"
#include <algorithm>
#include <string>
#include <cstdio>
#include <cerrno>
#include <cmath>
#include <cstdlib>
#include <Windows.h>

ModConfig g_Config;

namespace Config {

    ModConfig& Get() { return g_Config; }

    // 用 Windows 原生 INI API 读取，格式与原 FufuLauncher 完全一致：
    //   [Section]
    //   Value=xxx
    static int ReadInt(LPCSTR section, int defaultVal, LPCSTR file) {
        return GetPrivateProfileIntA(section, "Value", defaultVal, file);
    }

    static float ReadFloat(LPCSTR section, float defaultVal, LPCSTR file) {
        char buf[32];
        char defStr[32];
        snprintf(defStr, sizeof(defStr), "%f", defaultVal);
        GetPrivateProfileStringA(section, "Value", defStr, buf, 32, file);
        return (float)atof(buf);
    }

    static std::string ReadString(LPCSTR section, LPCSTR file) {
        char buf[128]{};
        GetPrivateProfileStringA(section, "Value", "", buf, sizeof(buf), file);
        return buf;
    }

    static std::string ReadHotkey(LPCSTR section, LPCSTR file) {
        std::string value = ReadString(section, file);
        char type[32]{};
        GetPrivateProfileStringA(section, "Type", "", type, sizeof(type), file);
        if (_stricmp(type, "key") != 0) return value;
        char* end = nullptr;
        const long code = std::strtol(value.c_str(), &end, 10);
        if (end != value.c_str() && *end == '\0') {
            if (code == 0) return {};
            if (code < 1 || code > 254) return {};
            char binding[16]{};
            std::snprintf(binding, sizeof(binding), "vk:0x%02lX", code);
            return binding;
        }
        return value; // 旧版组合键配置仍可读取。
    }

    // 取得本 dll 所在目录下的 config.ini 路径
    // 注意：用 dll 自身模块的路径，而不是 exe 路径
    std::string GetConfigPath() {
        char path[MAX_PATH];
        HMODULE hm = NULL;
        GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS |
                           GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           (LPCSTR)&g_Config, &hm);
        GetModuleFileNameA(hm, path, sizeof(path));

        std::string fullPath = path;
        size_t lastSlash = fullPath.find_last_of("\\/");
        std::string dirPath = (lastSlash != std::string::npos)
                              ? fullPath.substr(0, lastSlash) : ".";
        return dirPath + "\\config.ini";
    }

    void Load() {
        std::string cfgPath = GetConfigPath();
        LPCSTR file = cfgPath.c_str();

        // 每个键固定叫 Value，section 名沿用原仓库
        g_Config.debug_console         = ReadInt("DebugConsole",   0, file);

        g_Config.enable_fps_override   = ReadInt("FpsUnlock",      0, file);
        g_Config.selected_fps          = ReadInt("TargetFps",      60, file);
        g_Config.primary_fps           = ReadInt("FpsPrimary", g_Config.selected_fps, file);
        g_Config.alternate_fps         = ReadInt("FpsAlternate", 0, file);
        g_Config.fps_toggle_hotkey     = ReadHotkey("FpsToggleHotkey", file);
        g_Config.enable_vsync_override = ReadInt("VSync",          1, file);

        LogicHotkeys::Configure("", "", "", g_Config.fps_toggle_hotkey, "");

        g_Config.enable_fov_override   = ReadInt("FovUnlock",      0, file);
        g_Config.fov_value             = ReadFloat("FovValue",     45.0f, file);
        g_Config.enable_fov_limit_check= ReadInt("FovLimitCheck",  1, file);

        // FOV 平滑过渡速度（0~1，每帧靠近目标的比例）
        float spd = ReadFloat("FovTransitionSpeed", 0.05f, file);
        if (spd < 0.0f) spd = 0.0f;
        if (spd > 1.0f) spd = 1.0f;
        g_Config.fov_transition_speed = spd;

        // UI 体验优化
        g_Config.enable_remove_team_anim = ReadInt("RemoveTeamAnim", 0, file);
        g_Config.enable_domain_map       = ReadInt("EnableDomainMap", 0, file) == 1;
        g_Config.disable_ultimate_anim   = ReadInt("DisableUltimateAnim",
                                                   ReadInt("DisableCameraMove", 0, file), file);
        g_Config.hide_uid               = ReadInt("HideUID", 0, file);

        // 视觉效果
        g_Config.disable_fog            = ReadInt("DisableFog", 0, file);
        g_Config.disable_character_fade = ReadInt("DisableCharFade", 0, file);

        // 随身合成台
        g_Config.enable_redirect_craft_override = ReadInt("RedirectCraft", 0, file);
        g_Config.craft_key                      = ReadInt("CraftKey", 0, file);

        // 随身烹饪
        g_Config.enable_auto_cook               = ReadInt("AutoCook", 0, file);
        g_Config.auto_cook_key                  = ReadInt("AutoCookKey", 0, file);
    }

} // namespace Config
