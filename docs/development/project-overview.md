# 项目概览 — Dead Man's Switch: Electronic Warfare

| 项 | 值 |
| --- | --- |
| 复核 | 2026-11-16 rimworld-setup 重跑:下列哈希/版本/工具链全部复验一致,无变化 |
| 位置 | `/Users/lzzd/project/Dead-Mans-Switch-Electronic-Warfare/`（2026-11-16 由 `...Electroic-Warfare` 更名，修正笔误） |
| 远端仓库 | https://github.com/lzzd555/Dead-Mans-Switch-Electronic-Warfare （私有,main,2026-11-16 初始提交 c1d1845） |
| 身份 | RimWorld mod(新工程,2026-11-12 由 rimworld-setup 初始化记录) |
| 目标版本 | **仅 1.7**,画像 `rimworld-1.7.4977-rev1248`(1.7.4977 rev1248,net10.0 / WaylithCLR,程序集在游戏根目录) |
| 制作模式 | XML + C# |
| 默认上游依赖 | Harmony(brrainz.harmony 3.0.0.0,画像快照;项目可另行选择 provider) |
| 开发阶段 | **内容全量落地**(6 块全部完成,2026-11-16;待运行时验证,见 [checkpoint.md](checkpoint.md) 与 [content-index.md](content-index.md)) |

## 环境事实(2026-11-12 验证)

- 本机 Steam RimWorld:游戏目录 `/Users/lzzd/Library/Application Support/Steam/steamapps/common/RimWorld`,分支 `unstable`(用户保留)。**2026-11-12 已更新到 1.7。**
- **实际安装构建:1.7.5005 rev1082**(Version.txt),与画像 `rimworld-1.7.4977-rev1248` 同属 1.7 大版本但更新——画像仍可用于契约查询,精确身份以本节哈希为准。
- **1.7 macOS 布局已确认**:程序集在 `RimWorld.app/Contents/MacOS/`(等价 Windows 游戏根):
  - `Assembly-CSharp.dll` sha256 `82387f78262461e53bb06a67c3945912b876d1fdb07235122bbb6e59d073f125`(画像快照为 `3d4f1ddf…e2da9`,drift=更新构建)
  - `UnityStubs.dll` sha256 `4c663d0849b63d171bc44b4597182a81c155cc21fd0a906e091108a1c2f8e573`
  - `RimWorld.runtimeconfig.json`:tfm net10.0,`Microsoft.NETCore.App 10.0.15-waylithclr.dev`(画像记录 10.0.10,更新);游戏自带运行时(根目录有 ThirdPartyNoticesDotNetRuntime.txt)
- **Harmony 引用可用**:创意工坊 2009463077(brrainz.harmony,支持至 1.7),`1.7/Assemblies/0Harmony.dll` sha256 `c8ef7856b2be3cf24b345c9b5c2f197f68fcf92649635064fce7b3ccc8f77cb0`(画像快照 `94dd929a…e694`,drift=更新 Harmony)。
- 玩家数据 `~/Library/Application Support/RimWorld/` 仅有 Saves,无 Config/Mods;Data 下无 DLC 目录。
- Python 3.14.7(Homebrew)✓;技能包 catalog.py 可用(1.6/1.7 画像)。
- pwsh 未安装(当前无 `tools/preflight.ps1`,不需要);.NET SDK 已装 **10.0.404**(`dotnet@10` formula,keg-only,`/opt/homebrew/opt/dotnet@10/bin/dotnet`,net10.0 编译冒烟通过)。
- 无 RimSage/RimSearcher/DecompilerServer 接入(ZCode 会话无相应 MCP,本地无工作区)。

## 缺口与未验证项

1. 运行时验证(游戏实际加载本 mod、Harmony 补丁生效)未开始——属制作阶段。
2. catalog.py `verify` 脚本按 Windows 根目录布局寻文件:macOS 下 game-root 指向顶层只能比 Version.txt,指向 `RimWorld.app/Contents/MacOS` 只能比程序集哈希;本页记录为手工核对结果,后用勿把脚本 `parse_failed` 当缺失。
3. RimSage 在线/RimSearcher/DecompilerServer 未接入(可选,按需)。
