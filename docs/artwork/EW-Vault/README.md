# 核心库门与授权终端

![上排待授权，下排已授权。各排从左到右依次朝南、东、北、西](preview.png)

上排是待授权时的三段琥珀灯，下排是授权后的绿色长灯。键盘始终朝向操作位。读卡槽、灰绿色外壳、底部警示纹与顶部灯条可以从普通控制台中辨认出来。预览使用中性底色，实际明暗受游戏内光照影响。

## 贴图来源与绑定

- 联锁门直接引用 DMS 1.7 的 `Things/Building/Door/DMS_SealedRollingDoorTriple`，使用原生 3×1 格比例和两个轴向。两端的装甲覆盖相邻强化墙，授权后只有中央一格开放。本模组保留自身的门类和联锁规则。包内不包含上游贴图副本。
- 终端以 DMS 单人控制台、门禁控制台和服务器的色阶与俯视透视为参照，用[矢量绘制脚本](../../../Tools/VaultArt/tiles.cjs)绘制独立的显示器、读卡区、外壳与灯条。四向按键盘位置投影，侧向互为镜像。两种状态共用外壳轮廓和锚点。
- `Authorization` 与 `Signed` 各有四张 256×256 RGBA 贴图。均用 `Graphic_Multi` 和默认 Cutout 着色器，绘制尺寸 2×2 格，占地一格，向上偏移 0.15 格。完成授权时由原版 `CompHackable.hackedGraphicData` 替换外观。
- [绑定定义](../../../Defs/InfiltrationGear/EW_InfiltrationGear.xml)与[开门和墙体连接逻辑](../../../Source/DMS.ElectronicWarfare/InfiltrationGear/EWVault.cs)分开维护。终端不继承 DMS 读卡器的钥匙或警报机制。

## 复现和验收

在 Node.js 环境中提供 `@resvg/resvg-js` 2.6.2，从仓库根目录运行 `node Tools/VaultArt/tiles.cjs` 生成八张[终端贴图](../../../Textures/Things/Building/EWVault/)。[校验值](SHA256SUMS)包含源码、成品和预览图。制作采用确定性的矢量绘制，没有图像模型和提示词。

已将本机 DMS 素材与新终端以相同地格比例并排检查，并核对了横纵门体方向、四向终端的透明边界及两种授权状态。此处展示静态合成图，未在游戏窗口验收。
