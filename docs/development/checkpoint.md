# 当前检查点

更新:2026-11-16(第五块:MG-KM "Ghost" 完成,**全部 6 块落地**,静态全绿;待运行时验证)

## 已完成

- 只读环境检查 + 目标确认(仅 1.7,XML + C#),见 [project-overview.md](project-overview.md)
- .NET SDK 10.0.404 安装并验证(net10.0 编译冒烟通过)
- 用户在 Steam 更新游戏;本机现为 **1.7.5005 rev1082**,1.7 布局、程序集/运行时配置/Harmony 引用全部手工核对完毕(哈希见概览)
- 模组核心设定、科技树演进、全部细节数值、幽灵（带宽 2 / 20 级技能 / 电子战术协同 4 阶段成长 Buff：每阶 5 日、征召 2×；2026-11-16 改为移动能力/骇入速度 +10/20/35/50%、操作能力/意识 +1/5/10/20%，移除 MoveSpeed 加值）及精密制造台/合成培育舱全套配方已定稿并记录至 [../design/design-doc.md](../design/design-doc.md)（含 5 种无人机腰带 45 格射程/7 格光环/3 充能/45s 存续及光环叠加规则、2 种 0.5s 前摇一次性配件及超重型限制、MG-KM "Ghost" 面板/15s 隐身/22 格位移/Lady 级装备兼容、战术隐身斗篷 10s 重构冷却、第 4 节全套配方表）
- 全套 **46 张 RGBA PNG 美术素材**已生成至 [../../Textures/](../../Textures/) 并在生成时完成尺寸 / RGBA / 非空边界框 / 四角透明校验：
  - `Things/Apparel/DroneBelt_EW/`（8 张：`Belt_*.png` 5 型 + 穿戴三向）
  - `Things/Building/DroneBeacon/`（6 张：`Beacon_*.png` 5 型悬浮信标 + `DroneCapsule.png` 发射胶囊）
  - `Things/Apparel/EW_Lance/`（5 张：`Lance_ServoFuser.png` / `Lance_ProtocolOverrider.png` + 枪套三向）
  - `Things/Synthroid/Ghost/`（7 张：`icon.png` 256² + `head_{south,east,north}.png` 512² + `body_{south,east,north}.png` 256²；头部直接基于 DMS 原版 Lady 改绘，保留面部/发卡/机械耳机并将银发改为紫发锐利造型；身体沿用 *DMS: Synthetic* 的 `Maiden/body_{south,east,north}.png` 素体并重合成 `icon.png`）
  - `Things/Apparel/StealthCloak/`（16 张：`icon.png` + `Female/Male/Thin/Hulk/Fat` 5 体型三向）
  - `UI/Ability/`（4 张：`Ghost_Camouflage.png`, `Ghost_LongJump.png`, `Deploy_EWDrone.png`, `Use_EWLance.png`）
- 4 张高对比拼合预览图与交互式预览文档（`asset_preview.md`）已完成人工视觉核对（含原版 Lady 与紫色锐利版 Ghost 的三向对比图），待用户审阅确认

## 已验证工具链

- .NET SDK **10.0.404**(formula `dotnet@10`,keg-only):`/opt/homebrew/opt/dotnet@10/bin/dotnet`,`DOTNET_ROOT=/opt/homebrew/opt/dotnet@10/libexec`。net10.0 classlib 编译冒烟通过(0 警告 0 错误)。
- 备注:cask `dotnet-sdk`(11.0.100)因 pkg 需 sudo 密码在后台 shell 中失败,已改用 formula 方案,无需 sudo,版本与 1.7 的 net10.0 TFM 精确匹配。未改全局 PATH,按会话导出 DOTNET_ROOT 使用。
- C# 编译引用三件套齐备:游戏程序集(`RimWorld.app/Contents/MacOS/`)、Harmony(工坊 2009463077 `1.7/Assemblies/0Harmony.dll`)、SDK 10。
- Python 3.14.7 + Pillow 12.2.0 + numpy 2.4.4：4× SSAA 素材生成管线运行通过（已保留在会话 scratch 脚本中，便于按反馈快速重绘）。

## 下一动作

1. **研究树块完成**（2026-11-16）：`Defs/ResearchProjectDefs/EW_Research.xml` 5 项，前置与 DMS 本体核对存在
2. **腰带块完成**（2026-11-16）：5 腰带 / 5 信标 / 5 光环 Hediff，编译与交叉引用全绿
3. **一次性配件块完成**（2026-11-16）：2 配件（Verb_UseEWLance 贴身 1.49 格 / warmup 0.5 / 用完即毁）+ 2 HediffComp（伺服熔断 severity 线性 3600/10800 ticks + 11 阶段 Moving setMax 0.91→0.10；协议覆写 SetFaction(null)+Berserk 强制维持，超重型 3600 ticks 到期恢复原阵营）。**超重型判定用原版 `pawn.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy`**（用户纠正两次后实证：字段在 RaceProperties 不在 PawnKindDef）。编译 0 警 0 错（Pawn.SetFaction/TryStartMentalState(forced:)/MentalStateHandler.Reset 全部编译实证），交叉引用+贴图全过
4. **隐身斗篷块完成**（2026-11-16）：`DMS_EW_Apparel_StealthCloak`（Shell 层/Torso，配方 Plasfiber 60+Polyester 40+冲压 1+高级 2/手工 10/18000 ticks/DMS_EW_OpticalCamouflage）+ CompEWStealthCloak（征召 + 仅 Goto/Wait_Combat + 警戒圈无敌 三条件；破隐 600 ticks 重构冷却，中途断条件重新计时；静态 `AlertRadiusOverride` 钩子留给 Ghost 4 格）。隐形本体 `DMS_EW_H_StealthCloaked` 用核心 `HediffCompProperties_Invisibility`（样板=原版 PsychicInvisibility，去 Disappears 留 DisappearsOnDeath，无 DLC 依赖）。**渲染风险决策**：引擎对 `_{体型}_{方向}` 穿戴变体约定未证实（原版无先例、DMS 变体全是种族素体图），已用 Female 版生成通用三向回退图兜底。编译 0 警 0 错，交叉引用+贴图全过
5. **Ghost 块完成**（2026-11-16）：`DMS_Mech_Ghost` 种族（ParentName=BaseAutomatroidHumanRace，模板 DMS_Mech_Lady：thingClass Fortified.HumanlikeMech / 移速 6.5 / 健康 ×1.1 / 锐钝 0.2 / 带宽 2 / mechFixedSkillLevel 20 / 工作 Hauling·Hunting·Firefighter·Doctor·Research·Crafting / MechApparel + WeaponImprint + Medieval-Spacer 武器过滤 / 头部用 Ghost 三向图 headOffset 同 Lady）+ PawnKind（combatPower 200，abilities 挂 2 技能）+ `DMS_EW_Ability_Camouflage`（Verb_CastAbility 自体 + CompAbilityEffect_EWCamouflage 施加 900 ticks Disappears 隐形，CD 10000）+ `DMS_EW_Ability_LongJump`（Verb_CastAbilityJump，range 22/charges 2/CD 900）+ `DMS_EW_H_TacticalSynergy` 4 阶段（severity=穿戴等效/1200000，阈值 0.334/0.667/1.0；HackingSpeed 带 MayRequire Ideology）+ CompEWTacticalSynergy（进度存 comp 随 pawn 存档，脱下保留，征召 2×）+ 培育配方 `DMS_Make_Ghost`（ParentName=DMS_SyntheticRecipe，4 周期，§4.2 全量材料）+ 复活兼容 patch（Corpse_DMS_Mech_Ghost 加入 DMS_ResurrectSynthetic 原料）+ Mod 入口接线斗篷 4 格警戒圈。**全部 6 块（研究树/腰带/配件/斗篷/Ghost/配方）已落地**，编译 0 警 0 错，交叉引用 13852 Def 池全过
6. **下一里程碑：运行时验证**（用户此前指示攒到里程碑一起做）——软链到 Mods 或开发模式加载，逐项过：About 解析、研究树出现、腰带释放/光环生效、配件注入/狂暴/超重型时长、斗篷三条件隐形/破隐冷却/Ghost 4 格、Ghost 培育/技能/协同成长、贴图锚点（Ghost 头身偏移、斗篷体型变体拾取、信标渲染）、haulable 字段合法性。素材审阅仍待用户

## 待选项 / 缺证据

- 画像 `rimworld-1.7.4977-rev1248` 与本机 1.7.5005 rev1082 存在 drift:契约查询可用,涉及签名/新 API 时以本机程序集为准核对
- RimSage 在线查证是否接入(可选,不阻塞)
- RimSearcher/DecompilerServer 未安装(按需再说)
- 运行时加载验证与游戏内贴图/锚点偏移（如 `Ghost` 头身偏移与 `StealthCloak` 层级遮挡）尚未在客户端内验证，将在 `Defs/` 与 `Assemblies/` 搭建完成后实机检查
