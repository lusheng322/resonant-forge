# 素材与授权台账

新增的炉塔、霜桥、冰柱、飘雪、敌方悬浮造型和首领饰件由 ForgeRegions 与 EnemyForms 在运行时生成，沿用工程材质。守炉之王与裂阵者复用下列骨骼和动画资源。

| 项目 | 来源和使用方式 | 分发边界 |
| --- | --- | --- |
| 熔炉、铸造台、角色、刀刃、敌人模型和提示图形 | 本工程通过 Unity Primitive、变换、合批网格、材质参数及 uGUI 生成 | 源码在 Assets/Game，本里程碑为占位造型 |
| 炉鸣、武器及胜败声 | ForgeAudio 用正弦波与种子噪声生成 PCM | 无外部录音、音乐或采样文件 |
| 中文 HUD 字形 | Windows 已安装字体由 Font.CreateDynamicFontFromOSFont 运行时选择；缺少中文字形时显示英文 | 发行目录无需附带操作系统字体 |
| Unity Player、内置基础图元、UI 与运行时 | 随 Unity Editor 和已解析包构建；版本见 ProjectSettings/ProjectVersion.txt 和 Packages/packages-lock.json | 保留构建自带的运行库、许可文件。不得将引擎组件或系统字体作为素材包独立转售 |

阶段 2 至 CR-004 使用表中的项目自产占位素材。

## CR-005 实际素材样片

| 项目与版本 | 来源、授权和范围 | 本工程处理 |
| --- | --- | --- |
| KayKit Adventurers 1.0，Knight、Barbarian 和相应武器、动作及纹理 | Kay Lousberg，[官方仓库固定版本](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0/tree/672074b73ba276876a19e8816ecdc5241817ab47)，[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/legalcode)。包内原始许可随素材存放。可商用、改编和随项目分发，作者注明署名非强制。 | Blender 2.92 从官方 GLB 导出 FBX，保留骑士单手剑、蛮人双手斧与所需动作。Unity 6000.3 使用 Generic 骨架、原纹理与项目内置渲染材质。[包内许可](../Assets/Resources/ActionSample/LICENSE.txt) |
| 落砧斩双手大剑 | Kay Lousberg，[KayKit Adventurers 1.0](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0/tree/672074b73ba276876a19e8816ecdc5241817ab47) 的 `sword_2handed_color.gltf`，CC0。 | 副武器使用导出的 `Greatsword.fbx` 和原始配色纹理。[包内许可](../Assets/Resources/ActionSample/LICENSE.txt) |
| 落砧斩下砸动作 | Kay Lousberg，[KayKit Character Animations Free 1.1](https://kaylousberg.itch.io/kaykit-character-animations) 大型骨架的 `Melee_2H_Slam`，CC0。 | 重定向到骑士骨架，左手握点适配烘焙进独立的 `Melee_2H_Slam.anim`。[包内许可](../Assets/Resources/ActionSample/KayKit-Animations-LICENSE.txt) |
| AnvilImpact.wav | 本工程为样片制作的 44.1 kHz 单声道冲击声。无第三方录音与采样。 | 离线合成低频落地、金属谐振和短噪声，作为单独 PCM 音频资源导入，在落砧接触时播放。 |

## CR-013 角色与动画

| 项目与版本 | 来源 | 本工程处理 |
| --- | --- | --- |
| KayKit Adventurers 1.0 · Knight | [官方仓库固定版本](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0/tree/672074b73ba276876a19e8816ecdc5241817ab47)，CC0 1.0 | 在原模型基础上重导出，保留骑士、单手剑和本轮所用动作。 |
| KayKit Skeletons 1.0 · Minion、Warrior、Skeleton Axe | [官方仓库固定版本](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0/tree/15b62b9bad122f72926c10fb14d622c73819fa54)，CC0 1.0 | 将带动作的 GLB 转为 Generic FBX，保留骨架、所用动画和调色板。 [许可副本](../Assets/Resources/ActionSample/Skeletons-LICENSE.txt) |
| KayKit Character Animations Free 1.1 · 单手跳劈 | [官方发布页](https://kaylousberg.itch.io/kaykit-character-animations)，CC0 1.0 | 从 Free 1.1 中取 `Melee_1H_Attack_Jump_Chop`，按同名骨骼接入骑士。下载的公开归档以 SHA-256 与归档清单核对。 [许可副本](../Assets/Resources/ActionSample/KayKit-Animations-LICENSE.txt) |
| KayKit Dungeon Pack 1.0 · `hammer_uncommon` | [作者发布页](https://opengameart.org/content/kaykit-dungeon-pack-10)，CC0 1.0 | 重敌使用 `WarHammer.fbx`。玩家使用 `PlayerSlamHammer.fbx`，从同一原模型调整握点并沿轴延长木柄。 [许可副本](../Assets/Resources/ActionSample/KayKit-Dungeon-LICENSE.txt) |
| KayKit Dungeon Pack Free 1.1 · 模块化场景 | [作者发布页](https://kaylousberg.itch.io/kaykit-dungeon-pack)，CC0 1.0 | 使用免费档的 Unity FBX 和渐变图集。 [许可副本](../Assets/Resources/Dungeon/KayKit-Dungeon-1.1-LICENSE.txt) |
