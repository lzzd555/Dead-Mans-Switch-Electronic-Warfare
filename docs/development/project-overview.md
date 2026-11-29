# 项目概览 — Dead Man's Switch: Electronic Warfare

| 项 | 值 |
| --- | --- |
| 复核 | 2026-11-26 对齐现状：游戏 1.7.5014 rev1195，契约测试 32 项全绿；配方 / 工作台 / 科技线 / 进阶配件新内容待游戏内复核 |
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
