# BetterEmotes V81

按住 **V** 选动作，松开就能对队友竖中指、鼓掌、敬礼或来一段蹲踢舞。想让队友安静点？按 **0** 举牌，写上「别开门」，按回车给他们看。原版跳舞和指点仍用原来的按键。

**安装后还需手动导入两个资源文件。** 这是 ALAN_TEAM 维护的独立 V81 分支。原作者的动画与界面资源不随包分发。仅安装本插件时，功能会保持关闭。

## 安装 · Setup required

1. 安装 BepInEx 5 和 BetterEmotesV81。手动安装时，把本包的 `BepInEx` 文件夹合并到游戏或模组配置目录。
2. 从 [KlutzyBubbles 的 BetterEmotes 1.5.8](https://thunderstore.io/c/lethal-company/p/KlutzyBubbles/BetterEmotes/v/1.5.8/) 选择手动下载。打开原 ZIP 的 `BepInEx/plugins/BetterEmotes/`，只取 `animatorbundle` 和 `animationsbundle`。
3. 在当前配置中找到 **BetterEmotesV81.dll**，在它旁边新建 `BetterEmotes` 文件夹，放入这两个文件。管理器可能会改外层文件夹名，以 DLL 的实际位置为准。保留原 ZIP，更新后如资源被清理可重新导入。
4. 禁用旧版 BetterEmotes，勿同时加载原版 DLL。重启游戏。这个分支无需 InputUtils 或 Runtime Netcode Patcher，其他模组仍可能需要它们。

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

手柄默认按住左肩键，用右摇杆选择。方向键左右翻页，西侧面键提交、东侧面键取消。轮盘中心保留当前动作。中文牌文受游戏字体支持限制，联机文字最多 192 个 UTF-8 字节。

首次成功加载后，退出游戏，编辑 `BepInEx/config/alan.betteremotes.v81.cfg`，再重启。可调整按键、动作开关、切换间隔、两种舞步的移动速度和轮盘外圈停止选项。默认切换间隔 0.2 秒。这个分支使用配置文件改键。

## 谁能看到动作？

房主可以不装。要互相看见动作和牌文，双方都要完成安装并成功配对。未安装者只看到原版表现。配对成功后会补发当前动作和牌文，重连的队友无需让你重新打字。配对失败时仅本地显示。

同机 Windows 回环已测试。Steam 同房配对仍属实验功能，尚未用独立账号完成验收。跨电脑 LAN 只显示本机效果。请勿在牌文中写入私人信息。手柄、VR 和其他动画模组组合未全面测试。

## English

Hold **V** to pick one of eight extra gestures, or press **0** and write a sign. Vanilla dance and point keep their original bindings. This independent V81 fork moves key binding into the BepInEx config and creates props on demand.

**Manual setup is required.** Install BepInEx 5 and this plugin. Manually download [BetterEmotes 1.5.8 by KlutzyBubbles](https://thunderstore.io/c/lethal-company/p/KlutzyBubbles/BetterEmotes/v/1.5.8/). Copy only the two files from its `BepInEx/plugins/BetterEmotes/` folder into a new `BetterEmotes` folder beside `BetterEmotesV81.dll`, as shown above. Disable the old plugin and restart. Keep your original ZIP in case a manager update removes the files. This fork requires neither InputUtils nor Runtime Netcode Patcher.

Hold the left bumper and aim with the right stick. Use D-pad left/right to change pages and the west/east face buttons to submit/cancel. Edit `BepInEx/config/alan.betteremotes.v81.cfg` with the game closed to change bindings, individual gestures, cooldowns, movement speed and wheel behavior.

The host can play without the mod. Only paired players with the fork installed can exchange actions and sign text. Reconnecting peers receive the current gesture and sign when pairing succeeds. Local Windows loopback has been tested. Steam pairing is experimental and has not been verified across separate accounts. Cross-PC LAN and unpaired clients get local effects only. Controller and VR compatibility remain unverified.

## 灵感来源与致谢 / Inspiration & Credits

- [KlutzyBubbles / BetterEmotes](https://github.com/KlutzyBubbles/lc-better-emotes) · MIT code base, v1.5.8. Copyright (c) 2023 Lethal Company Community.
- [Sligili / More Emotes](https://thunderstore.io/c/lethal-company/p/Sligili/More_Emotes/) · original emote concept and assets credited by the upstream project.
- [ALAN_TEAM / BetterEmotesV81](https://github.com/AlanCratys/BetterEmotesV81) · independent V81 changes, documentation and original icon. Please report fork issues [here](https://github.com/AlanCratys/BetterEmotesV81/issues).

代码按 MIT 开源，完整可复现源码随包附于 `Source/`（详见 `Source/BUILD.md`）。第三方资源由各自权利人保留权利。本项目的开发、文档与图标绘制使用了 AI 辅助。
Code is available under MIT with reproducible source included in `Source/` (see `Source/BUILD.md`). Third-party assets are excluded. AI assisted development, documentation and original icon design.
