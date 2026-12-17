# BetterEmotes V81

按住 **V**，把鼠标移到想做的动作上，松开就能敬礼、鼓掌或跳一段蹲踢舞。按 **3** 竖中指，再按一次换成双手。想无声提醒队友？按 **0** 写下「别开门」，按回车举给他们看。

**1.1.2 自带八种额外动作、轮盘、自定义标牌和拍手音效。** 选中跳舞或指向后松开轮盘键即可执行，原版快捷键仍然可用。

- **第一次安装**　安装 BepInEx 5 和 BetterEmotesV81 即可。无需另装动作包、InputUtils 或 Runtime Netcode Patcher。
- **从 1.0.x 升级**　如果你已经导入 BetterEmotes 1.5.8 的两份资源，更新前先备份。更新后只要文件仍在原位，就会继续使用熟悉的动作。想试新动作，选择 `BuiltIn` 即可，无需删除旧文件。
- **和队友一起玩**　房主可以不装。两名成功配对的 V81 玩家可以分别使用内置和原版动作，互相看见动作和牌文。Steam 跨账号配对仍在实验中。

**请停用旧版 BetterEmotes.dll。** 本分支独立维护，兼容 1.5.8 的资源文件，无法与旧版插件互联。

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

## 谁能看到动作？

房主可以不装。要互相看见动作和牌文，双方都要完成安装并成功配对。未安装者只看到原版表现。配对成功后会补发当前动作和牌文，重连的队友无需让你重新打字。配对失败时仅本地显示。

同机 Windows 回环已测试。Steam 同房配对仍属实验功能，尚未用独立账号完成验收。跨电脑 LAN 只显示本机效果。请勿在牌文中写入私人信息。手柄、VR 和其他动画模组组合未全面测试。

## English

Hold **V**, aim at a gesture and release to salute, clap or kick into a Prisyadka. Press **3** once for the middle finger and again for both hands. To warn a teammate without speaking, press **0**, type “Don’t open it” and hit **Enter** to hold up your sign.

**Version 1.1.2 includes eight extra gestures, a wheel, custom signs and clap sounds.** Release the wheel on Dance or Point to use the vanilla action. Both original shortcuts still work.

- **New players** only need BepInEx 5 and BetterEmotesV81. No separate asset download, InputUtils or Runtime Netcode Patcher is required.
- **Upgrading from 1.0.x?** Back up both 1.5.8 bundles before updating. If they stay in place, the plugin keeps using them. Choose `BuiltIn` to try the new gestures without deleting anything.
- **Playing together?** The host can play without the mod. Paired V81 players can mix built-in and imported visuals. Each sees the same gesture rendered in their own style. Steam pairing across accounts is experimental.

**Disable the old BetterEmotes.dll.** This independent fork supports the original 1.5.8 assets. The old plugin uses a different network protocol.

Set `AssetSource` under `[Assets]` in the config and restart. `Auto` prefers a complete compatible pair of bundles and falls back to the original procedural set made for this fork. `BuiltIn` ignores external files. `ExternalOnly` disables the plugin if the pair cannot load.

**Optional 1.5.8 visuals.** Manually download [BetterEmotes 1.5.8 by KlutzyBubbles](https://thunderstore.io/c/lethal-company/p/KlutzyBubbles/BetterEmotes/v/1.5.8/). Copy only the two files from its `BepInEx/plugins/BetterEmotes/` folder into a new `BetterEmotes` folder beside `BetterEmotesV81.dll`, as shown above. Disable the old plugin and restart. Keep your original ZIP in case a manager update removes the files.

Hold the left bumper and aim with the right stick. Use D-pad left/right to change pages and the west/east face buttons to submit/cancel. Edit `BepInEx/config/alan.betteremotes.v81.cfg` with the game closed to change bindings, individual gestures, cooldowns, movement speed and wheel behavior.

Only paired players with the fork installed can exchange actions and sign text. Reconnecting peers receive the current gesture and sign when pairing succeeds. Local Windows loopback has been tested. Steam pairing is experimental and has not been verified across separate accounts. Cross-PC LAN and unpaired clients get local effects only. The sign uses game fonts and can fall back to an installed Chinese font on Windows. Unsupported characters may appear as squares. Controller and VR compatibility remain unverified.

## 灵感来源与致谢 / Inspiration & Credits

- [KlutzyBubbles / BetterEmotes](https://github.com/KlutzyBubbles/lc-better-emotes) · MIT code base, v1.5.8. Copyright (c) 2023 Lethal Company Community.
- [Sligili / More Emotes](https://thunderstore.io/c/lethal-company/p/Sligili/More_Emotes/) · original emote concept and assets credited by the upstream project.
- [ALAN_TEAM / BetterEmotesV81](https://github.com/AlanCratys/BetterEmotesV81) · independent V81 changes, documentation and original icon. Please report fork issues [here](https://github.com/AlanCratys/BetterEmotesV81/issues).

代码按 MIT 开源，对应源码见下方链接。第三方资源由各自权利人保留权利。本项目的开发、文档与图标绘制使用了 AI 辅助。
Code is available under MIT. Third-party assets are excluded. AI assisted development, documentation and original icon design.

[完整对应源码与构建说明 · Corresponding source and build files · v1.1.2](https://github.com/AlanCratys/BetterEmotesV81/tree/v1.1.2)
