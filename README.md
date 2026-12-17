# 鸣炉 · Resonant Forge

**[在 B 站观看《鸣炉》实机演示](https://www.bilibili.com/video/BV1UvmdzkE5w/)** · 八种技能、双槽换装、强化组合与两幕首领战

Windows x64 单人第三人称动作 Roguelike。普通远征共 12 战，无尽试炼每 6 战挑战一次首领。失败后重新开局，没有局外属性养成。首战无技能，战后从三张卡中选择技能或强化，再按地图连线决定路线。八个技能中最多同时装备两个。[技能与遗物图鉴](Project_Documents/铸途图鉴.md)

## 两幕首领与混编遭遇

第一幕在赤铜炉城迎战守炉之王。第二幕进入霜镜庭院，穿过霜镜女皇的交叉冰棱。远程齐射、咒印和冲锋会预判走位。看到地面预警后试着反向移动，或者先打断结界师，切断保护同伴的绿线。

| 赤铜炉城 | 霜镜庭院 |
| --- | --- |
| ![守炉之王](Project_Documents/Verification/Expedition/Exp-king.png) | ![霜镜女皇](Project_Documents/Verification/Expedition/Exp-boss.png) |

## 运行与操作

- [操作说明](Project_Documents/炉心远征试玩.txt) · [项目拆解](Project_Documents/炉心远征.md)
- Unity 6000.3.28f1 打开 Assets/Scenes/Foundry.unity，进入 Play 模式。通过菜单「鸣炉 → 构建炉心远征」生成 Windows 包。构建产物保存在本地 Builds 目录。
- 移动转向用 WASD，鼠标转镜，按住左键连击，Shift 闪避，Q / E 施放技能，Esc 暂停和改键。标题和暂停菜单的设置页可以切换无边框全屏。
- [素材与许可](Project_Documents/ASSET_LICENSES.md)

![分支地图](Project_Documents/Verification/Expedition/Exp-map.png)

## 路线与构筑

![分支地图](Project_Documents/Verification/Expedition/Exp-map.png)

选中节点即保存路线。离开未结算的商店后继续游戏，仍会回到同一批商品。战斗中退出则从本战开头重试。普通远征和无尽试炼使用独立存档。

| 首战选择 | 双槽换装 |
| --- | --- |
| ![首战奖励](Project_Documents/Verification/Expedition/Exp-initial.png) | ![技能配置](Project_Documents/Verification/Expedition/Exp-full.png) |

## 代码与验证

- [ForgeArena](Assets/Game/ForgeArena.cs) 从 Foundry 场景启动，运行时创建角色、战场与界面。
- [RunData](Assets/Game/RunData.cs) 管理种子、路线、奖励及存档校验。[Expedition](Assets/Game/Expedition.cs) 管理房间、增援与结算。
- [EnemyTactics](Assets/Game/EnemyTactics.cs) 处理蓄力预警、预判与命中。[EnemyRules](Assets/Game/EnemyRules.cs) 管理控制保护。
- 在项目根目录用 Windows PowerShell 分别执行 `Tests\SkillBuildChecks.ps1`、`Tests\RunEnemyChecks.ps1` 和 `Tests\ExpeditionRulesChecks.ps1`，检查技能组合、敌人规则与远征状态迁移。
- [Windows 独立版检查记录](Project_Documents/Verification/Expedition/Windows.txt) 覆盖改键、补给续关、控制抗性及自动战斗。自动通关结果不能代表真人难度。
