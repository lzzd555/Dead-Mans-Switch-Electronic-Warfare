# 项目概览 — Dead Man's Switch: Electronic Warfare

2026-12-26 · [v1.2.0 幽灵行动本地初版](checkpoint.md)。新增世界据点、幽灵叙述者、守卫 AI 和认知干涉装备。项目仍限 RimWorld 1.7，构建还需引用现有硬前置 DMS 本体的 `DMS.dll`，默认从 Fortified 工坊目录定位，也可设置 `-p:DMSDir=…`。保留下面的历史环境记录。

| 项 | 值 |
| --- | --- |
| 复核 | 2026-12-03（macOS 工作站）：游戏已自动更新到 1.7.5028.48；删三个只转发原版选项的右键提供器（总闸放行后的双份冗余），并发现 / 纠正了 cd92f2a 里陈旧的有状态 DLL（第五轮无状态化的 `Root.Current` 编译错误被漏看——修复后重建 0 警 0 错）；随后用户复验「幽灵仍无法任职」——根因是暂停期间基建队列冻结（信仰 / timetable 迟迟不建，另有警报 NRE），改为 Update 每帧排空并补 Assign 无心情守卫；契约测试 70 项全绿（7 变异全杀）；VerifyPatches 35 类 failed=0；「弃子」开局六轮修复 + 菜单去重 + 任职修复**均未再实机**。上一次：2026-12-02（macOS）游戏 1.7.5026 rev1164、契约测试 67 项全绿、剧本落地未实机；再上一次 Windows 工作站复核：2026-11-26 对齐现状 |
| 位置 | `/Users/lzzd/project/Dead-Mans-Switch-Electronic-Warfare/`（2026-11-16 由 `...Electroic-Warfare` 更名，修正笔误） |
| 远端仓库 | https://github.com/lzzd555/Dead-Mans-Switch-Electronic-Warfare （私有,main,2026-11-16 初始提交 c1d1845） |
| 身份 | RimWorld mod(新工程,2026-11-12 由 rimworld-setup 初始化记录) |
| 目标版本 | **仅 1.7**(画像 `rimworld-1.7.4977-rev1248`,net10.0 / WaylithCLR,程序集在游戏根目录) |
| 制作模式 | XML + C# |
| packageId | `LZZD.DMS.ElectronicWarfare` |
| 声明依赖 | Harmony(`brrainz.harmony`)、Biotech DLC、DMS 本体(`Aoba.DeadManSwitch.Core`)、DMS Synthetic(`Aoba.DeadManSwitch.Synthetic`)；`loadAfter` 另列 Fortified(`AOBA.Framework`) |
| 开发阶段 | **内容全量落地**(6 块,2026-11-16)。2026-11-21 起以符号链接安装做实机迭代；2026-11-24 私密上传创意工坊(物品 3845115353)；2026-11-25 调整配方 / 制作台 / 科技线并新增进阶配件内容(电子惊惧 / 诱饵腰带、光学弱点标记枪,`0ff4938`)；2026-11-26 重新打包更新工坊。见 [checkpoint.md](checkpoint.md) 与 [content-index.md](content-index.md) |

## 环境事实(2026-11-25 验证)

- **2026-11-29 起本任务在 Windows 工作站执行**（工作区 `D:\rimworld_mods_station\Dead-Mans-Switch-Electronic-Warfare`）：Steam RimWorld 在 `D:/Steam/steamapps/common/RimWorld`（Version.txt 1.7.5021 rev1365），工坊内容在 `D:/Steam/steamapps/workshop/content/294100`（Harmony 2009463077、Fortified 3498575851 的 1.7 程序集齐备）；dotnet SDK 10.0.402 可用。csproj 的 GameDir/HarmonyDir/FortifiedDir 默认值仍是下方 macOS 路径，Windows 构建用属性覆盖：`dotnet build -c Release "-p:GameDir=D:/Steam/steamapps/common/RimWorld" "-p:HarmonyDir=D:/Steam/steamapps/workshop/content/294100/2009463077/1.7/Assemblies" "-p:FortifiedDir=D:/Steam/steamapps/workshop/content/294100/3498575851/1.7/Assemblies"`（2026-11-29 实测 0 警 0 错）。以下 macOS 记录为另一台机器的历史环境，程序集哈希等证据仍以它为准。
- **补丁目标静态验证（2026-12-01 起，改 DLL 后必跑）**：`Tools/VerifyPatches` 在游戏外对真实 `Assembly-CSharp` 逐个跑本模组全部 `[HarmonyPatch]` 类。它做两件事：① 目标解析/补丁应用是否成功（失败=游戏内的 `Undefined target method`）；② **对每个 Transpiler 先在目标「当前」IL 上实际跑一遍，数输出里本模组的替换调用**——只看有没有抛异常是不够的，锚点落空时 Transpiler 原样返回、Harmony 不报错、功能静默失效（2026-12-01 两次实机都是这类）。构建并运行：`dotnet build -c Release Tools/VerifyPatches/VerifyPatches.csproj` 然后 `Tools/VerifyPatches/bin/VerifyPatches.exe "<游戏目录>" "<Harmony 的 1.7 Assemblies 目录>" "<仓库的 Assemblies 目录>"`；期望末行 `failed=0`（软依赖补丁显示 `SKIP` 属正常）。**可选第四个参数**：另一模组的 DLL 路径——先完整打上它的补丁再打本模组，复现「它先加载」的共存场景：`... "D:/Steam/steamapps/workshop/content/294100/3811415429/1.6/Assemblies/MAP-MechanoidMechanitor.dll"`（MAP 在本工具环境里大量类因缺 `UnityEngine.CoreModule` 加载失败，属环境限制；与本模组抢同一方法的几个补丁类能打上，足以验证让位逻辑）。2026-12-01 基线：干净路径 31 个补丁类，applied=29、soft-skipped=2、failed=0；同样可把 Fortified 作为第四参数（`.../3498575851/1.7/Assemblies/Fortified.dll`）复现「它先加载」，用于核对页签等与它抢同一方法的补丁。它不替代实机验证。**已知坑**：评估必须在 `Patch()` 之前（之后 `GetOriginalInstructions` 不稳定）；特性未写参数类型时 `AccessTools.Method` 要传 null 而非空数组。**macOS 上运行（2026-12-02 实测）**：工具 csproj 的三个目录默认值是 Windows 路径，构建时用属性覆盖——`W="$HOME/Library/Application Support/Steam/steamapps/workshop/content/294100"; dotnet build -c Release Tools/VerifyPatches/VerifyPatches.csproj "-p:GameDir=$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS" "-p:HarmonyDir=$W/2009463077/1.7/Assemblies" "-p:FortifiedDir=$W/3498575851/1.7/Assemblies"`，产物是 `Tools/VerifyPatches/bin/VerifyPatches.dll`（没有 .exe），用 `dotnet Tools/VerifyPatches/bin/VerifyPatches.dll "<游戏目录>" "<Harmony 目录>" "<仓库 Assemblies>"` 运行。2026-12-02 基线（macOS 干净路径，1.7.5026）：**34 个补丁类，applied=32、soft-skipped=2、failed=0**（较 12-01 新增 `Patch_EWCarriedNodeInvisible` / `Patch_EWCarriedPosture` / `Patch_TransporterGhostLoader`）。
- **游戏日志位置（Windows）**：`C:/Users/Administrator/AppData/LocalLow/Ludeon Studios/RimWorld by Ludeon Studios/Logs/Player.log`（不是用户数据根目录；上一会话为同目录 `Player-prev.log`）。本机日志配置给每条 INFO 也附调用栈，排查异常时看 `ERROR` 行而不是堆栈行本身。
- **已核实的 Harmony 3 行为（2026-12-01，反编译 0Harmony + 工具内最小实验）**：
  - **Postfix 执行顺序**：按 `priority` **降序**、相同时按全局 `index` **升序**（`PatchInfoSerialization.PriorityComparer`）。同优先级（默认 400）时**后打补丁的后执行**，对 `ref __result` 来说后者覆盖前者。要让本模组的 Postfix 盖过另一模组对同一方法的 Postfix，必须显式 `[HarmonyPriority(Priority.Last)]`（=0，降序排到链尾），不能依赖 `loadAfter`。可标在类或方法上（`AttributeTargets.Class|Struct|Method`）。
  - **Finalizer 可作退出钩子**：挂了 `[HarmonyFinalizer]` 的方法在**正常返回**时也执行一次 finalizer（异常路径再执行一次且不吞异常），故 `Prefix(+1)/Finalizer(-1)` 的计数标记在异常时也不会卡死。
  - **不要在同一个补丁类上堆叠多个 `[HarmonyPatch]`**：Harmony 3 只取其中一个目标，另一个被**静默丢弃**（`Patch()` 的返回里看不到、无报错）。多目标必须用 `TargetMethods()` 显式列出。
  - **Transpiler 不串联**：多个模组对同一方法的 Transpiler 各自在原始 IL 上运行后合并（与"后打的看到前一个已改写的 IL"的直觉相反；VerifyPatches 的 MAP 先加载路径实测双方各自仍能替换）。
  - **`AccessTools.Method` 的参数类型数组**：特性里没写参数类型时要传 `null`，传空数组等于"精确匹配 0 个参数"，有参方法（如 `OpinionOf(Pawn)`）会解析不到。

- 本机 Steam RimWorld:游戏目录 `/Users/lzzd/Library/Application Support/Steam/steamapps/common/RimWorld`,分支 `unstable`(用户保留)。**2026-11-12 已更新到 1.7。**
- **实际安装构建:1.7.5014 rev1195**(Version.txt),与画像 `rimworld-1.7.4977-rev1248` 同属 1.7 大版本但更新——涉及精确签名或新 API 时只以当前程序集为准。
- **1.7 macOS 布局**:程序集在 `RimWorld.app/Contents/MacOS/`(等价 Windows 游戏根):
  - `Assembly-CSharp.dll` sha256 `aed36980a0a6a0469432d2cd062e0917102b0019d07afc832b2c959c362273bb`
  - `UnityStubs.dll` sha256 `c41dd32121542064cc73a56316eb0e6fd34958082a08e333db28ee9bf6d3b7f2`
  - `RimWorld.runtimeconfig.json`:tfm net10.0,`Microsoft.NETCore.App 10.0.15-waylithclr.dev`(画像记录 10.0.10,更新);游戏自带运行时(根目录有 ThirdPartyNoticesDotNetRuntime.txt)
- **Harmony 引用可用**:创意工坊 2009463077(brrainz.harmony,支持至 1.7),`1.7/Assemblies/0Harmony.dll` sha256 `7252fbe77bc96fcfb5e6aa446a4957f4547de312d889046fe3ec7d15f7f0fcf5`。
- Biotech、Ideology、Anomaly、Odyssey、Royalty 的已安装 Data 目录齐备。DMS Core `3819799478`、Synthetic `3374615241`、Fortified Features Framework `3498575851` 已安装。本模组经 `Mods/DMS.ElectronicWarfare` 符号链接指向本仓库,改 XML 或重编 DLL 后重启游戏即生效。
- Python 3.14.7(Homebrew)✓。
- pwsh 未安装(当前无 `tools/preflight.ps1`,不需要);.NET SDK 已装 **10.0.404**(`dotnet@10` formula)。构建命令 `cd Source/DMS.ElectronicWarfare && dotnet build -c Release`,输出直达 `Assemblies/`;2026-11-19 的记录为 0 错误、1 个 `Harmony.PatchAll()` 弃用警告,其后多次重建,最近一次随 `cc7b7c2` 提交(2026-11-25)。2026-11-25 的改动只涉及 XML 与测试,未重新构建。
- `About/`、`Defs/`、`Patches/` 共 19 个 XML 文件解析通过。`python3 -m unittest discover -s Tests` 32 项通过(runtime 13 / texture 16 / sound 3)。
- 无 RimSage/RimSearcher/DecompilerServer 接入;未改全局 MCP。反编译用 ilspycmd,持久缓存在 `.local/source-cache/1.7/<指纹>/source`。

## 缺口与未验证项

1. 2026-11-25 以来的配方 / 工作台 / 科技线改动与新增进阶配件内容(电子惊惧 / 诱饵腰带、光学弱点标记枪)尚未进游戏复核。
2. `.local/lookup/` 索引生成于 2026-11-16,清单仍指向 `1.7.5005 rev1082` 与旧程序集哈希,与当前程序集不匹配;精确 API 查询前必须重建。`.local/source-cache` 的反编译缓存在游戏更新后同样需要核对指纹。
3. `.local/lookup/defs-v1-*.sqlite3` 可打开,但其中仅有 `installed game data`,没有项目或工坊 mod 数据;不得视作完整运行时 Def 集。
4. 工坊「depends on」未能经接口写入(2026-11-24 试过三次),待在网页手动添加 Required Items。
5. RimSage 在线/RimSearcher/DecompilerServer 未接入(可选,按需)。
6. **2026-12-02 的「弃子」开局剧本、幽灵「救援」技能、封存舱与三个新补丁尚未完整实机**：首轮实机（20:31 会话）确认加载 / 地图生成 / 伤势全部正常，但「开局即非家园」的改挂方案被原版击穿（`GameComponent_Anomaly.StartedNewGame` 解引用 `Find.AnyPlayerHomeMap` 空引用；`HistoryAutoRecorder.Tick` 在无家园时对开局空 `records` 取 `Last()`，每 tick 报错，单会话 3476 个），已改为开局保持玩家定居点、全员离开时 `settlement.Destroy()`；修复版待复测，步骤见 checkpoint「下一动作」第 12 项（**旧存档含坏状态，复测须开新局**）。其余风险：幽灵「进入穿梭机」的现有提供器从未实机复核；未征召幽灵跑「装运输舱」「加注燃料」需实测；被携带的有意识单位无实机先例。
7. 剧本摆放坐标（穿梭机 / 封存舱 / 站位 / 物资 / 尸体）来自对 DMS 前进基地布局的静态解析，首次进游戏后须按日志 `left behind: …` 微调 `Defs/MapGeneration/EW_MapGeneration.xml`。
8. 「救援」技能图标暂借原版 `UI/Commands/DropCarriedPawn`；`Ghost_Lockpick.png` 仍是占位图（见内容索引），两张都待作者替换。
