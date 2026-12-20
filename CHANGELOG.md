# 1.1.3

- 现在能看到原版 BetterEmotes 1.5.8 队友开始和停止动作，也能互看牌文。混装时，房主需安装 V81 1.1.3 或原版 1.5.8。每人只启用一个版本。
- 修复跳舞期间移速被其他效果改动时，反复按 9 并取消后可能越跑越慢的问题。舞蹈中的移速设置仍然生效。
- 优化内置蹲踢舞全周期骨骼姿态与第一人称腿部视野：修正膝盖屈伸、支撑脚落点、脚踝随动与深蹲节奏，降低第一人称踢腿高度避免遮挡视线。
- 修复同机联机时断开连接可能导致游戏退出的问题。

## English

- Share gestures, stops and sign text with BetterEmotes 1.5.8 players. Mixed rooms require a host running V81 1.1.3 or BetterEmotes 1.5.8. Enable only one version per player.
- Fixed a slowdown that could stack after repeatedly starting and stopping Prisyadka when another effect changed movement speed mid-dance. Your configured dance speed still applies.
- Optimized the full built-in Prisyadka squat-kick cycle (knee bend, planted foot placement, ankle follow-through and squat bounce) and lowered the first-person kick legs to keep the center view unobstructed.
- Fixed a possible crash when disconnecting during local loopback play.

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
