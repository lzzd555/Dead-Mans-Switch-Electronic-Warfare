# 项目概览 — Dead Man's Switch: Electronic Warfare

| 项 | 值 |
| --- | --- |
| 复核 | 2026-11-19 rimworld-setup 重跑:游戏已更新，工具链与依赖复验，旧本地查询索引需重建 |
| 位置 | `/Users/lzzd/project/Dead-Mans-Switch-Electronic-Warfare/`（2026-11-16 由 `...Electroic-Warfare` 更名，修正笔误） |
| 远端仓库 | https://github.com/lzzd555/Dead-Mans-Switch-Electronic-Warfare （私有,main,2026-11-16 初始提交 c1d1845） |
| 身份 | RimWorld mod(新工程,2026-11-12 由 rimworld-setup 初始化记录) |
| 目标版本 | **仅 1.7**,画像 `rimworld-1.7.4977-rev1248`(1.7.4977 rev1248,net10.0 / WaylithCLR,程序集在游戏根目录) |
| 制作模式 | XML + C# |
| 默认上游依赖 | Harmony(brrainz.harmony 3.0.0.0,画像快照;项目可另行选择 provider) |
| 开发阶段 | **内容全量落地**(6 块全部完成,2026-11-16;待运行时验证,见 [checkpoint.md](checkpoint.md) 与 [content-index.md](content-index.md)) |

## 环境事实(2026-11-19 验证)

- 本机 Steam RimWorld:游戏目录 `/Users/lzzd/Library/Application Support/Steam/steamapps/common/RimWorld`,分支 `unstable`(用户保留)。**2026-11-12 已更新到 1.7。**
- **实际安装构建:1.7.5013 rev802**(Version.txt),与画像 `rimworld-1.7.4977-rev1248` 同属 1.7 大版本但更新——涉及精确签名或新 API 时只以当前程序集为准。
- **1.7 macOS 布局已确认**:程序集在 `RimWorld.app/Contents/MacOS/`(等价 Windows 游戏根):
  - `Assembly-CSharp.dll` sha256 `6dad9299955ff5196c59f02da05f8928dd3bb3266d4320e34f9d0a6f7fdc9715`
  - `UnityStubs.dll` sha256 `2058743a42678b8a5646ba7798561e89dbc1ff96b7fb231857062bb2526b6db1`
  - `RimWorld.runtimeconfig.json`:tfm net10.0,`Microsoft.NETCore.App 10.0.15-waylithclr.dev`(画像记录 10.0.10,更新);游戏自带运行时(根目录有 ThirdPartyNoticesDotNetRuntime.txt)
- **Harmony 引用可用**:创意工坊 2009463077(brrainz.harmony,支持至 1.7),`1.7/Assemblies/0Harmony.dll` sha256 `7252fbe77bc96fcfb5e6aa446a4957f4547de312d889046fe3ec7d15f7f0fcf5`。
- Biotech、Ideology、Anomaly、Odyssey、Royalty 的已安装 Data 目录齐备。DMS Core `3819799478`、Synthetic `3374615241`、Fortified Features Framework `3498575851` 已安装。
- Python 3.14.7(Homebrew)✓。
- pwsh 未安装(当前无 `tools/preflight.ps1`,不需要);.NET SDK 已装 **10.0.404**(`dotnet@10` formula)。工程干净副本执行 `dotnet build -c Release`：0 错误、1 个 `Harmony.PatchAll()` 弃用警告。
- `About/About.xml` 与 `Defs/` 共 14 个 XML 文件解析通过。
- 无 RimSage/RimSearcher/DecompilerServer 接入；本次当前客户端未提供对应能力，也未改全局 MCP。

## 缺口与未验证项

1. 运行时验证(游戏实际加载本 mod、Harmony 补丁生效)未开始——属制作阶段。
2. `.local/lookup/decl-*.sqlite` 清单仍为 `1.7.5005 rev1082`、旧程序集哈希 `82387f…`;当前程序集已变为 `6dad92…`,精确 API 查询前必须重建索引。旧索引只可作为失配的历史线索。
3. `.local/lookup/defs-v1-*.sqlite3` 实查可打开，但其中仅有 `installed game data`,没有项目或工坊 mod 数据；不得视作完整运行时 Def 集。
4. RimSage 在线/RimSearcher/DecompilerServer 未接入(可选,按需)。
