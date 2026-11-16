# 当前检查点

更新:2026-11-16(第二块:5 种无人机腰带 + 悬浮信标 + 光环 Hediff 完成,静态全绿)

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
2. **腰带块完成**（2026-11-16）：5 腰带（原版 CompApparelReloadable + 自定义 Verb）/5 信标（ThingWithComps + CompEWDroneBeacon）/5 光环 Hediff（statFactors/statOffsets/capMods setMax）全部落地；C# 编译 0 警告 0 错误；交叉引用（含 DMS 材料 Tungsteel/Plasfiber/ComponentStamped）与贴图接线校验通过。接口事实与 CLI 数值见 [content-index.md](content-index.md)
3. **下一个功能块**：2 种一次性电子战配件（伺服熔断/协议覆写，贴身射程 1、0.5s 前摇、超重型修正、阵营剥离狂暴）——C# 量较大（Hediff 线性压制 + ShouldBeDowned 联动、Faction 剥离需绕过 1.7 只读限制，可能需 Harmony）
4. 素材审阅仍待用户（不阻塞）；运行时加载验证（含 haulable 字段、信标免点击/免搬运、光环对 DMS 合成人生效面）攒到下一个里程碑一起做

## 待选项 / 缺证据

- 画像 `rimworld-1.7.4977-rev1248` 与本机 1.7.5005 rev1082 存在 drift:契约查询可用,涉及签名/新 API 时以本机程序集为准核对
- RimSage 在线查证是否接入(可选,不阻塞)
- RimSearcher/DecompilerServer 未安装(按需再说)
- 运行时加载验证与游戏内贴图/锚点偏移（如 `Ghost` 头身偏移与 `StealthCloak` 层级遮挡）尚未在客户端内验证，将在 `Defs/` 与 `Assemblies/` 搭建完成后实机检查
