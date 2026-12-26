# BetterEmotes V81

按住 **V** 选动作，松开就能敬礼、鼓掌或跳舞。按 **0** 写下「别开门」，回车举牌。**1.2.0 支持与原版 BetterEmotes 1.5.8 队友双向互看动作和牌文**，双方可以保留各自的插件。

Hold **V** to pick a gesture and release to perform it. Press **0** to write a sign and **Enter** to show it. Version **1.2.0** is an update with BetterEmotes 1.5.8 two-way interop, V81 host late-join replay, and built-in/external fixes.

## 实机效果 · Visual Preview

内置蹲踢舞（按 **9**）已优化全周期腿部弯曲与第一人称视角高度，滑步舞（**6**）与抖臀舞（**7**）同步升级为无扭转腿部骨骼；混装房间中可直接看到原版 BetterEmotes 1.5.8 队友的动作与自定义牌文。

![1.2.0 内置蹲踢舞第三人称斜前方姿势与第一人称视角对照](docs/showcase/prisyadka-113.jpg)

![V81 1.2.0 房主实时查看 BetterEmotes 1.5.8 队友举牌](docs/showcase/mixed-158.jpg)

## 组队前先看房主装了什么 · Multiplayer

| 队友组合 · Players | 房主要求 · Host |
| --- | --- |
| V81 1.2.0 ↔ BetterEmotes 1.5.8 | 房主需运行这两个版本之一负责转发；**V81 1.2.0 当房主时**还会向后进房或重连的 1.5.8 队友自动补发当前动作和牌文。The host needs either version; a **V81 1.2.0 host** also replays ongoing gestures and signs to late-joining 1.5.8 teammates. |
| V81 ↔ V81 | 直连配对成功后，房主可以不装，且重连自动补发当前动作和牌文。Paired V81 players can use an unmodded host with automatic reconnect replay. |

**每台客户端只启用一个版本。** V81 玩家只需安装 BepInEx 5 和 BetterEmotesV81。原版队友可继续使用 1.5.8 及其依赖。使用 V81 1.1.2 及更早版本的玩家请先升级，单独导入动画文件无法增加联机功能。

## 1.2.0 兼容性大修亮点

- **原版 1.5.8 互通与后进房补发**：支持 V81 与原版 1.5.8 双向互看全部自定义动作、停止和牌文；V81 1.2.0 当房主时，后进房/重连的原版 1.5.8 队友也能立刻看到房内正在进行的动作与举牌文字。
- **外置双包远端动作修复**：使用 `ExternalOnly` 或 `Auto`（加载 1.5.8 双包）时，修复看内置版或其他队友做自定义动作可能停在待机不动的问题。
- **内置动作与换装优化**：优化蹲踢舞（9）全周期膝踝姿态与第一人称靴子高度，滑步舞（6）和抖臀舞（7）同步改用无扭转腿部骨骼；在飞船更换服装后，第一人称蹲踢腿部材质会自动同步。
- **切换、载具与移速修复**：从原版跳舞（1）/指向（2）直接切到自定义动作更顺滑且不再打断混装队友；在公司巡航车内自动屏蔽/退出动作与轮盘，死亡或切菜单不再卡住轮盘；修复蹲踢期间移速受其他效果影响后可能越跑越慢的问题。

## 动作来源

退出游戏，在 `BepInEx/config/alan.betteremotes.v81.cfg` 的 `[Assets]` 下修改 `AssetSource`，重启后生效。

| 选项 | 效果 |
| --- | --- |
| `Auto`（默认） | 优先使用完整可用的 1.5.8 双包，缺失或加载失败时使用内置动作 |
| `BuiltIn` | 只用自研动作、轮盘、牌面与拍手音效，忽略外部文件 |
| `ExternalOnly` | 仅用原版资源，加载失败时停用插件并提示 |

两名使用 V81 分支的队友可以选择不同的动作来源。双方交换动作编号与牌文，各自按本地选择显示，姿势和节奏可能不同。

### 可选安装原版资源

1. 从 [KlutzyBubbles 的 BetterEmotes 1.5.8](https://thunderstore.io/c/lethal-company/p/KlutzyBubbles/BetterEmotes/v/1.5.8/) 选择手动下载。打开原 ZIP 的 `BepInEx/plugins/BetterEmotes/`，只取 `animatorbundle` 和 `animationsbundle`。
2. 在当前配置中找到 **BetterEmotesV81.dll**，在它旁边新建 `BetterEmotes` 文件夹，放入这两个文件。管理器可能会改外层文件夹名，以 DLL 的实际位置为准。保留原 ZIP，更新后如资源被清理可重新导入。
3. 选择 Auto 或 ExternalOnly 并重启游戏。

```text
BetterEmotesV81.dll
BetterEmotes/
    animatorbundle
    animationsbundle
```

## 快捷键 · Controls

| 默认键 | 动作 | Action |
| --- | --- | --- |
| V | 按住打开轮盘，移动鼠标选择，松开执行 | Hold to open, aim and release |
| 3 | 竖中指，再按切换双手 | Middle finger, repeat for both hands |
| 4 | 鼓掌，再按切换变体 | Clap, repeat for the alternate |
| 5 | 害羞 | Shy |
| 6 | 滑步舞 | Griddy |
| 7 | 抖臀舞 | Twerk |
| 8 | 敬礼 | Salute |
| 9 | 蹲踢舞 | Prisyadka |
| 0 | 举牌写字，回车提交，右键取消 | Sign, Enter to send, right-click to cancel |

手柄默认按住左肩键，用右摇杆选择。方向键左右翻页，西侧面键提交、东侧面键取消。轮盘中心保留当前动作。中文牌文优先使用游戏字体，缺字时尝试本机已安装的中文字体。若系统和游戏都缺字，仍可能显示方框。联机文字最多 192 个 UTF-8 字节。

首次成功加载后，退出游戏，编辑 `BepInEx/config/alan.betteremotes.v81.cfg`，再重启。可调整按键、动作开关、切换间隔、两种舞步的移动速度和轮盘外圈停止选项。默认切换间隔 0.2 秒。这个分支使用配置文件改键。

## 联机范围

V81 直连配对成功时会补发当前动作和牌文。混装房间中，**V81 1.2.0 房主**会自动向后进房或重连的原版 1.5.8 队友补发当前动作和牌文；若由原版 1.5.8 当房主，原版自身不带后进房补发，请在队友进房后再举牌。未安装模组的房主无法为原版转发动作或牌文。

**混装提示**　原版 1.5.8 客机偶有 `SignUI.Update` 报错。遇到举牌异常，建议该队友也换用 V81 版，每台电脑只启用一个版本。

同机 Windows 回环已测试（含 BuiltIn、ExternalOnly 与原版 1.5.8 三端混装及后进房补发）。Steam 独立账号和跨电脑 LAN 混装尚未验收。请勿在牌文中写入私人信息。手柄、VR 和其他动画模组组合未全面测试。

## English

**Mixed rooms**  Original 1.5.8 clients may log a `SignUI.Update` error. If signs misbehave, switch the affected client to V81.

**Install BepInEx 5 and BetterEmotesV81.** Enable only one version per client. Teammates using BetterEmotes 1.5.8 can keep it and its dependencies. If you use V81 1.1.2 or earlier, update to 1.2.0 for mixed-room gesture and sign support. Importing animation files alone won’t enable multiplayer compatibility.

**1.2.0 highlights:** Full two-way interop with BetterEmotes 1.5.8 plus automatic late-join/reconnect replay of active gestures and sign text when hosted by V81 1.2.0; fixed remote custom gestures not animating for `ExternalOnly`/`Auto` (1.5.8 bundle) observers; clean transitions from vanilla Dance/Point into custom gestures; Company Cruiser & menu/death safety guards; suit material sync on first-person kick boots; twist-free leg IK across Prisyadka, Griddy, and Twerk; and no stacked slowdown when another effect changes speed mid-dance. Each player sees their own local animations, so poses and timing can differ.

Eight extra gestures, the wheel, signs and clap sounds are built in. The wheel also supports Dance and Point. Both vanilla shortcuts still work.

Set `AssetSource` under `[Assets]` in the config and restart. `Auto` prefers a complete compatible pair of bundles and falls back to the original procedural set made for this fork. `BuiltIn` ignores external files. `ExternalOnly` disables the plugin if the pair cannot load.

**Optional 1.5.8 visuals.** Manually download [BetterEmotes 1.5.8 by KlutzyBubbles](https://thunderstore.io/c/lethal-company/p/KlutzyBubbles/BetterEmotes/v/1.5.8/). Copy only the two files from its `BepInEx/plugins/BetterEmotes/` folder into a new `BetterEmotes` folder beside `BetterEmotesV81.dll`, as shown above. Disable the old plugin and restart. Keep your original ZIP in case a manager update removes the files.

Hold the left bumper and aim with the right stick. Use D-pad left/right to change pages and the west/east face buttons to submit/cancel. Edit `BepInEx/config/alan.betteremotes.v81.cfg` with the game closed to change bindings, individual gestures, cooldowns, movement speed and wheel behavior.

Paired V81 players can exchange actions and sign text with a stock host. Reconnecting direct peers receive the current gesture and sign when pairing succeeds. For mixed rooms, the host must run V81 1.2.0 or original BetterEmotes 1.5.8 to relay gestures and signs; a V81 1.2.0 host also replays ongoing gestures and sign text to late-joining 1.5.8 players (original 1.5.8 hosts do not replay prior signs). Local Windows loopback (BuiltIn + ExternalOnly + original 1.5.8, including late-join replay) has been tested. Separate Steam accounts and cross-PC LAN remain unverified. The sign uses game fonts and can fall back to an installed Chinese font on Windows. Unsupported characters may appear as squares. Controller and VR compatibility remain unverified.

## 灵感来源与致谢 / Inspiration & Credits

- [KlutzyBubbles / BetterEmotes](https://github.com/KlutzyBubbles/lc-better-emotes) · MIT code base, v1.5.8. Copyright (c) 2023 Lethal Company Community.
- [Sligili / More Emotes](https://thunderstore.io/c/lethal-company/p/Sligili/More_Emotes/) · original emote concept and assets credited by the upstream project.
- [ALAN_TEAM / BetterEmotesV81](https://github.com/AlanCratys/BetterEmotesV81) · independent V81 changes, documentation and original icon. Please report fork issues [here](https://github.com/AlanCratys/BetterEmotesV81/issues).

代码按 MIT 开源，对应源码见下方链接。第三方资源由各自权利人保留权利。本项目的开发、文档与图标绘制使用了 AI 辅助。
Code is available under MIT. Third-party assets are excluded. AI assisted development, documentation and original icon design.

[完整对应源码与构建说明 · Corresponding source and build files · v1.2.1](https://github.com/AlanCratys/BetterEmotesV81/tree/v1.2.1)
