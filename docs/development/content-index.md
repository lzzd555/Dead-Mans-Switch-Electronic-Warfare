# 内容与引用索引 — DMS: Electronic Warfare

自有 Def / 类型 / 程序集身份与文件、上游引用与消费者。只登记本模组相关项。数值以 `Defs/` 与 `Source/` 为准，本页对应 2026-11-27 的工作区状态（含 `0ff4938` 的进阶配件内容、`52d2250` 的恐惧思维树补丁修正与 `5ac6659` 的机械指挥同步手环），以及 2026-11-27 新增的幽灵自行组建远行队与驾驶能力（后两项均未进游戏复核）。

## 自有内容

| 身份 | 类型 | 文件 | 关联/消费者 |
| --- | --- | --- | --- |
| `DMS_EW_BaseResearch`（Abstract） | ResearchProjectDef | `Defs/ResearchProjectDefs/EW_Research.xml` | HiTechResearchBench / Spacer / `DMS_Tab`；`DMS_EW_Basis` 与 `DMS_EW_AdvancedLances` 继承 |
| `DMS_EW_Basis` | ResearchProjectDef | 同上 | 基础战术无人机；`DMS_Tab`，1500 点；前置 `DMS_MechBasis` + `MicroelectronicsBasics`；解锁信标无人机与基础 5 腰带（机械加工台） |
| `DMS_EW_AdvancedLances` | ResearchProjectDef | 同上 | 进阶电子战配件；`DMS_Tab`，4000 点；前置 `DMS_EW_Basis` + 原版 `Fabrication`；解锁 3 一次性配件与机械指挥同步手环（精密装配台）以及进阶 2 腰带（机械加工台） |
| `DMS_EW_CooperativeIFF` | ResearchProjectDef | 同上 | 协同式识别；`DMS_ExpeditionalKnowledge` 分页 / `DMS_Sealed`（II 级封存），1000 点；前置 `DMS_EW_Basis`；`CompEWDroneBeacon` 读取作敌我筛选开关 |
| `DMS_EW_BioSignal` | ResearchProjectDef | 同上 | 生物信号识别；同一分页与等级，1000 点；前置 `DMS_EW_Basis`；`CompEWDroneBeacon` 读取后光环扩展至非机械体 |
| `DMS_EW_GhostProject` | ResearchProjectDef | 同上 | 「幽灵」特勤计划；`DMS_ExpeditionalKnowledge` / `DMS_Restricted`（I 级管制），750 点；前置 `DMS_Hybrid`；解锁战术隐身斗篷与 `DMS_Make_Ghost` |
| `DMS.ElectronicWarfare.dll` | 程序集（net10.0） | `Source/DMS.ElectronicWarfare/`（输出至 `Assemblies/`） | 入口 `ElectronicWarfareMod`，Harmony id `LZZD.DMS.ElectronicWarfare` |
| `DMS_EW_BeaconDrone` | ThingDef（信标无人机物品） | `Defs/ThingDefs_Misc/EW_DroneBeacons.xml` | ParentName=原版 `ResourceBase`；腰带的充能弹药与制作材料；MarketValue 85 / Mass 0.8 / 耐久 60；配方 TableMachining / 手工 6 / 5000 ticks / `DMS_EW_Basis`；材料 Steel 10 / Chemfuel 5 / ComponentIndustrial 1 |
| `DMS_EW_Belt_*`（基础：FireControl/Jamming/OpticLock/PhotonicBlind/ServoLock；进阶：ElectroFear/Decoy；+抽象 `DMS_EW_BeltBase` ParentName=原版 `ApparelNoQualityBase`，无品质） | ThingDef（腰带） | `Defs/ThingDefs_Apparel/EW_DroneBelts.xml` | Belt 槽；3 充能（原版 `CompProperties_ApparelReloadable`：ammoDef=`DMS_EW_BeaconDrone`、ammoCountPerCharge 1、baseReloadTicks 60）；Mass 2.5 / MarketValue 850 / 耐久 100；45 格指定地点部署 `Verb_LaunchEWBeacon` + JobDef `DMS_EW_DeployDrone`；各用 `Belt_<款式>_Worn_{south,east,north}` 三向穿戴图；配方 TableMachining / 手工 8 / 15000 ticks；材料 Tungsteel 40 / ComponentStamped 2 / BeaconDrone 3 / ComponentSpacer 2——基础 5 条挂 `DMS_EW_Basis`，进阶 2 条（ElectroFear/Decoy）仅覆写前置为 `DMS_EW_AdvancedLances`，其余继承 BeltBase |
| `DMS_EW_Beacon_*`（7 型 + 抽象 `DMS_EW_BeaconBase`） | ThingDef（悬浮无人机） | 同上 | `ThingWithComps`；可选中、不可搬运、不挡路、耐久 100；2700 ticks 自毁；`CompEWDroneBeacon`：每 60 ticks 扫描、「转移位置」25 格 / 冷却 600 ticks；`drawerType RealtimeOnly` 画存续进度条。基础 5 型光环 12 格，贴图 `Beacon_{FireControl,Jammer,OpticTarget,PhotoBlind,ServoLock}.png` 同机身、以灯色区分；ElectroFear 为 7 格恐惧脉冲（`detonateOnArrival`，到达即引爆并自毁）；Decoy（thingClass `EWDecoyBeacon`）为 15 格嘲讽场、300 耐久、可承受远程与近战伤害（`allowRangedDamage`） |
| `DMS_EW_DroneInFlight` | ThingDef（发射动画瞬态实体） | 同上 | thingClass `EWDroneFlyer`；不可选 / 不可搬运 / 不阻挡；升空 60 ticks → 巡航 2 ticks/格 → 降落 15 ticks；贴图仅为加载占位 |
| `DMS_EW_H_*`（FireControl/Jamming/OpticLock/PhotonicBlind/ServoLock，5 型光环 Hediff） | HediffDef | `Defs/HediffDefs/EW_AuraEffects.xml` | `HediffWithComps`；数值=设计文档 §3.1；`HediffComp_EWAuraTracker`（radius 12、每 60 ticks 检查）负责离场自清理 |
| `DMS_EW_Lance_ServoFuser` / `DMS_EW_Lance_ProtocolOverrider` / `DMS_EW_Lance_OpticMarker`（+抽象 `DMS_EW_LanceBase` ParentName=原版 `ApparelNoQualityBase`） | ThingDef（一次性配件） | `Defs/ThingDefs_Apparel/EW_Lances.xml` | Belt 槽 / 用完销毁 / warmup 0.5 / `DMS_EW_AdvancedLances`；前两款 1 充能（无 ammoDef）、射程 1.49、`Verb_UseEWLance` + JobDef `DMS_EW_UseLance`、三向穿戴图——伺服熔断器 10000 ticks、材料 Tungsteel 15 / ComponentStamped 1 / ComponentIndustrial 2 / ComponentSpacer 1，协议覆写脉冲器 12000 ticks、材料 Tungsteel 15 / ComponentStamped 1 / ComponentSpacer 2；光学弱点标记枪 2 充能（`destroyOnEmpty`）、射程 50 + 视线 + 任意活体、11000 ticks / MarketValue 650、材料同伺服熔断器、`Verb_UseEWOpticMarker` + JobDef `DMS_EW_UseOpticMarker` + 瞄准/锁定双音效、穿戴图仅侧面（north/south `scale (0,0)`，只配 `_Worn_east`） |
| `DMS_EW_H_ServoFuse` / `DMS_EW_H_ProtocolOverride` / `DMS_EW_H_ElectroFear` / `DMS_EW_H_OpticWeaknessMark` | HediffDef | `Defs/HediffDefs/EW_LanceEffects.xml` | ServoFuse 单一累积型：初始 severity 0.3，10 级 minSeverity 阶梯把 Moving / Sight 由 0.91 压到 0.10（满级另压 Consciousness 0.10），重复注入 +0.5；ProtocolOverride statFactors 0.8/0.8 + 强制无差别狂暴（不剥离阵营），超重型 3600 ticks 后解除；ElectroFear 180 ticks Disappears + `HediffComp_EWElectroFear` 触发并维持恐惧精神状态（到期解除）；OpticWeaknessMark 3600 ticks，`IncomingDamageFactor` 加法偏移 +0.5，显示剩余时间 |
| `DMS_EW_Apparel_StealthCloak` | ThingDef（Shell 层斗篷） | `Defs/ThingDefs_Apparel/EW_StealthCloak.xml` | ParentName=原版 `ApparelBase`（有品质）；Torso / Shell；Mass 1 / MarketValue 950 / 耐久 80；`tickerType Normal`；`shellRenderedBehindHead` 让背面头发 / 头部盖在斗篷上（引擎默认把 Shell 层朝北抬到 88 层）；配方 FabricationBench / 手工 10 / 18000 ticks / `DMS_EW_GhostProject`；材料 Polyester 100 / Hyperweave 50 / ComponentStamped 2 / ComponentSpacer 2 |
| `DMS_EW_Apparel_MechSyncWristband` | ThingDef（Belt 层手环） | `Defs/ThingDefs_Apparel/EW_MechSyncWristband.xml` | ParentName=原版 `ApparelNoQualityBase`（无品质）；RightHand（原版中文「右手」，原版无右臂组）/ Belt 层（与 Waist 不重叠，可与无人机腰带同穿）；Mass 0.5 / MarketValue 600 / 耐久 100；`tickerType Normal`（必需：`CompSubRelay` 只在 `CompTick` 里把穿戴中标记为已激活）；`Fortified.CompProperties_SubRelay` relayRange 25——穿戴者周围 25 格内的机械体可接受征召指令，对所有御械师生效，不改变征召条件；配方 FabricationBench / 手工 8 / 12000 ticks / `DMS_EW_AdvancedLances`；材料 Plasteel 30 / ComponentSpacer 1；图标 `Textures/Things/Apparel/MechSyncWristband/MechSyncWristband.png`（2026-11-27 用户添加）；**设计上穿戴时不显示**——不设 `wornGraphicPath`，`ApparelGraphicRecordGetter.TryGetGraphicApparel` 对空路径返回 false、不创建绘制节点（原版 `Apparel_Pants` / `Apparel_ShieldBelt` 同款），无需穿戴图 |
| `DMS_EW_H_StealthCloaked` / `DMS_EW_H_StealthReconstitution` | HediffDef | `Defs/HediffDefs/EW_StealthCloaked.xml` | 前者核心 `HediffCompProperties_Invisibility`（visibleToPlayer）+ DisappearsOnDeath；后者 severity=重构进度，由 `HediffComp_EWReconstitution`（满格 600 ticks）推进并在 label 显示剩余时间 |
| `DMS_Mech_Ghost`（ThingDef + PawnKindDef） | 种族 | `Defs/ThingDefs_Race/EW_Ghost.xml` | ParentName=`BaseAutomatroidHumanRace` / `BaseAutomatroidKind`（DMS Core）；`Fortified.HumanlikeMech`；移速 6.5 / 健康 ×1.1 / 锐钝 0.2 / 带宽 2 / 固定技能 20 / 6 类工作；comps：`Fortified.CompProperties_MechApparel` + `CompProperties_EWIndependentAgent`（`canFormCaravan` / `canLaunchGravship` / `canPilotShuttle` 均为 true：可自行组建远行队、操作重力飞船驾驶台、作穿梭机驾驶员） + `CompProperties_EWTacticalSynergy` |
| `DMS_EW_Ability_Camouflage` / `DMS_EW_Ability_LongJump` | AbilityDef | `Defs/AbilityDefs/EW_GhostAbilities.xml` | 前者 `Verb_CastAbility` 自体 + `CompAbilityEffect_EWCamouflage` 施加 900 ticks 隐形（CD 10000）；后者 `Verb_CastAbilityJump` range 22 / charges 2 / CD 900 |
| `DMS_EW_H_ActiveCamouflage` / `DMS_EW_H_TacticalSynergy` | HediffDef | `Defs/HediffDefs/EW_GhostHediffs.xml` | 前者 Invisibility + Disappears 900 ticks；后者 6 阶段（阈值 (k-1)/6 = 穿戴 5/10/15/20/25/30 游戏日，征召累积 ×2）：射击 +2→+10、近战命中 +3→+10、骇入 +50%→+200%（Ideology）、移动 +10%→+50% 与意识 +1%→+50%（capMods 成对）、瞄准/远程冷却 ×0.9→×0.5、受击僵直 ×0.9→×0.3、承伤 -10%→-50%（Biotech）；极致档 BandwidthCost -1 |
| `DMS_Make_Ghost` | RecipeDef | `Defs/RecipeDefs/EW_GhostRecipes.xml` | ParentName=`DMS_SyntheticRecipe`（Synthetic），4 周期，`DMS_EW_GhostProject`；材料 Artifuscle 120 / Plasfiber 80 / Tungsteel 40 / ComponentStamped 4 / ComponentSpacer 4 / Neurocomputer 1 / AIPersonaCore 1 |
| `DMS_EW_DeployDrone` / `DMS_EW_UseLance` / `DMS_EW_UseOpticMarker` | JobDef | `Defs/JobDefs/EW_Jobs.xml` | 驱动类 `JobDriver_EWDeployDrone` / `JobDriver_EWUseLance` / `JobDriver_EWUseOpticMarker`（均继承 `JobDriver_CastVerbOnce`）；配件不走 AttackStatic（1.7 的它会忽略 verbToUse） |
| `DMS_EW_DroneTakeoff` / `DMS_EW_DroneCruise` / `DMS_EW_DroneDescent` / `DMS_EW_LanceImpact` / `DMS_EW_OpticMarkerAim` / `DMS_EW_OpticMarkerLock` | SoundDef | `Defs/SoundDefs/EW_Sounds.xml`、`Sounds/DMS_EW/` | 无人机三个阶段的播放音量均为素材音量的 70%；飞行前后各播放一次，巡航循环跟随 `EWDroneFlyer.DrawPos`，进入下降或离图时结束。两款贴身配件共用厚甲贯穿音，只在成功注入时于目标位置播放。标记枪带瞄准 / 锁定双音效，随施放流程播放。 |
| C#：`CompEWDroneBelt` / `Verb_LaunchEWBeacon` / `JobDriver_EWDeployDrone` / `CompEWDroneBeacon` / `EWDroneFlyer` | 类 | `Source/DMS.ElectronicWarfare/{Comps,Verbs,Jobs,Flight}/` | 目标筛选：机械体 → IFF（增益限友方 / 减益限敌对）→ BioSignal 扩有机体；同类光环不叠加（GetFirstHediffOfDef 判重）；`CompEWDroneBeacon` 以静态表 `ActiveByDef` 登记在场无人机，并吸收非近战且非爆炸的伤害 |
| C#：`CompEWLance` / `Verb_UseEWLance` / `JobDriver_EWUseLance` / `HediffComp_EWServoFuse` / `HediffComp_EWProtocolOverride` | 类 | `Source/DMS.ElectronicWarfare/{Comps,Verbs,Jobs,HediffComps}/` | 命中先眩晕 60 ticks 并清空作业队列；超重型判定 `pawn.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy`（原版字段，DMS 机兵同样使用） |
| C#（进阶配件块）：`EWDecoyBeacon` / `HediffComp_EWElectroFear` / `Verb_UseEWOpticMarker` / `JobDriver_EWUseOpticMarker` / `Patch_AttackTargetFinder_Decoy` / `Patch_ShotReport_OpticMarker` | 类 | `Source/DMS.ElectronicWarfare/{Comps,HediffComps,Verbs,Jobs,Patches}/` | 诱饵：Harmony 补丁 `AttackTargetFinder` 让 15 格内合格单位优先选中诱饵；惊惧：精神状态由 Hediff 精确启停（3 秒）；标记枪：远程锁定 + 施加 `OpticWeaknessMark`，`Patch_ShotReport` 配合命中计算 |
| `DMS_EW_ElectroFearPulse`（DamageDef 视觉爆炸，复用原版 EMP 特效与音效，不造成伤害）/ `DMS_EW_ElectroFear`（MentalStateDef 恐惧逃散）/ `EW_ElectroFearThinkTree`（补丁：恐惧期间替换思维树） | Def + 补丁 | `Defs/Misc/EW_ElectroFearDefs.xml`、`Patches/EW_ElectroFearThinkTree.xml` | 惊惧脉冲的表现与行为三件套；中文词条在 `DefInjected/MentalStateDef/`。思维树补丁共 6 个操作，均插入 `ThinkNode_ConditionalMentalState`（state=`DMS_EW_ElectroFear`）：原版 `Mechanoid` 树、共用子树 `MentalStateNonCritical`（类人 / 动物 / 虫群等经它覆盖，`PatchOperationAdd` 追加到 `thinkRoot/subNodes`）、原版 `Animal` 树，以及 DMS 自带的 `DMS_Mechanoid` / `DMS_HumanlikeMech` / `DMS_AMO`（各锚在自身 `BerserkMechanoid` 分支之后） |
| C#：`CompEWStealthCloak` / `HediffComp_EWReconstitution` / `Patch_Pawn_CloakAlertRadius` | 类 | `Source/DMS.ElectronicWarfare/{Comps,HediffComps,Patches}/` | 进度条模型：未征召无 Hediff；征召挂「光学重构」（severity=进度，600 ticks 满格后施加隐形）；敌人进警戒圈（默认 7 格，Ghost 按 defName 缩至 4 格），或做出 Goto / Wait / Wait_Combat 之外的 job、处于瞄准或忙碌姿态，即清零进度；脱下移除两个 Hediff；选中穿戴者时画蓝色警戒圈（Harmony postfix `Pawn.DrawExtraSelectionOverlays`，仅征召显示） |
| C#：`CompEWTacticalSynergy` / `CompEWIndependentAgent` / `Patch_IndependentAgentCanFormCaravan` / `Patch_IndependentAgentShuttlePilot` / `FloatMenuOptionProvider_EWIndependentAgentVehicle` / `CompAbilityEffect_EWCamouflage` | 类 | `Source/DMS.ElectronicWarfare/{Comps,Abilities,Patches,Menus}/` | 协同进度即 `DMS_EW_H_TacticalSynergy` 的 severity，递增除数 `ticksPerStage × stageCount`（6，修复旧版 ×4 与阈值不一致的实际 6.7 日/阶），脱下斗篷时以 `savedSeverity` 存在 comp 里随 pawn 存档（`PostExposeData`），征召累积 ×2；独立作战单元：玩家阵营的 Ghost 入队即置 `CompDeadManSwitch.woken`，脱离御械师指挥链；`canFormCaravan` 由 `Patch_IndependentAgentCanFormCaravan`（`Fortified.HumanlikeMech.CanCaravan` getter 的 postfix）生效，打开 Fortified 的 `ICaravanOwner.CanCaravan`；`canLaunchGravship` 由 `FloatMenuOptionProvider_EWIndependentAgentVehicle` 生效（把穿梭机的「进入穿梭机」与重力飞船驾驶台的「发射逆重飞船」这两个建筑自带的右键选项按 `canPilotShuttle` / `canLaunchGravship` 分别补给该单位，操作驾驶台前经 `EnsureIdeology()` 赋殖民地主流信仰，并记录实际给出的选项）；`canPilotShuttle` 另由 `Patch_IndependentAgentShuttlePilot`（`CompShuttle.HasPilot` getter 的 postfix）放行起飞 |
| C#：`Patch_FortifiedNoPocketDrones` / `DebugActions_EW` / `EWSoundDefOf` / `ElectronicWarfareMod` | 类 | `Source/DMS.ElectronicWarfare/Patches/`、`Source/DMS.ElectronicWarfare/*.cs` | 按 def 前缀滤除 Fortified 给悬浮无人机提供的「拿取到物品栏」等右键选项；DEV 动作「DMS-EW：生成 Ghost（玩家阵营·已觉醒）」；SoundDefOf 为音效静态引用 |
| `EW_ResurrectCompat` / `EW_OccultechCompat` | XML 补丁 | `Patches/` | 前者 `PatchOperationAdd` 把 `Corpse_DMS_Mech_Ghost` 加入 `DMS_ResurrectSynthetic` 的 fixedIngredientFilter；后者三个 `PatchOperationAdd` 把三项 Occultech 项目补入 `DMS_DataCache_Restricted` / `DMS_DataCache_Sealed` / `DMS_ArchiveCasket` 的硬编码 researchProjects |
| 本地化 | 文本 | `Languages/ChineseSimplified/DefInjected/{AbilityDef,HediffDef,JobDef,MentalStateDef,PawnKindDef,RecipeDef,ResearchProjectDef,ThingDef}/`、`Languages/{ChineseSimplified,English}/Keyed/DMS-EW.xml` | Def 英文打底、中文走 DefInjected；C# 用户可见字符串走 Keyed（7 个键） |
| 贴图 | 资源（79 张） | `Textures/` | `Things/Apparel/DroneBelt_EW/` 28（7 图标 + 21 穿戴）、`Things/Apparel/EW_Lance/` 10（3 图标 + 7 穿戴——标记枪仅 east）、`Things/Apparel/StealthCloak/` 19（`icon` + 5 体型三向 + 通用三向回退）、`Things/Apparel/MechSyncWristband/` 1（图标；手环按设计不显示在身上，不需要穿戴图）、`Things/Building/DroneBeacon/` 9（含未被 Def 引用的 `DroneCapsule.png`）、`Things/Synthroid/Ghost/` 8、`UI/Ability/` 4（`Use_EWLance.png` 未被引用） |
| 契约测试 | 代码 | `Tests/`（36 项：runtime 17 / texture 16 / sound 3） | `python3 -m unittest discover -s Tests`；对 XML 与源码文本做断言，不启动游戏 |
| 工坊物品标记 | 文件 | `About/PublishedFileId.txt` | 内容为工坊物品 ID 3845115353；随包分发，发布工具据此解析更新目标 |
| 工坊页面文案 | 文本 | `docs/steam/description.english.txt`、`docs/steam/description.schinese.json` | 英 / 简中双语描述（含必需模组、DLC、加载顺序），经 `publish.py plan --description-file` / `--locale schinese=` 写入；玩法数值改动后需同步 |

`DroneBeacon/Beacon_*.png` 的机壳取自本模组封面（`feffb68:About/Preview.png`）的青灯无人机。八张贴图沿用 256×256 透明画布和原有占幅：通用充能物品不亮灯，七种发射型保留各自的灯色；飞行实体仍复用目标型号的贴图。

七款腰带的三向穿戴图已补齐灯槽内的灯面，保留各款灯色、主灯形状和分段间隔。物品图标、透明轮廓、体型偏移和绘制层级不变。

### 已核实的 1.7 接口事实（编译器 / 原版 XML 双重验证）

- `Thing.GetComp<T>` 不存在，在 `ThingWithComps` 上；`Thing.Faction` 1.7 只读（阵营存 comp 字段 + Scribe_References）
- `ThingWithComps` 无 `AgeTicks`（信标自计龄 + Scribe）
- `CompProperties_ApparelReloadable` 字段：maxCharges / ammoDef / **ammoCountPerCharge** / baseReloadTicks / soundReload / chargeNoun（原版 XML 在用）；设了 ammoDef 就必须设 ammoCountPerCharge 或 ammoCountToRefill
- StatDef 均在原版 `Stats_Pawns_Combat.xml`：AimingDelayFactor / RangedCooldownFactor / ShootingAccuracyPawn / MeleeCooldownFactor
- `HediffComp.CompPostTick(ref float)`；`ThingComp.PostDeSpawn(Map, DestroyMode)`
- **机兵重量级是原版原生概念**：`Core/Defs/MechWeightClassDefs/MechWeightClassDefs.xml` 定义 Light / Medium / Heavy / **UltraHeavy** 四档；XML 节点在种族 ThingDef 的 race 段，C# 为 `Verse.RaceProperties.mechWeightClass`（**不在 PawnKindDef**），比较用 `Verse.MechWeightClassDefOf.UltraHeavy`；DMS 全系机兵沿用
- `Pawn.SetFaction(Faction)` 可写（与只读的 `Thing.Faction` 相对）；`MentalStateDefOf.Berserk` + `TryStartMentalState(def, forced: true)` 编译实证存在
- 精密装配台配方样板（`Apparel_Various.xml`）：unfinishedThingDef UnfinishedTechArmor + recipeUsers FabricationBench，effectWorking 省略走默认；机械加工台样板：原版 `Apparel_FlakVest`（UnfinishedTechArmor + TableMachining）、`Apparel_ShieldBelt`（UnfinishedBelt + TableMachining）
- 工作台速度：工作速度会乘以工作台的 `WorkTableWorkSpeedFactor`（`Toils_Recipe`），机械加工台与精密装配台均为默认 1.0
- 1.7 defName 改名：AI 人格核心由 `PersonaCore` 改为 **`AIPersonaCore`**（`Items_Exotic.xml`，`tradeability` 仅 Sellable，原版无配方）
- Item 不可搬运用 `alwaysHaulable=false` + `designateHaulable=false`；顶层 `haulable` 字段已不存在
- 虚拟游戏根：`.local/game-root/`（Version.txt + Data 符号链接 + Assembly-CSharp.dll），lookup.py 用它免 macOS 布局问题
- **精神状态子树的位置（2026-11-27 查 Core `ThinkTreeDefs/SubTrees_Misc.xml` 实证）**：原版 `PanicFlee`、`PanicFleeFire`、`Terror`、`TerrifyingHallucinations` 等都在 **`MentalStateNonCritical`**；`MentalStateCritical` 只有 Berserk / BerserkPermanent / BerserkTrance / SocialFighting / BerserkWarcall / BerserkShort。给类人 / 动物接精神状态应追加到 `MentalStateNonCritical` 的 `thinkRoot/subNodes`（Fortified 的 `FFF_FleeInPlace` 同款写法）
- **DMS 单位不使用原版 `Mechanoid` 思维树**：机兵与 FPV 无人机用 `DMS_Mechanoid`、合成人用 `DMS_HumanlikeMech`、AMO 用 `DMS_AMO`（`1.7/Defs/Misc/ThinkTree_{Mech,Lady,AMO}.xml`），各自只有 `PanicFlee` 与 `BerserkMechanoid` 分支，新精神状态需逐树插入
- `PatchOperationInsert` 是在命中节点的**前后插入同级节点**（`order` Append/Prepend）；要往 `subNodes` / `comps` 这类容器里追加子节点用 `PatchOperationAdd`。补丁 xpath 必须对当前真实 XML 求解核对（0ff4938 的思维树补丁因未核对，到首次进游戏才暴露命中 0 个节点）
- **机械体自行组建远行队走 Fortified 原生开关**（2026-11-27 反编译 `Fortified.dll` 与原版 1.7.5021 实证）：`Fortified.HumanlikeMech : Pawn, ICaravanOwner`，`public virtual bool CanCaravan => false`（`HumanlikeOverseerMech` / `OverseerMech` / `ArtificialOrganismHumanlike` 覆写为 true，各有独立 getter）。原版 `Pawn.IsColonist` 与 `CaravanUtility.IsOwner` 都排除非人类，集结 Lord 只给 `IsColonist` 派搬运职责；机械体本来就会出现在对话框里（`AllSendablePawns` 只看阵营与 `allowedOnCaravan`）。Fortified 的 `Patch_CaravanUtility_IsOwner` / `Patch_CheckForErrors`（物品可达性 lambda）/ `Patch_CaravanFormingUtility_AllItemsLoadedOntoCaravan` / `Patch_LordToil_PrepareCaravan_GatherItems` / `_GatherDownedPawns` / `Patch_IsUsableCarrier` / `Patch_CanExitMapAndJoinOrCreateCaravanNow` / `Patch_ExitMapAndJoinOrCreateCaravan` / `Patch_PawnGotoAction` / `Patch_FormCaravanComp_GetGizmos`（重编按钮）/ `Patch_SettleInExistingMapUtility_SettleCommand` 全部以 `ICaravanOwner.CanCaravan` 为条件，所以只需打开开关。FairyWing 领航员（3835396297）走的是另一条路：`FairyWing.Navigator` 给 `Pawn.IsColonist` 打全局前置补丁。三棵 DMS 思维树都有 `LordDuty` 子树；`CompDeadManSwitch` 只在地图上 tick，对非 outgoing 的单位无动作；机械体能耗组件没有远行队逻辑。坑：Fortified 的 `Patch_CheckForErrors` 靠编译器生成的闭包名 `<>c__DisplayClass95_0` 定位，1.7.5021 里存在，游戏更新改名会静默失效；不要靠改 `thingClass` 实现（存档按保存时的类名还原）
- **原版的「驾驶」只有两处（2026-11-27 反编译 1.7.5021 实证）**：① 重力飞船驾驶台 `CompPilotConsole.CompFloatMenuOptions` 右键「发射逆重飞船」→ 任务 `PilotConsole` 走到驾驶台后用 `pawn.Ideo.GetPrecept(GravshipLaunch)` 打开起航仪式；资格 = `IsColonistPlayerControlled`（Fortified 对 `IHumanlikeMech` 且受控的机械体放行）+ 未倒地 + 能行动 + 智识技能未禁用；仪式代码对机械体无额外限制，但要求操作者有信仰（存档里幽灵 `ideo` 为空）。② 穿梭机 `CompShuttle.HasPilot` 要求 `IsFreeColonist`（人类）且 `PilotingAbility`（中文「驾驶能力」）未禁用并 > 10%；登机本身不受限（`IsAllowed` 对玩家穿梭机直接放行）。「驾驶能力」只被穿梭机用到，重力飞船不看它。
- **建筑自带的右键选项默认对所有机械体隐藏**：`FloatMenuOptionProvider.MechanoidCanDo` 默认 false，`SelectedPawnValid` 据此拒绝机械体；转发建筑选项的 `FloatMenuOptionProvider_FromThing` 未覆写。Fortified 只给自己的 5 个提供器开了 `MechanoidCanDo`，没有打开通用那一个。提供器是普通类，由 `FloatMenuMakerMap` 用 `AllSubclassesNonAbstract()` + `Activator.CreateInstance` 自动实例化，新写子类无需注册；调用顺序为 `ValidSelectedPawns.Any()` → `Applies` → 对每个被点击物 `TargetThingValid` → `GetOptionsFor(Thing)`。

### CLI 决定数值（腰带块）

- 腰带 MarketValue 850 / Mass 2.5 / MaxHitPoints 100 / EquipDelay 1（设计未指定，参照原版腰带量级）
- Verb：基础瞄准 0.5 秒、未设 hotKey（避免与原版烟雾腰带 Misc4 冲突）、仅手动施放；自定义 Job 以施法者为 TargetA、实际瞄准与部署位置为 TargetB。
- 无人机 `drawSize` 为 `(0.975, 0.975)`，地图绘制宽高均为原来的 75%；腰带图标仍为 1.1。无人机沿用 Item 高度，100 耐久、不挡路且不可搬运。选点预览和选中时都从无人机组件读取半径；组件吸收非近战且非爆炸的伤害。

### 实机验证状态（截至 2026-11-27）

- 斗篷进度条模型：2026-11-22 用户实测生效；「自动开火破隐」的 Stance 判定是当日后续补丁，补丁后的实机结论未见记录。
- 悬浮无人机被 Fortified 右键菜单拿走的旁路：已由 `Patch_FortifiedNoPocketDrones` 修复（2026-11-22 提交 `fd4a834`）。
- 0ff4938 新增的电子惊惧 / 诱饵腰带与光学弱点标记枪：2026-11-27 首次加载暴露思维树补丁报错（见下），其余行为仍待复核。
- 2026-11-27 新增的机械指挥同步手环：首次进游戏加载（1.7.5021 rev1365）def 无 XML 字段 / 交叉引用报错；用户 2026-11-27 反馈已复核（具体项未记录）。
- 2026-11-27 同次加载暴露 0ff4938 的思维树补丁报错：`EW_ElectroFearThinkTree.xml` 第二个操作把 `PanicFlee` 锚在 `MentalStateCritical`，但原版的 `PanicFlee` 在 `MentalStateNonCritical`，xpath 命中 0 个节点而失败。同批另外两个操作正常。已改为追加到 `MentalStateNonCritical` 根列表，并补上 DMS 自带三棵思维树的恐惧分支（此前 DMS 机兵 / 合成人 / AMO 没有分支，惊惧对它们不生效）。静态验证：六条 xpath 用 lxml 对当前原版 / DMS 的 XML 求解各命中 1 个节点；用户 2026-11-27 反馈已复核（具体项未记录）。
- 2026-11-27 幽灵自行组建远行队（`Patch_IndependentAgentCanFormCaravan`）：DLL 已重新编译（0 警告 0 错误），反编译核对补丁目标为 `Fortified.HumanlikeMech` 的 `CanCaravan` getter；**尚未进游戏复核**，且改了 DLL 必须完全退出游戏再启动。待验：① 启动日志无 Harmony 报错；② 家园地图「组建远行队」对话框能放入幽灵并通过校验，货物由幽灵搬到集合点，离图成队；③ 征召幽灵走到地图边缘直接生成或加入远行队；④ 在野外地图可「重编远行队」与「定居」。已知不包含：交易谈判、牵绳动物、统御随行机械体；出图点的可达性只按殖民者计算（幽灵走不到时靠强制出发兜底）。20:27 重启后的会话日志：本模组正常加载、全程 0 报错，补丁无启动异常；组队流程本身是否成功未见记录。
- 2026-11-27 幽灵驾驶（`FloatMenuOptionProvider_EWIndependentAgentVehicle` + `Patch_IndependentAgentShuttlePilot`）：DLL 已重新编译（0 警告 0 错误），反编译核对提供器与补丁目标（`RimWorld.CompShuttle` 的 `HasPilot` getter）；**尚未进游戏复核**，改了 DLL 必须完全退出游戏再启动。经过：第一版提供器只转发驾驶台的选项，用户 22:28 实测「右键无法进入穿梭机或驾驶逆重飞船」——日志显示该会话 83 秒、0 报错、提供器未被调用（无 `assigned colony ideology`），且存档里没有驾驶台 / 穿梭机 / 引擎，应为 DEV 生成；查实「进入穿梭机」同样是穿梭机建筑自带的右键选项（`CompShuttle.CompFloatMenuOptions`），第一版漏了，已并入同一提供器。驾驶台那一路按代码应生效但未能复现，提供器现会记录它实际给出的选项（`gravship pilot console offered "…"`）。待验：① 选中幽灵右键穿梭机出现「进入穿梭机」，登机后可以起飞；② 选中幽灵右键重力飞船**驾驶台**（不是引擎）出现「发射逆重飞船」，走到驾驶台后正常打开起航仪式并能发射（幽灵首次操作时会被赋殖民地主流信仰）；孤立生成、未连引擎的驾驶台给出的是「无法领航: 没有引擎」，与殖民者一致。未改动：原版对驾驶员「驾驶能力 > 10%」的要求；其他建筑的右键选项对幽灵仍然隐藏。
- 待决事项（用户尚未决定）：被机械师「控制机械体」后幽灵同时处于受监管与 woken 两种状态——Fortified 每 12000 tick 清一次 woken，`CompEWIndependentAgent` 在被选中时又设回去。两种改法：不可被接管（`CanControlMech` 后置补丁 + 解除已有监管关系），或允许接管但组件只在无监管者时置位。
- 同次加载的其余非报错项：`EWDroneFlyer probably needs a StaticConstructorOnStartup`（警告；按源码 `flyingShader` 没有静态初始化、首次使用时才赋值，应为引擎启发式误报）与 `Translation data for language Simplified Chinese has 187 errors`（全局汇总，日志未列出条目，本模组占比未知）。
- 光环对 DMS 合成人（`Fortified.HumanlikeMech`）的作用面：未见实机结论。
- 检查点 2026-11-21 至 11-24 各条标注「待重启后核对」的穿戴图、音效与斗篷背面，是否已完成未见记录。

## 数值取舍记录

- 研究点数：基础战术无人机 baseCost 1500；进阶电子战配件 4000（与原版「精密装配」同价，作为其后续节点）；协同式识别与生物信号识别各 knowledgeCost 1000；「幽灵」特勤计划 750。参照 DMS 同级：`DMS_Material` 1000、`DMS_Hypothesis` 3000。
- techLevel 全部 Spacer：内容用到高级零部件与 DMS 后期科技（`DMS_Hypothesis` 同为 Spacer）。
- researchView 坐标：基础战术无人机 (4.00, 6.50) 与进阶电子战配件 (5.00, 6.50)，避开 DMS 本体在 `DMS_Tab` 占用的行（Y 1.2~5.7）；两项封存科技 (3.00, 3.00) 与 (3.00, 4.00) 填补 DMS 现有 `DMS_Sealed` 项目之间的空位；「幽灵」特勤计划 (1.00, 1.00) 与 `DMS_Restricted` 现有项目同屏。
- 工作量参照：原版护盾腰带 14000（机械加工台）、烟罐背包 3600；DMS 冲压零件 10000 / 个（机械冲压机，台速 ×2）。

## 上游引用（2026-11-25 核对）

| 引用 | 提供方 | 位置 / 说明 |
| --- | --- | --- |
| `DMS_Tab`、`DMS_MechBasis`（机甲齿轮）、`DMS_Hybrid`（生物机械工程） | DMS 本体（3819799478，`Aoba.DeadManSwitch.Core`） | `1.7/Defs/Research/ResearchProject.xml` |
| `DMS_ExpeditionalKnowledge`（Occultech / 封存科技分页）、`DMS_Sealed`、`DMS_Restricted` | DMS 本体 + Fortified 框架 | `1.7/Defs/Research/DMS_OccultechResearchTab.xml`；制裁参数挂在类别的 ModExtension 上 |
| `DMS_DataCache_Restricted` / `DMS_DataCache_Sealed` / `DMS_ArchiveCasket` | DMS 本体 | 仅被 `Patches/EW_OccultechCompat.xml` 以 xpath 引用；三者的 researchProjects 是 XML 硬编码清单，新项目不补入就只能靠石碑 |
| `Tungsteel`、`Plasfiber`、`Polyester`、`ComponentStamped`、`Artifuscle`、`Neurocomputer` | DMS 本体 | `1.7/Defs/Things_Item/DMS_Manufactured.xml` |
| `BaseAutomatroidHumanRace`、`BaseAutomatroidKind`、`DMS_Synthroid`（body）、`DMS_HumanlikeMech`（thinkTree） | DMS 本体 | 前三个在 `1.7/Defs/Things_Race/`（`Races_Automatroid_Base.xml`、`BodyPartsDef_Synthroid.xml`）；思维树在 `1.7/Defs/Misc/ThinkTree_Lady.xml` |
| `DMS_SyntheticRecipe`、`DMS_ResurrectSynthetic`、`DMS_MechGestatorSynthetic` | DMS: Synthetic（3374615241，`Aoba.DeadManSwitch.Synthetic`） | `1.6/Defs/`；Synthetic 无 1.7 目录，1.7 经 LoadFolders 沿用 1.6 内容 |
| `Fortified.HumanlikeMech`、`Fortified.CompProperties_MechApparel`、`Fortified.HumanlikeMechExtension`、`Fortified.MechWeaponExtension`、`Fortified.TurretMannableExtension` | Fortified 框架（3498575851，`AOBA.Framework`） | `1.7/Assemblies/Fortified.dll`；工程经 `FortifiedDir` 属性引用 |
| `Fortified.CompProperties_SubRelay`（`CompSubRelay`） | Fortified 框架（3498575851，`AOBA.Framework`） | 纯 XML 组件，工程无 C# 引用；机械指挥同步手环的中继来源，经其 Harmony 补丁 `Patch_InMechanitorCommandRange` 生效 |
| `Steel`、`Chemfuel`、`ComponentIndustrial`、`ComponentSpacer`、`Plasteel`、`Hyperweave`、`AIPersonaCore`、`MicroelectronicsBasics`、`ApparelNoQualityBase`、`ApparelBase`、`ResourceBase`、`TableMachining`、`FabricationBench`、`UnfinishedTechArmor`、`ApparelUtility`、`Belt`（ApparelLayerDef）、`RightHand`（BodyPartGroupDef） | 原版 Core 1.7 | — |

注释里提到但并不依赖的上游 Def（仅作模板）：`DMS_Mech_Lady`、`DMS_Make_Lady`、`DMS_LongJump`、`DMS_Mothball`。Ghost 不使用 `DMS_WeaponInprint`。

### Ghost：头部贴图

Ghost 的四向头部均使用本模组的 `Textures/Things/Synthroid/Ghost/head_*.png`，不读取第三方脸部贴图。西向专用贴图保留两枚发卡，东向不显示发卡。`head_west.png` 按东向像素坐标存放：Fortified 的头部网格会在绘制西向时翻转贴图，所以文件中脸朝右、游戏中朝左。
