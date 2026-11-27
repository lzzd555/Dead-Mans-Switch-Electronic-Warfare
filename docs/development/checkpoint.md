# 当前检查点

更新:2026-11-26(配方 / 工作台 / 科技线 / 进阶配件新内容尚未进游戏复核;契约测试 32 项全绿;游戏现为 1.7.5014 rev1195;本页与 content-index.md 已对齐现状)

## 已完成

- 只读环境检查 + 目标确认(仅 1.7,XML + C#),见 [project-overview.md](project-overview.md)
- .NET SDK 10.0.404 安装并验证(net10.0 编译冒烟通过)
- 2026-11-12 用户在 Steam 更新游戏至 1.7.5005 rev1082；2026-11-19 已再次更新至 **1.7.5013 rev802**,当前布局、程序集/运行时配置/Harmony 引用已复核(哈希见概览)
- 模组核心设定、科技树演进、全部细节数值、幽灵（带宽 2 / 20 级技能 / 电子战术协同 4 阶段成长 Buff：每阶 5 日、征召 2×；2026-11-16 改为移动能力/骇入速度 +10/20/35/50%、操作能力/意识 +1/5/10/20%，移除 MoveSpeed 加值）及精密制造台/合成培育舱全套配方已定稿并记录至 [../design/design-doc.md](../design/design-doc.md)（含 5 种无人机腰带 45 格指定位置双目标部署/7 格光环/3 充能/45s 存续及光环叠加规则、2 种 0.5s 前摇一次性配件及超重型限制、MG-KM "Ghost" 面板/15s 隐身/22 格位移/Lady 级装备兼容、战术隐身斗篷 10s 重构冷却、第 4 节全套配方表）
- 全套 **46 张 RGBA PNG 美术素材**已生成至 [../../Textures/](../../Textures/) 并在生成时完成尺寸 / RGBA / 非空边界框 / 四角透明校验：
  - `Things/Apparel/DroneBelt_EW/`（20 张：5 款各 1 张物品图标 + 3 张 `*_Worn_{south,east,north}.png` 穿戴图）
  - `Things/Building/DroneBeacon/`（6 张：`Beacon_*.png` 5 型悬浮无人机地图贴图 + 未引用的发射胶囊 `DroneCapsule.png`）
  - `Things/Apparel/EW_Lance/`（8 张：2 款各 1 张物品图标 + 3 张 `*_Worn_{south,east,north}.png` 穿戴图）
  - `Things/Synthroid/Ghost/`（7 张：`icon.png` 256² + `head_{south,east,north}.png` 512² + `body_{south,east,north}.png` 256²；头部直接基于 DMS 原版 Lady 改绘，保留面部/发卡/机械耳机并将银发改为紫发锐利造型；身体沿用 *DMS: Synthetic* 的 `Maiden/body_{south,east,north}.png` 素体并重合成 `icon.png`）
  - `Things/Apparel/StealthCloak/`（16 张：`icon.png` + `Female/Male/Thin/Hulk/Fat` 5 体型三向）
  - `UI/Ability/`（4 张：`Ghost_Camouflage.png`, `Ghost_LongJump.png`, `Deploy_EWDrone.png`, `Use_EWLance.png`）
- 4 张高对比拼合预览图与交互式预览文档（`asset_preview.md`）已完成人工视觉核对（含原版 Lady 与紫色锐利版 Ghost 的三向对比图），待用户审阅确认
- 2026-11-19 非 Ghost 贴图已删除后从零重建:参考工坊 Core 1.7(`3819799478`)的低饱和军工灰、粗深色描边与硬表面明暗；重新生成 40 张 PNG（腰带 8、配件 5、斗篷 19、信标/胶囊 6、UI 2）。`Things/Synthroid/Ghost/*` 与 Ghost 两张专属技能图标逐字节未改；生成稿不复用上一轮成品像素。
- 2026-11-22 以技能图标 `Deploy_EWDrone.png` 上半部的中央圆镜、双侧推进舱和装甲轮廓为参考生成统一机体，五款 `Beacon_*.png` 仅改变灯色（火控青、阻塞琥珀、标定绿、致盲紫、锁死红）。256×256 RGBA，不带落点标记或投影；现有 Def 名与贴图路径不变。
- 2026-11-19 视觉反馈修正:穿戴图改为等比透明居中，不再拉伸或用底色强填原 mask；腰带比例恢复；斗篷东向去除额外帽兜，`icon.png` 直接与 Female `south` 前视同源。
- 2026-11-21 实机反馈修复:无人机腰带补回 DMS Pack 渲染契约 `renderUtilityAsPack` 与 north/south/east/west scale-offset；三向图重新按 DMS DroneBelt Pack 比例生成。`Verb_LaunchEWBeacon` 改为直接从 `ReloadableCompSource` 取 Apparel owner/充能组件，避免主动动作入口静默短路。静态回归与 Release 构建通过；待重启游戏后实际释放一次核对。
- 2026-11-21 用户方向修正:不再对新生图补边或重染；三向腰带改用已确认的回退版 EW 素材作为唯一像素来源。south 保持原横向腰带方向与比例（116,150–234,192），不旋转、不拉伸；north/east 仅等比 Nearest 适配到背部/侧面腰区布局；alpha 量化为 0/255，不做颜色重建、抠图或阴影添加。
- 2026-11-21 实机复核修正:腰带三向改为逐模块排布，single-module 比例不再随整张图片缩放；south 侧后堆叠，north 背腰横排，east 主包/小包分离。指定位置部署改为自定义双目标 Job（TargetA=施法者、TargetB=目标格），信标 spawn 前写入阵营、spawn 后立即扫描并记录 `aura scan`。12 项静态回归与 Release 构建通过，待游戏内确认选点/光环实际表现。
- 2026-11-21 后续视觉修正:逐模块重排把正面腰带从横排变成竖排，并丢掉侧面连接带。现由完整的回退图恢复 `south` 横向轮廓和 `east` 连续轮廓，只做像素整数平移与沿用的二值 alpha 处理；保留 `north`、Pack 绘制配置与部署逻辑。本机 1.7.5014 rev1195 的 `Graphic_Multi` 直接读取现有三个方向的 PNG，缺省西向镜像东向；待重启游戏后检查站立转向时的轮廓与腰部落点。
- 2026-11-21 三向腰线校准（取代上条的摆位）：本机原版护盾腰带只有物品图标，没有穿戴贴图；以图标为紧凑轮廓参考、以原版人体三向贴图为实际腰线参考。256 px 画布上正面和背面等宽 82 px，侧面按腰部侧向投影缩至 69 px，连接带都覆盖第 177 行；保留原有 EW 色与二值透明边。保留 Pack 的共享贴图查找，但显式 `drawData` 取消南向 -3／北向 93 的默认 Pack 层级，回到 `Belt` 绘制顺序。待重启后核对同一小人站立转向以及有无外衣时的遮挡；部署行为不变。
- 2026-11-21 EW Lance 穿戴图沿用同一腰线校准：1.7.5014 rev1195 原版心灵长枪使用 Pack 查找无体型后缀的三向图。两款 EW Lance 在共同父 Def 采用同样的查找方式、显式保留正常 Belt 层级，并沿用无人机腰带的体型补偿。正面和侧面等比缩小至原图的 70%；背面因原图仅显示扣具，独立等比放大至 116%，使其可见面积介于正、侧面之间。三向挂带仍对齐至第 177 行，物品图标和技能不变。待游戏内确认转向、体型及外衣遮挡。
- 2026-11-22 五款无人机腰带与两款一次性配件改为各自绑定三向穿戴图。三向灯色取自各自物品预览；腰带用不同的灯条布局区分近色款式。保留原穿戴图的逐像素 alpha、腰线、体型补偿及 Belt 层级；物品预览未改。已核对贴图与 Def 的静态绑定，未进游戏复核遮挡。
- 2026-11-23 接入确认的低音量无人机音效与厚甲贯穿音效。起飞 1 秒、下降 0.25 秒取自确认的试听；巡航取同一音轨中段作无突变循环，播放时长由动画决定。厚甲贯穿 WAV 原样保留，两款配件仅在成功注入时播放。待实机对照短程/远程发射、飞行途中暂停或读档、配件命中与取消施放。
- 2026-11-24 斗篷背面盖发修复（用户确认只是图层问题，贴图不动）：本机 1.7.5014 rev1195 反编译实证，`DynamicPawnRenderNodeSetup_Apparel.ProcessApparel` 对没有 `drawData` 的 `Shell` 层衣物在朝北时强制绘制层 88，高于头发 62／头部 50／头部衣物 70。Def 加 `shellRenderedBehindHead=true`（原版 `Apparel_Cape` 同款）后回到身体衣物层 20，背面头发与头部盖在斗篷上；南／东／西向不变。Ghost 的 `HumanlikeMech` 渲染树层号一致，Fortified/DMS 均未改写该规则。新增契约测试 `test_cloak_shell_stays_behind_the_head`（去掉开关即失败）；仅改 XML，无需重编 DLL；待重启游戏后背面复核。
- 2026-11-24 首次上传创意工坊（私密，物品 ID `3845115353`）：发行包 `.local/releases/20261124T060435Z-0529a85d`（98 文件，与工作区逐字节一致；包内无与原版或本机工坊素材逐字节相同的文件；DLL 经 ILSpy 比对与当前源码重建一致，仅版本信息提交戳不同）。为此新增 `config/mod.json`（打包器 1.7 目标配置，prebuilt 模式）并在 About 补旧式 `<author>` 兼容字段；打包前清除 `Textures/` 下 4 个未跟踪的 `.DS_Store`。页面仅有标题与主图，描述为空；未写 `About/PublishedFileId.txt`，未公开，本包未经游戏内加载验证。上传记录见 `.local/publish/`。
- 2026-11-24 工坊物品补全（仍私密）：按用户指示新增 `About/PublishedFileId.txt`（3845115353）并重新打包上传（仅比首包多该文件，其余 98 个文件哈希相同）；写入英/简中双语页面描述，源文件在 `docs/steam/`（`description.english.txt`、`description.schinese.json`），内容取自游戏内 Def 文案与已核实的数值，含必需项（Harmony、DMS、DMS Synthetic、Biotech DLC）与加载顺序（含 Fortified）。依赖段为手写：发布工具的 `--append-requirements` 只读 `modDependencies`，不读本模组的 `modDependenciesByVersion`。简中槽位标题沿用英文名（未另起中文名）。可见性保持 private，游戏内加载仍未验证。
- 2026-11-24 工坊「depends on」未能写入：`rimworld-publish` 不支持依赖接口（只管标题/描述/主图/截图/内容）。改为直接调用 `AddDependency` / `AddAppDependency` 并随 `SubmitItemUpdate` 提交，三次均被服务端拒绝——Steam 客户端 `logs/workshop_log.txt` 记为 `Failed to add dependency between <句柄> => <物品>! Error: File Not Found`，DLC 依赖为 `Access Denied`；接口层面却返回 accepted、提交结果 OK，**不能据此判断生效**。已排除的因素：可见性（私密与临时「不公开列出」各试一次，后者持续约 4 分钟后已改回并读回确认 private）、是否附带完整内容。拒绝原因未查明，不再重复尝试。待办：在工坊网页的「Required Items」手动添加 Harmony（2009463077）、DMS（3819799478）、DMS Synthetic（3374615241）；Biotech DLC 的 AppID 为 1826140，网页端能否添加未确认。另：物品尚无标签，RimWorld 自带上传器会写入版本标签（如 `1.7`）。
- 2026-11-25 提交 `cc7b7c2`「新增信标无人机、重整封存/管制科技、扩展光环并支持无人机转移」（补记，此前未入检查点）：取消「自适应光学迷彩」研究，斗篷改由「幽灵」特勤计划解锁；协同式识别与生物信号识别改挂 `DMS_Sealed`，「幽灵」特勤计划改挂 `DMS_Restricted`；新增 `Patches/EW_OccultechCompat.xml`、信标无人机物品贴图 `Beacon_Unlit.png` 与无人机「转移位置」。光环半径现为 12 格。同日提交 `7b7feb4` 纳入 `config/mod.json` 与 `docs/steam/` 双语页面文案。
- 2026-11-25 配方与科技调整（未进游戏复核）：5 条无人机腰带改为 钨钢 40 / 冲压零件 2 / 信标无人机 3 / 高级零部件 2，工作量 25000→15000；信标无人机工作量 2500→5000；两者制作台由精密装配台改为机械加工台。战术隐身斗篷改为 聚酯纤维 100 / 超织物 50 / 冲压零件 2 / 高级零部件 2。`DMS_Make_Ghost` 改为 人工肌肉 120 / 塑钢纤维 80 / 钨钢 40 / 冲压零件 4 / 高级零部件 4 / 湿件计算机 1 / 人格核心（原版 `AIPersonaCore`，不可制造且商人不卖）1。战术电子战基础的前置改为 `DMS_MechBasis` + `MicroelectronicsBasics`，不再含原版 `Fabrication`。设计文档 §2 / §4、内容索引与工坊页面文案已同步。
- 2026-11-25 契约测试：斗篷旧存档断言（`test_stealth_cloak_persists_cooldown_and_cleans_up_on_unequip`，自 `70a7ade` 重构为进度条模型起一直失败）改写为新模型契约并更名为 `test_stealth_cloak_keeps_progress_on_hediff_and_cleans_up_on_unequip`，经变异检查确认各断言有效；配方 / 工作台 / 前置断言随新数值更新。`python3 -m unittest discover -s Tests` 28 项全绿。
- 2026-11-25 文档同步：`content-index.md` 按现状重写（研究 4 项、12 格光环、斗篷进度条模型、补丁路径、上游引用）；`project-overview.md` 更新游戏版本与程序集哈希；工坊页面文案修正研究项目数、光环半径、充能消耗与制作台。页面文案与 Def 描述里的「双核湿件神经计算机」、研究描述里的「精密制造」等措辞未改。
- 2026-11-25 科技线重排（未进游戏复核）：`DMS_EW_Basis` 改名为「基础战术无人机」（EN：Tactical Drone Basics；defName 不变，解锁范围改为信标无人机 + 5 腰带，描述去掉了旧的「精密制造」措辞）；新增常规科技 `DMS_EW_AdvancedLances`「进阶电子战配件」（4000 点，`DMS_Tab`，坐标 (5.00, 6.50)，前置 `DMS_EW_Basis` + 原版 `Fabrication`），两款一次性配件的配方改由它解锁，仍在精密装配台。文档与工坊文案已同步。
- 2026-11-25 22:19 提交 `0ff4938`「进阶电子战配件新增电子惊惧/诱饵无人机腰带与光学弱点标记枪」（补记）：`DMS_EW_AdvancedLances` 解锁范围扩为 3 配件 + 2 腰带——电子惊惧腰带（无人机到达即引爆 7 格恐惧脉冲，3 秒恐慌逃散后自毁；配套 DamageDef/MentalStateDef/思维树补丁三件套）、诱饵腰带（`EWDecoyBeacon` 300 耐久 15 格嘲讽，`Patch_AttackTargetFinder_Decoy`）、光学弱点标记枪（射程 50 / 视线 / 任意活体，60 秒承伤 +50%，2 充能，瞄准/锁定双音效，穿戴图仅侧面）；DLL 随提交重建，契约测试增至 32 项。
- 2026-11-26 文档与工坊同步：设计文档 §2/§3/§4、内容索引、概览补上 `0ff4938` 新内容（含 7 腰带 / 3 配方表行与测试计数 32）；工坊英/简中描述改为 7 腰带、3 配件，幽灵「双核湿件」措辞改为「湿件计算机 + 人格核心」。
- 2026-11-26 重新打包并更新工坊物品 3845115353（仍私密）：发行包 `.local/releases/20261126T014124Z-f435f7da`（打包 PASS，observable Def keys=54）；提交 DLL 经临时目录 Release 重建 + ILSpy 反编译比对验证与源码一致（42 个源文件仅 AssemblyInformationalVersion 版本戳不同，提交 DLL 戳为构建时 HEAD `4129e15`），`adopted.json` 指纹已更新为 `5947c934…`；`publish.py plan/upload/status` 全部完成（content + schinese 语言槽，标题/主图/可见性未动），journal `.local/publish/20261126T-content-update.json`。游戏内加载仍未验证。工坊「depends on」仍需网页手动添加（见上一条 11-24 记录）。
- 2026-11-26 电子战术协同重构为 6 阶段（工作区，未提交，未进游戏复核；设计定位 = 草薙素子式「电子战特化 + 强射击格斗」，斗篷零防护的生存面由承伤/僵直/近战命中补偿，详见设计文档 §3.3）：阶段 初识/适应/优化/熟练/精通/极致，每阶 5 游戏日、全程 30 日（征召 ×2）；射击精度 +2/3/4/6/8/10（与 Lady 武装适应同梯子）、近战命中 +3~+10、骇入 +50%~+200%、移动与意识 capMods 至 +50%、瞄准与远程冷却 ×0.9→×0.5、受击僵直 ×0.9→×0.3、承伤 -10%→-50%、极致带宽 -1；移除原 Manipulation 加成。**附带修复**：旧版进度除数硬编码 ×4 而阈值按 1/3 间隔，实际每阶 6.7 日（文档称 5 日）——现改为 `stageCount` 属性（6）+ 阈值 (k-1)/6，严格每阶 5 日。DLL 已重建并经 ILSpy 验证（与同源临时构建完全一致），`adopted.json` 指纹更新为 `29e2c5cb…`；新增契约测试 `test_ghost_tactical_synergy_has_six_five_day_stages`，共 33 项全绿。工坊包已过期，待复核后重新打包上传。
- 2026-11-26 第二次工坊更新（协同六阶段 + 新封面，仍私密）：发行包 `.local/releases/20261126T054732Z-e00fcaad`，journal `.local/publish/20261126T-synergy-cover.json`。content（含英文主描述 + 用户更换的 `About/Preview.png` 1152×648 新封面，<1MB 免压缩）与 schinese 语言槽均 done；描述为六阶段协同版文案。**注意：本次内容含尚未实机复核的协同六阶段重构**。新封面文件仍在工作区未提交。
- 2026-11-26 第三、四次工坊更新：另一会话先传了 `20261126T-cover-waveform`（内容 + 双语描述 + 声纹封面，commits 43bd7d9/feffb68；其 **dependencies 步骤失败**——即已知的 AddDependency 接口限制，第 4 次实证写不进去，Required Items 仍只能在工坊网页手动加）。随后本会话补传 `20261126T-art-cover`（journal 同名）：把 43ebec9 的无人机/腰带穿戴贴图与 feffb68 的新封面（1168×657，约 960KB）推上线上，仅 content 一步（描述未动，docs/steam 自 17c5998 无变化），done。工作区干净（三个 art 提交已入库）。

## 已验证工具链

- .NET SDK **10.0.404**(formula `dotnet@10`,keg-only):`/opt/homebrew/opt/dotnet@10/bin/dotnet`,`DOTNET_ROOT=/opt/homebrew/opt/dotnet@10/libexec`。当前工程干净副本构建通过(0 错误；1 个 `Harmony.PatchAll()` 弃用警告)。
- 备注:cask `dotnet-sdk`(11.0.100)因 pkg 需 sudo 密码在后台 shell 中失败,已改用 formula 方案,无需 sudo,版本与 1.7 的 net10.0 TFM 精确匹配。未改全局 PATH,按会话导出 DOTNET_ROOT 使用。
- C# 编译引用三件套齐备:游戏程序集(`RimWorld.app/Contents/MacOS/`)、Harmony(工坊 2009463077 `1.7/Assemblies/0Harmony.dll`)、SDK 10。
- 2026-11-25 Steam 游戏为 **1.7.5014 rev1195**；当前 `Assembly-CSharp.dll` sha256 `aed36980a0a6a0469432d2cd062e0917102b0019d07afc832b2c959c362273bb`，UnityStubs 哈希 `c41dd32121542064cc73a56316eb0e6fd34958082a08e333db28ee9bf6d3b7f2`，Harmony 哈希 `7252fbe77bc96fcfb5e6aa446a4957f4547de312d889046fe3ec7d15f7f0fcf5`（未变）。11-19 记录的 1.7.5013 rev802 哈希已过期。
- 2026-11-25 XML 语法复核：`About` / `Defs` / `Patches` 共 17 个文件全部通过；依赖 mod Core / Synthetic / Framework 均已安装。
- Python 3.14.7 + Pillow 12.2.0 + numpy 2.4.4：4× SSAA 素材生成管线运行通过（已保留在会话 scratch 脚本中，便于按反馈快速重绘）。

## 下一动作

1. **游戏内复核 2026-11-25 以来的配方 / 工作台 / 科技线 / 新内容改动**（已符号链接安装，重启游戏即生效）：机械加工台出现信标无人机与 7 条腰带的账单且材料正确；科技页显示「基础战术无人机」（前置：机甲齿轮 + 微电子基础）与「进阶电子战配件」（前置：基础战术无人机 + 精密装配，4000 点），三款配件与惊惧/诱饵腰带只在后者完成后出现；斗篷接受超织物、幽灵培育接受人格核心；惊惧脉冲 / 诱饵嘲讽 / 标记枪承伤加成实际表现。
2. **工坊网页手动添加 Required Items**：Harmony（2009463077）、DMS（3819799478）、DMS Synthetic（3374615241）；Biotech DLC（AppID 1826140）网页端能否添加未确认。接口路径已确认走不通。
3. 复核发现问题后按需再次打包上传（最近一次上传：2026-11-26，见上条记录）。

### 各内容块落地记录（2026-11-16，历史）

以下为当时的记录。其中斗篷模型、配方与科技树此后已多次调整，现状以 [content-index.md](content-index.md) 为准。

1. **研究树块完成**（2026-11-16）：`Defs/ResearchProjectDefs/EW_Research.xml` 5 项，前置与 DMS 本体核对存在
2. **腰带块完成**（2026-11-16）：5 腰带 / 5 信标 / 5 光环 Hediff，编译与交叉引用全绿
3. **一次性配件块完成**（2026-11-16）：2 配件（Verb_UseEWLance 贴身 1.49 格 / warmup 0.5 / 用完即毁）+ 2 HediffComp（伺服熔断 severity 线性 3600/10800 ticks + 11 阶段 Moving setMax 0.91→0.10；协议覆写 SetFaction(null)+Berserk 强制维持，超重型 3600 ticks 到期恢复原阵营）。**超重型判定用原版 `pawn.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy`**（用户纠正两次后实证：字段在 RaceProperties 不在 PawnKindDef）。编译 0 警 0 错（Pawn.SetFaction/TryStartMentalState(forced:)/MentalStateHandler.Reset 全部编译实证），交叉引用+贴图全过
4. **隐身斗篷块完成**（2026-11-16）：`DMS_EW_Apparel_StealthCloak`（Shell 层/Torso，配方 Plasfiber 60+Polyester 40+冲压 1+高级 2/手工 10/18000 ticks/DMS_EW_OpticalCamouflage）+ CompEWStealthCloak（征召 + 仅 Goto/Wait_Combat + 警戒圈无敌 三条件；破隐 600 ticks 重构冷却，中途断条件重新计时；静态 `AlertRadiusOverride` 钩子留给 Ghost 4 格）。隐形本体 `DMS_EW_H_StealthCloaked` 用核心 `HediffCompProperties_Invisibility`（样板=原版 PsychicInvisibility，去 Disappears 留 DisappearsOnDeath，无 DLC 依赖）。**渲染风险决策**：引擎对 `_{体型}_{方向}` 穿戴变体约定未证实（原版无先例、DMS 变体全是种族素体图），已用 Female 版生成通用三向回退图兜底。编译 0 警 0 错，交叉引用+贴图全过
5. **Ghost 块完成**（2026-11-16）：`DMS_Mech_Ghost` 种族（ParentName=BaseAutomatroidHumanRace，模板 DMS_Mech_Lady：thingClass Fortified.HumanlikeMech / 移速 6.5 / 健康 ×1.1 / 锐钝 0.2 / 带宽 2 / mechFixedSkillLevel 20 / 工作 Hauling·Hunting·Firefighter·Doctor·Research·Crafting / MechApparel + WeaponImprint + Medieval-Spacer 武器过滤 / 头部用 Ghost 三向图 headOffset 同 Lady）+ PawnKind（combatPower 200，abilities 挂 2 技能）+ `DMS_EW_Ability_Camouflage`（Verb_CastAbility 自体 + CompAbilityEffect_EWCamouflage 施加 900 ticks Disappears 隐形，CD 10000）+ `DMS_EW_Ability_LongJump`（Verb_CastAbilityJump，range 22/charges 2/CD 900）+ `DMS_EW_H_TacticalSynergy` 4 阶段（severity=穿戴等效/1200000，阈值 0.334/0.667/1.0；HackingSpeed 带 MayRequire Ideology）+ CompEWTacticalSynergy（进度存 comp 随 pawn 存档，脱下保留，征召 2×）+ 培育配方 `DMS_Make_Ghost`（ParentName=DMS_SyntheticRecipe，4 周期，§4.2 全量材料）+ 复活兼容 patch（Corpse_DMS_Mech_Ghost 加入 DMS_ResurrectSynthetic 原料）+ Mod 入口接线斗篷 4 格警戒圈。**全部 6 块（研究树/腰带/配件/斗篷/Ghost/配方）已落地**，编译 0 警 0 错，交叉引用 13852 Def 池全过
6. **下一里程碑：运行时验证**（用户此前指示攒到里程碑一起做）——软链到 Mods 或开发模式加载，逐项过：About 解析、研究树出现、腰带释放/光环生效、配件注入/狂暴/超重型时长、斗篷三条件隐形/破隐冷却/Ghost 4 格、Ghost 培育/技能/协同成长、贴图锚点（Ghost 头身偏移、斗篷体型变体拾取、信标渲染）、haulable 字段合法性。素材审阅仍待用户

## 待选项 / 缺证据

- 画像 `rimworld-1.7.4977-rev1248` 与本机 1.7.5014 rev1195 存在 drift:涉及签名/新 API 时必须以本机当前程序集为准。
- `.local/lookup/decl-*.sqlite` 仍标记 1.7.5005 rev1082 / `82387f…`,与当前 `aed36980…` 不匹配，精确声明查询前需重建；Def 索引也仅含官方安装 Data。日常查 API 可直接 grep 持久反编译缓存 `.local/source-cache/1.7/<指纹>/source`，游戏更新后需核对其指纹是否仍与当前程序集一致。
- RimSage 在线查证是否接入(可选,不阻塞)
- RimSearcher/DecompilerServer 未安装(按需再说)
- 游戏内贴图/锚点偏移仍无结论记录：`Ghost` 头身偏移、斗篷体型变体拾取，以及 2026-11-21～11-24 各条标注「待重启后核对」的穿戴图与音效（`StealthCloak` 背面盖发已定位为引擎 Shell 朝北 88 层规则并修复，见 2026-11-24 条，修复后的背面复核同样未见记录）
- 2026-11-19 贴图已做容器/像素/绑定静态验收：40 张重建资源均为 RGBA PNG、目标尺寸、四角 alpha=0、非空 alpha 边界；24 张穿戴图采用等比透明居中，腰带 south/north 宽高比大于 2.5，斗篷 icon 与 Female south 字节一致。尚未进入 RimWorld 验证实际 drawSize、服装层级与小尺寸可读性
