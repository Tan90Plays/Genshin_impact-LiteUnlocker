#pragma once
#include <string>

namespace LogicHotkeys {
// 0=no action; 1=logic toggle; 2/3=logic presets; 4=render FPS toggle; 5=Mitya C6 toggle.
void Configure(const std::string& toggle, const std::string& preset1,
               const std::string& preset2, const std::string& fpsToggle,
               const std::string& mityaC6Toggle);
int Poll(bool gameFocused);
}
