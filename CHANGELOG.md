# 1.2.1

- **启动探测与日志优化**：将可选兼容插件检测（`Patcher.hasMod`）由遍历全部已装插件改为 `Chainloader.PluginInfos` O(1) 哈希直查，消除大型整合包开启 Debug 时的数百行启动扫描刷屏；同步将 `LCVR` 状态探测改为目标程序集 O(1) 反射直查。
- **系列图标焕新**：升级为 `ALAN_TEAM` 统一视觉体系 `V81.04` 图标（经典手势 · BETTEREMOTES），并同步重绘入口（`draw_icon.py` / `thunderstore/icon.ps1`）。联机协议与动作逻辑与 `1.2.0` 完全兼容互通。

## English

- **Startup probe & log optimization**: Switched optional compatibility detection (`Patcher.hasMod`) from scanning every loaded plugin to O(1) `Chainloader.PluginInfos.ContainsKey` lookup (eliminating hundreds of startup debug log lines in large modpacks), and upgraded `LCVR` flag detection to O(1) direct assembly lookup.
- **Series icon refresh**: Updated the package icon to the `ALAN_TEAM` `V81.04` series artwork (with synchronized `draw_icon.py` / `thunderstore/icon.ps1`). Fully wire-compatible with `1.2.0` and original `1.5.8`.

# 1.2.0

- **原版 BetterEmotes 1.5.8 双向互通**：可与保留原版 1.5.8 的队友互看动作、停止与自定义牌文；当房主运行 V81 1.2.0 时，后进房或重连的原版 1.5.8 队友也能自动收到房内正在进行的动作与牌文。
- **修复外置原版资源远端动作不播放与道具绑定**：使用 `ExternalOnly` 或 `Auto` 加载 1.5.8 双包时，现在可以正确播放队友发起的所有自定义动作（含与内置版 V81 队友混装），并修复首次举牌与第一人称蹲踢腿部在外置动画控制器下未绑定的问题。
- **修复原版动作切自定义动作冲突**：从游戏自带跳舞（1）或指向（2）直接切换到自定义动作时，不再残留原版动作叠加，也不会在混装房间里被原版待机状态打断。
- **优化内置骨骼与换装表现**：全面优化蹲踢舞全周期膝踝弯曲与第一人称踢腿视野，滑步舞（6）与抖臀舞（7）同步改用无扭转腿部骨骼；在飞船换装后，第一人称蹲踢腿部材质会自动跟随新服装。
- **修复巡航车、减速累积与断连问题**：在公司巡航车驾驶/乘坐状态下禁用并自动退出自定义动作与轮盘，补齐死亡/菜单/空引用防护；修复蹲踢期间移速被其他效果改动后可能越跑越慢的问题，并修复同机联机断连可能闪退的问题。

- 混装时原版 1.5.8 客机偶有 `SignUI.Update` 报错。遇到举牌异常可改用 V81 版。

## English

- Original 1.5.8 clients may log a `SignUI.Update` error in mixed rooms. Switch to V81 if signs misbehave.
- **BetterEmotes 1.5.8 two-way interop**: Share custom gestures, stops, and sign text with teammates running original BetterEmotes 1.5.8. When the host runs V81 1.2.0, late-joining or reconnecting 1.5.8 players automatically receive ongoing gestures and sign text.
- **Fixed external-bundle remote animations & prop binding**: Players using `ExternalOnly` or `Auto` with 1.5.8 bundles now reliably animate remote teammates' custom gestures (including when paired with `BuiltIn` V81 players), and external Sign / first-person Prisyadka props now bind cleanly to the Animator on first use.
- **Clean vanilla-to-custom transitions**: Switching directly from vanilla Dance (1) or Point (2) into a custom gesture no longer leaves the vanilla animation layered underneath or resets remote 1.5.8 teammates back to idle.
- **Built-in rig & suit fixes**: Optimized the full built-in Prisyadka squat-kick cycle and lowered first-person kick boots to keep the center view clear; upgraded Griddy (6) and Twerk (7) to twist-free leg IK; first-person kick boots now follow suit changes.
- **Cruiser, speed, and stability fixes**: Blocked and auto-cancelled custom gestures and the emote wheel while inside the Company Cruiser, added menu/death/null guards, fixed stacked slowdown after Prisyadka when another effect changes speed mid-dance, and fixed a possible disconnect crash during local loopback play.

# 1.1.2

- 轮盘选中跳舞或指向后松开即可执行，保留原版快捷键和动作冷却。修复选中后没有反应的问题。
- 内置轮盘提前准备界面和字体，减少首次打开时集中加载的工作。
- Release the wheel on Dance or Point to perform the vanilla action. Original shortcuts and cooldowns still apply.
- The built-in wheel prepares its controls and fonts ahead of the first open.

# 1.1.1

- 精简安装包，源码和构建工具移至 GitHub。游戏功能和配置保持不变。
- Smaller install. Source and build tools are on GitHub. Gameplay and settings are unchanged.

# 1.1.0

- 装好插件就能使用八种额外动作、双手变体、轮盘和举牌。拍手音效由程序合成。
- 保留 BetterEmotes 1.5.8 双包支持。队友可以选择不同动作来源，已有资源默认优先。
- 举牌时会尝试使用系统中文字体，减少中文显示为方框的情况。
- 修正鼠标回到轮盘中心后仍可能触发上一个动作的问题。

## English

- Built-in gestures, variants, wheel, sign and synthesized claps work without imported assets.
- Optional BetterEmotes 1.5.8 visuals take priority by default. Paired V81 clients can choose independently.
- Signs can use an installed Chinese font when the game font lacks a character.
- Returning to the center of the wheel clears the last selection.

# 1.0.1

- 随 Thunderstore 发行包一并附带完整可复现 MIT 源码目录（`Source/`，含构建与打包脚本 `Source/BUILD.md`、`Source/package.py`）；运行逻辑与 `1.0.0` 一致，仍不包含第三方动画/音频资源包。

## English

- Bundles the complete reproducible MIT source tree under `Source/` inside the Thunderstore release archive (including `Source/BUILD.md` and `Source/package.py`). No runtime behavior changes from `1.0.0`; third-party asset bundles remain excluded.

# 1.0.0

- 首个 V81 独立公开版。保留八种额外动作、轮盘与自定义牌文，按键可在配置文件中修改。
- 房主无需安装。配对成功后补发当前动作和牌文。Steam 多账号联机尚待验证。
- 标牌和蹲踢舞道具按需加载。进房后分帧准备轮盘和输入框，提前按键也能打开。
- 需从 BetterEmotes 1.5.8 手动导入两个资源文件。缺失时插件会停用并在日志中提示目标位置。

## English

- First public V81 fork with eight extra gestures, a selection wheel, configurable controls and custom signs.
- Paired players exchange active gestures and signs when reconnecting. The host can play without this mod. Steam support is experimental.
- Props are created on demand. Wheel and sign input preparation is spread across frames after joining.
- Import both bundles manually from BetterEmotes 1.5.8. Missing files disable the plugin and log the expected location.
