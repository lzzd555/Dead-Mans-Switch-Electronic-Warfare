# 内容与引用索引 — DMS: Electronic Warfare

自有 Def / 类型 / 程序集身份与文件、上游引用与消费者。只登记本模组相关项。

## 自有内容

| 身份 | 类型 | 文件 | 关联/消费者 |
| --- | --- | --- | --- |
| `DMS_EW_BaseResearch`（Abstract） | ResearchProjectDef | `Defs/ResearchProjectDefs/EW_Research.xml` | 本模组 5 项研究共同父：HiTechResearchBench / Spacer / `DMS_Tab` |
| `DMS_EW_Basis` | ResearchProjectDef | 同上 | 解锁 5 腰带 + 2 一次性配件（待做）；前置 `DMS_UAVBasis` + `MicroelectronicsBasics` |
| `DMS_EW_CooperativeIFF` | ResearchProjectDef | 同上 | 信标敌我识别开关（C# 读取）；前置 + `DMS_DeadMansSwitch` |
| `DMS_EW_BioSignal` | ResearchProjectDef | 同上 | 信标作用面扩展（C# 读取）；前置 + `DMS_Prosthetic` |
| `DMS_EW_OpticalCamouflage` | ResearchProjectDef | 同上 | 解锁战术隐身斗篷；前置 + `DMS_Plasfiber` |
| `DMS_EW_GhostProject` | ResearchProjectDef | 同上 | 解锁 Ghost 培育配方；前置 + `DMS_Hypothesis` |
| `DMS.ElectronicWarfare.dll` | 程序集（net10.0） | `Source/DMS.ElectronicWarfare/`（输出至 `Assemblies/`） | 入口 `ElectronicWarfareMod`，Harmony id `LZZD.DMS.ElectronicWarfare` |
| `DMS_EW_Belt_*`（FireControl/Jamming/OpticLock/PhotonicBlind/ServoLock，+抽象 `DMS_EW_BeltBase` ParentName=原版 ApparelBase） | ThingDef（腰带） | `Defs/ThingDefs_Apparel/EW_DroneBelts.xml` | 3 充能 `ammoCountPerCharge 1`（原版 CompProperties_ApparelReloadable）；45 格双目标部署 `Verb_LaunchEWBeacon` + `DMS_EW_DeployDrone`；各用 `DroneBelt_EW/Belt_<款式>_Worn_*` 三向穿戴图，灯色取自对应物品图标；配方 FabricationBench/手工8/25000 ticks/研究 DMS_EW_Basis |
| `DMS_EW_Beacon_*`（5 型 + 抽象 `DMS_EW_BeaconBase`） | ThingDef（悬浮无人机） | `Defs/ThingDefs_Misc/EW_DroneBeacons.xml` | `ThingWithComps`，可选中、不可搬运；2700 ticks 自毁；光环 7 格由 `CompEWDroneBeacon` 驱动；`Beacon_*.png` 沿用技能图标 `Deploy_EWDrone.png` 的机身，各型号以灯色区分 |
| `DMS_EW_H_*`（5 型光环 Hediff） | HediffDef | `Defs/HediffDefs/EW_AuraEffects.xml` | 数值=设计文档 §3.1；HediffComp_EWAuraTracker 负责离场自清理 |
| C#：`CompEWDroneBelt` / `Verb_LaunchEWBeacon` / `CompEWDroneBeacon`（静态登记表）/ `HediffComp_EWAuraTracker` | 类 | `Source/DMS.ElectronicWarfare/{Comps,Verbs,HediffComps}/` | 目标筛选：机械体→IFF(增益限同阵营/减益限 HostileTo)→BioSignal 扩有机体；同类光环不叠加（GetFirstHediffOfDef 判重） |
| `DMS_EW_Lance_ServoFuser` / `DMS_EW_Lance_ProtocolOverrider`（+抽象 `DMS_EW_LanceBase`） | ThingDef（一次性配件） | `Defs/ThingDefs_Apparel/EW_Lances.xml` | Belt 槽/1 充能/射程 1.49/warmup 0.5/用完销毁；各用 `EW_Lance/Lance_<款式>_Worn_*` 三向枪套，灯色取自对应物品图标；沿用 Pack 查找与正常 Belt 绘制顺序；配方 FabricationBench/手工8/10000·12000 ticks/DMS_EW_Basis |
| `DMS_EW_H_ServoFuse` / `DMS_EW_H_ProtocolOverride` | HediffDef | `Defs/HediffDefs/EW_LanceEffects.xml` | 前者 11 阶段 Moving setMax 0.91→0.10（severity 线性，常规 3600/超重型 10800 ticks）；后者 statFactors 0.8/0.8 + 阵营剥离狂暴（超重型 3600 ticks 到期恢复） |
| C#：`CompEWLance` / `Verb_UseEWLance` / `HediffComp_EWServoFuse` / `HediffComp_EWProtocolOverride` | 类 | `Source/DMS.ElectronicWarfare/{Comps,Verbs,HediffComps}/` | 超重型判定 `pawn.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy`（原版字段，DMS 机兵同样使用） |
| `DMS_EW_DroneTakeoff` / `DMS_EW_DroneCruise` / `DMS_EW_DroneDescent` / `DMS_EW_LanceImpact` | SoundDef | `Defs/SoundDefs/EW_Sounds.xml`、`Sounds/DMS_EW/` | 无人机三个阶段的播放音量均为素材音量的 70%；飞行前后各播放一次，巡航循环跟随 `EWDroneFlyer.DrawPos`，进入下降或离图时结束。两款配件共用厚甲贯穿音，只在成功注入时于目标位置播放。 |
| `DMS_EW_Apparel_StealthCloak` | ThingDef（Shell 层斗篷） | `Defs/ThingDefs_Apparel/EW_StealthCloak.xml` | 配方 Plasfiber 60/Polyester 40/冲压 1/高级 2，手工 10/18000 ticks/DMS_EW_OpticalCamouflage |
| `DMS_EW_H_StealthCloaked` | HediffDef（隐形载体） | `Defs/HediffDefs/EW_StealthCloaked.xml` | 核心 HediffCompProperties_Invisibility（visibleToPlayer）+ DisappearsOnDeath；存续由斗篷 comp 管理 |
| C#：`CompEWStealthCloak`（+静态 `AlertRadiusOverride` 钩子） | 类 | `Source/DMS.ElectronicWarfare/Comps/CompEWStealthCloak.cs` | 三条件：Drafted + CurJob∈{Goto,Wait_Combat} + 警戒圈内无敌（默认 7 格）；破隐 600 ticks 重构冷却；Ghost 块注册 4 格覆写 |
| 渲染回退图 `apparel_{east,north,south}.png` | 贴图 | `Textures/Things/Apparel/StealthCloak/` | Female 版拷贝；引擎若支持 `_{体型}_{方向}` 变体则用 5 体型图，否则回退通用，两路不粉框 |

### 已核实的 1.7 接口事实（编译器/原版 XML 双重验证，2026-11-16）

- `Thing.GetComp<T>` 不存在，在 `ThingWithComps` 上；`Thing.Faction` 1.7 只读（阵营存 comp 字段 + Scribe_References）
- `ThingWithComps` 无 `AgeTicks`（信标自计龄 + Scribe）
- `CompProperties_ApparelReloadable` 字段：maxCharges/ammoDef/**ammoCountPerCharge**/baseReloadTicks/soundReload/chargeNoun（原版 XML 在用）
- StatDef 均在原版 `Stats_Pawns_Combat.xml`：AimingDelayFactor / RangedCooldownFactor / ShootingAccuracyPawn / MeleeCooldownFactor
- `HediffComp.CompPostTick(ref float)`；`ThingComp.PostDeSpawn(Map, DestroyMode)`
- **机兵重量级是原版原生概念**：`Core/Defs/MechWeightClassDefs/MechWeightClassDefs.xml` 定义 Light/Medium/Heavy/**UltraHeavy** 四档；XML 节点在种族 ThingDef 的 race 段，C# 为 `Verse.RaceProperties.mechWeightClass`（**不在 PawnKindDef**），比较用 `Verse.MechWeightClassDefOf.UltraHeavy`；DMS 全系机兵沿用（超重型 ×6）
- `Pawn.SetFaction(Faction)` 可写（与只读的 `Thing.Faction` 相对）；`MentalStateDefOf.Berserk` + `TryStartMentalState(def, forced: true)` + `MentalStateHandler.Reset()` 编译实证存在
- 精密台配方样板（Apparel_Various.xml）：unfinishedThingDef UnfinishedTechArmor + recipeUsers FabricationBench，effectWorking 省略走默认
- 虚拟游戏根：`.local/game-root/`（Version.txt+Data 符号链接 + Assembly-CSharp.dll），lookup.py 用它免 macOS 布局问题

### CLI 决定数值（腰带块）

- 腰带 MarketValue 1100 / Mass 2.5 / MaxHitPoints 100 / EquipDelay 1（设计未指定，参照原版腰带量级）
- Verb：基础瞄准 0.5 秒、未设 hotKey（避免与原版烟幕腰带 Misc4 冲突）、仅手动施放；自定义 Job 以施法者为 TargetA、实际瞄准与部署位置为 TargetB。
- 无人机 `drawSize` 为 `(0.975, 0.975)`，地图绘制宽高均为原来的 75%；腰带图标仍为 1.1。无人机沿用 Item 高度，100 耐久、不挡路且不可搬运。选点预览和选中时都从无人机组件读取半径；组件吸收非近战且非爆炸的伤害。

### 待游戏加载验证的风险点（静态检查无法证明）

- `haulable` 字段若 1.7 改名，加载时报 XML 错误（低风险）
- 信标 Item 类别 + selectable/haulable false 是否完全免点击/免搬运，需实机确认
- 光环对 DMS 合成人（HumanlikeMech，预期 IsMechanoid=true）的作用面需实机确认

## 数值取舍记录（CLI 决定，参照上游）

- 研究 baseCost：1500 / 2000 / 2500 / 1500 / 5000。参照 DMS 同级：`DMS_Material` 1000、`DMS_Hypothesis` 3000、`DMS_Synthroid` 6000。
- techLevel 全部 Spacer：内容用到高级零部件与 DMS 后期科技（`DMS_Hypothesis` 同为 Spacer）。
- researchView 坐标带 Y6.5~8.1 / X4~6：避开 DMS 本体占用行（Y1.2 / 3.2 / 4.5 / 5.7，见 Core `1.7/Defs/Research/ResearchProject.xml`）。

## 上游引用（已验证存在，2026-11-16）

| 引用 | 提供方 | 位置（工坊 294100/） |
| --- | --- | --- |
| `DMS_Tab`、`DMS_UAVBasis`、`DMS_DeadMansSwitch`、`DMS_Prosthetic`、`DMS_Plasfiber`、`DMS_Hypothesis` | DMS 本体 v2.0.5（3819799478，`Aoba.DeadManSwitch.Core`） | `1.7/Defs/Research/`（ResearchProject.xml / DMS_OccultechResearchTab.xml） |
| `Tungsteel`、`Plasfiber`、`Polyester`、`ComponentStamped`、`Artifuscle`、`Neurocomputer` | DMS 本体 | `1.7/Biotech/Defs/DMS_Recipes_MechGestator*.xml`、`DMS_Mechlink.xml` 等（后续块引用时逐个核对为准） |
| `DMS_MechGestatorSynthetic` | DMS: Synthetic（3374615241，`Aoba.DeadManSwitch.Synthetic`） | `1.6/Defs/DMS_Production.xml` |
| `BaseAutomatroidHumanRace`、`Fortified.HumanlikeMech`、`DMS_Mech_Lady`、`DMS_LongJump`、`DMS_WeaponInprint` | DMS 本体 / Synthetic | `1.7/Defs/Things_Race/`、`1.7/Defs/Abilities/Common.xml` 等 |

注意：上表「已验证存在」= grep 到 defName 字符串于对应 mod 文件；各 Def 的完整字段契约（techLevel、cost、comps 结构）在对应功能块制作时用 lookup.py / 局部读取复核。
| `DMS_Mech_Ghost`（ThingDef + PawnKindDef，模板 DMS_Mech_Lady） | 种族 | `Defs/ThingDefs_Race/EW_Ghost.xml` | ParentName=BaseAutomatroidHumanRace/BaseAutomatroidKind（DMS Core）；Fortified.HumanlikeMech；带宽 2/技能 20/工作 6 类 |
| `DMS_EW_Ability_Camouflage` / `DMS_EW_Ability_LongJump` | AbilityDef | `Defs/AbilityDefs/EW_GhostAbilities.xml` | 前者 Verb_CastAbility 自体+自定义 Comp 施加 900t 隐形（CD 10000）；后者 Verb_CastAbilityJump range 22/charges 2/CD 900 |
| `DMS_EW_H_ActiveCamouflage` / `DMS_EW_H_TacticalSynergy` | HediffDef | `Defs/HediffDefs/EW_GhostHediffs.xml` | 战术协同 4 阶段阈值 0.334/0.667/1.0（=5/10/15 游戏日）；HackingSpeed MayRequire Ideology；极致档 BandwidthCost -1 |
| `DMS_Make_Ghost` | RecipeDef | `Defs/RecipeDefs/EW_GhostRecipes.xml` | ParentName=DMS_SyntheticRecipe（Synthetic），4 周期，§4.2 材料（Artifuscle 120 等） |
| 复活兼容 patch | PatchOperationPathAdd | `Defs/Patches/EW_ResurrectCompat.xml` | Corpse_DMS_Mech_Ghost → DMS_ResurrectSynthetic.fixedIngredientFilter |
| C#：`CompEWTacticalSynergy`（进度随 pawn 存档）/ `CompAbilityEffect_EWCamouflage` / Mod 接线（Ghost→斗篷 4 格） | 类 | `Source/DMS.ElectronicWarfare/{Comps,Abilities}/` + Mod.cs | ThingComp 存档钩子为 PostExposeData（CompExposeData 是 HediffComp 的） |

### Ghost：可选脸部重绘

同时启用 [The Dead Man's Switch - Synthetic - [NL]FA Retexture](https://steamcommunity.com/sharedfiles/filedetails/?id=3587353919) 时，游戏启动后从该模组读取 Lady 的无发版正面和侧面素材，仅在内存中合成 Ghost 的脸部。Ghost 的紫发、头部装具、背面、图标和存档数据不变。重绘模组仅是可选加载顺序，不要求安装 Facial Animation，也不会给 Ghost 添加面部动画。未启用、素材缺失或无法合成时仍使用本模组自带贴图，不分发第三方素材。

游戏内复查：启用重绘模组后重启游戏，载入有 Ghost 的存档（或用开发者操作「DMS-EW → 生成 Ghost」），检查四个方向；向西走时脸朝左且两枚发卡可见，向东走时脸朝右且无发卡。停用重绘模组后重启并复查，确认只恢复原脸，不改变走路朝向。

西向发卡参考水平翻转后的 Lady 侧面贴图，别在靠近顶发的侧发上，两枚的内端分别贴住脸与侧发的交界，不覆盖脸部描边。原版与可选重绘的 `_west` 贴图都按东向像素坐标存放：Fortified 的头部网格会在绘制西向时翻转贴图，所以在编辑器里看到它朝右是正常的。东向是另一侧，不显示发卡。
