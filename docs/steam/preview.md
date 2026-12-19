# 创意工坊页面重构预览（`The Dead Man's Switch - Electronic Warfare`）

> **图床说明（方案 A：现有仓库公开后直链托管）**
>
> 目前仓库 `lzzd555/Dead-Mans-Switch-Electronic-Warfare` 已公开作为图床，以下预览引用本地图片 [`./feature-overview.png`](./feature-overview.png)（630×1140 px）与 [`./compat-facial.png`](./compat-facial.png)（630×246 px），均直接对齐《失能机关 2》创意工坊描述栏宽度。
>
> `description.schinese.json` 与 `description.english.txt` 已同步写入以下 jsDelivr 直链：
> - **特性总览图（jsDelivr 首选）**：`https://cdn.jsdelivr.net/gh/lzzd555/Dead-Mans-Switch-Electronic-Warfare@main/docs/steam/feature-overview.png`
> - **外观兼容图（jsDelivr 首选）**：`https://cdn.jsdelivr.net/gh/lzzd555/Dead-Mans-Switch-Electronic-Warfare@main/docs/steam/compat-facial.png`
> - **GitHub Raw 备用直链**：`https://raw.githubusercontent.com/lzzd555/Dead-Mans-Switch-Electronic-Warfare/main/docs/steam/<文件名>.png`

---

## 一、简体中文创意工坊预览

重型机兵赢得了战斗，却往往先压垮殖民地的补给线——合金、燃料、零件与带宽在一次次出击中消耗殆尽。

因此，奈良重工 MG 线转向了另一条路：与其用绝对火力硬碰硬，不如用电子战与特种渗透，在开火之前就瓦解敌军的防线。

# 简介

面向[失能机关 2 - The Dead Man's Switch II](https://steamcommunity.com/sharedfiles/filedetails/?id=3819799478) 的电子战与特种渗透扩展。模组新增了可部署的战术无人机腰带、单兵电子战配件、特种渗透合成人 **MG-KM「幽灵」**、战术隐身斗篷、封存科技分支与生物合成脑——让你以更少代价掌控战场节奏，用非对称手段撕开重装防线。

# 前置需求

- [Harmony](https://steamcommunity.com/workshop/filedetails/?id=2009463077)
- 生物技术 DLC（Biotech）
- [失能机关 2 - The Dead Man's Switch II](https://steamcommunity.com/sharedfiles/filedetails/?id=3819799478)
- [The Dead Man's Switch - Synthetic](https://steamcommunity.com/sharedfiles/filedetails/?id=3374615241)

奥德赛 DLC（Odyssey）为可选，启用后解锁新开局剧本**「弃子」**。
**仅支持环世界 1.7。**

# 内容

![特性总览](./feature-overview.png)

## 战术无人机腰带
向目标位置投放悬浮无人机（可中途转移位置；机械体闲置时会自动装填）：
- **火控协同**：为友方机械体提供数据链增益，加快瞄准与射击并提升精度。
- **频谱阻塞**：压制敌方远程火力集群的观瞄与射速，削弱射击精度。
- **伺服锁死**：投射谐波干扰场锁滞关节伺服，大幅拖慢近战并压制意识与移动，反冲锋利器。
- **电子惊惧**：抵达即引爆电磁惊惧脉冲并自毁，驱散范围内的机械体目标。
- **诱饵无人机**：重甲悬停单位，出厂即内置敌我识别，强制周围敌对目标优先向其集火。

## 单兵电子战配件
- **伺服熔断器**：贴身注入不可逆的伺服降频病毒，持续削弱目标机械体直至彻底瘫痪倒地（一次性）。
- **逻辑狂暴器**：贴身覆写目标机械体的敌我协议，令其保持原阵营但无差别狂暴攻击最近目标（一次性）。
- **光学弱点标记枪**：远距离锁定视线中的任意单位，高亮其结构弱点使其承受大幅增伤。
- **炮塔接管发射器**：静默覆写并永久接管敌方自动防御塔，可单独唤醒休眠炮塔而不破隐（一次性）。
- **机械指挥同步手环**：戴于左手且穿戴不遮挡外观，令周围区域内的所有己方机械体跨越所属御械师统一接受指令。

## MG-KM「幽灵」与战术隐身斗篷
- **天生觉醒的渗透者**：搭载高阶湿件神经计算机与 AI 人格核心，完全脱离御械师指挥链独立行动，同时自身具备御械能力，可直接指挥其他机械体。
- **渗透与独立作战套件**：胜任殖民地全系工作与远征驾驶（穿梭机、重力飞船、载具等），并自带**主动光学迷彩**、**战术长跳**、**骇入/开锁**（接管密封门与敌方门）、**静默救援**与**系统过载**。
- **战术隐身斗篷**：征召经短暂重构后常驻光学隐身，并在失败时提供扎实护甲；**通过门与瞄准期间均不会提前破隐（仅在实际开火射击瞬间破隐）**，且**骇入、开锁、救援背人、部署无人机、炮塔接管与系统过载均不破隐**。幽灵长期穿戴还可积累**「电子战术协同」**持续成长。

## 封存科技与生物合成脑
- **协同式识别**：为无人机搭载友方应答机，解锁火控协同与诱饵腰带，并让减益无人机不再波及己方。
- **脑机科技**：将全部无人机效果扩展至有机生命，并解锁人用植入体**「生物合成脑」**。
- **生物合成脑**：以定期仿生排异为代价替换天然大脑，大幅强化意识、降低痛觉与休息消耗、提供更高脑部耐久防护、扩展御械带宽，并授予携带者**「系统过载」**技能。

## 新剧本「弃子」（需 Odyssey DLC）
- 突袭遗民前进基地的小队全军覆没，只剩一名身受重伤的幸存者被困敌阵。孤注一掷骇开机库封存舱唤醒「幽灵」，在守军眼皮底下潜行搜集燃料与物资，背上伤员驾驶穿梭机逃出生天。

## 兼容性
- 战斗扩展（Combat Extended）：斗篷护甲与远程配件射程均已按 CE 生态重新标定。
- [The Dead Man's Switch - Synthetic - [NL]FA Retexture](https://steamcommunity.com/sharedfiles/filedetails/?id=3587353919)：自动为「幽灵」切换专属的四向面部重绘贴图与侧脸图标。
- [The Dead Man's Switch - Synthetic Facial Animation](https://steamcommunity.com/sharedfiles/filedetails/?id=3845260548)：自动接入动态表情渲染树，并配备「幽灵」专属紫发分层与紫色动态眉贴图。
- 载具与外骨骼：Mobile Dragoon、Vehicle Framework
- 语言：简体中文、English

![幽灵外观与动态表情兼容预览](./compat-facial.png)

亲自部署试试吧——在电子战面前，厚重的装甲未必能救得了它们。

# 常见问题

**Q：为什么初期无人机只影响机械体，有时还会波及自己人？**
A：初代无人机仅识别机械体频段，且减益场默认不分敌我；分别在管制/封存科技中解锁**「协同式识别」**与**「脑机科技」**即可补齐敌我识别与有机单位覆盖。

**Q：穿戴战术隐身斗篷时，哪些操作不会破隐？**
A：除移动、通过门、原地待命与瞄准（仅在实际开火射击瞬间破隐）外，**骇入作业、幽灵的骇入/开锁、救援背人、腰带部署无人机、炮塔接管发射器**以及**「系统过载」**均为静默动作，不会打断隐身。

**Q：机械体穿戴无人机腰带后怎么补充充能？**
A：未征召时机械体会自动前往补充信标无人机；也可以选中穿戴者右键信标无人机堆手动装填。

**Q：支持 Combat Extended（CE）吗？**
A：支持，现已内置 Combat Extended 兼容补丁（涵盖战术隐身斗篷护甲、远程电子战配件/无人机释放射程与「幽灵」种族战斗数据）。

**Q：支持环世界 1.6 或初代 DMS 吗？**
A：不支持，本模组仅面向 **RimWorld 1.7** 与 **The Dead Man's Switch II** 制作。

---

## 二、English Steam Workshop Preview

Heavy mechs win battles, yet often bleed a colony dry first — burning through alloy, fuel, components, and bandwidth on every sortie.

So Nara Heavy Industries' MG line took a smarter route: win through electronic warfare and infiltration, dismantling enemy formations before a single heavy salvo is fired.

# Overview

An electronic-warfare and infiltration extension for [The Dead Man's Switch II](https://steamcommunity.com/sharedfiles/filedetails/?id=3819799478). Adds deployable tactical drone belts, handheld EW tools, the **MG-KM "Ghost"** special-ops synthroid, the tactical stealth cloak, sealed technologies, and the biosynthetic brain — giving your colony surgical, low-footprint ways to break fortified mech lines.

# Requirements

- [Harmony](https://steamcommunity.com/workshop/filedetails/?id=2009463077)
- Biotech DLC
- [The Dead Man's Switch II](https://steamcommunity.com/sharedfiles/filedetails/?id=3819799478)
- [The Dead Man's Switch - Synthetic](https://steamcommunity.com/sharedfiles/filedetails/?id=3374615241)

Odyssey DLC is optional and unlocks the **"Left Behind"** starting scenario.
**RimWorld 1.7 only.**

# Features

![Feature Overview](./feature-overview.png)

## Tactical Drone Belts
Deploy hovering tactical drones to the battlefield (relocatable mid-flight; mechanoid wearers auto-reload when idle):
- **Fire-Control**: Links friendly mechanoids into a targeting datalink that sharpens accuracy and firing speed.
- **Spectrum Jamming**: Blankets enemy fire clusters in wide-spectrum interference to degrade aim and rate of fire.
- **Servo-Lock**: Projects a harmonic field that seizes joint servos, stalling melee rushes and suppressing movement and consciousness.
- **Electro-Fear**: Detonates an electromagnetic fear pulse on arrival and destroys itself, scattering mechanoids in brief terror.
- **Decoy**: Armored hover decoy with built-in IFF that forces nearby hostiles to prioritize attacking it.

## Handheld EW Tools & Relay
- **Servo Fuser**: Point-blank single-use injector that progressively shuts down a mechanoid until collapse.
- **Logic Berserker**: Point-blank single-use override that drives a mechanoid indiscriminately berserk with overclocked fire control.
- **Optical Weakness Marker**: Long-range designator that highlights any unit's weak points, heavily amplifying incoming damage.
- **Turret Override Emitter**: Single-use silent emitter that permanently hijacks hostile automated turrets — even waking dormant ones — without breaking stealth.
- **Mech Command Sync Wristband**: Worn invisibly on the left hand; extends command reach around the wearer to mechanoids of every mechanitor.

## MG-KM "Ghost" & Tactical Stealth Cloak
- **Born Awakened**: Built around a wetware neurocomputer and AI persona core, Ghost operates outside the mechanitor chain while carrying its own mechanitor command capability to lead other mechs.
- **Infiltration & Independent Ops**: Handles all colony work, caravans, shuttles, gravships, and vehicles, equipped with **Active Camouflage**, **Tactical Longjump**, **Hack/Lockpick**, **Silent Rescue Carry**, and **System Crash**.
- **Tactical Stealth Cloak**: Reconstitutes permanent optical stealth while drafted and still backs you up with solid armor; **passing through doors and aiming do not break stealth (cloak drops only when firing)**, and **hacking, lockpicking, rescue carry, drone launches, turret overrides, and System Crash never break cloak**. Long wear by Ghost builds **Electronic Tactical Synergy**.

## Sealed Tech & Biosynthetic Brain
- **Cooperative Identification**: Fits drones with friendly transponders, unlocking fire-control and decoy belts while keeping debuffs off your own side.
- **Brain-Machine Interface**: Extends every drone effect to organic creatures and unlocks the **Biosynthetic Brain**.
- **Biosynthetic Brain**: Replaces the natural brain at the cost of periodic synthetic rejection — elevating consciousness, blunting pain, cutting rest drain, reinforcing brain durability, expanding mechanitor bandwidth, and granting **System Crash**.

## Scenario: Left Behind (Requires Odyssey DLC)
- A raid on a remnant forward base ends in a wipeout, leaving one gravely wounded survivor trapped behind enemy lines. Gamble everything on hacking open the hangar stasis capsule to wake the "Ghost" inside, scavenge fuel and supplies in stealth, carry the survivor aboard the shuttle, and escape.

## Compatibility
- Combat Extended: Cloak armor and ranged EW emitter ranges are calibrated for CE.
- [The Dead Man's Switch - Synthetic - [NL]FA Retexture](https://steamcommunity.com/sharedfiles/filedetails/?id=3587353919): Automatically switches MG-KM "Ghost" to custom four-direction retextured faces and side-profile icon.
- [The Dead Man's Switch - Synthetic Facial Animation](https://steamcommunity.com/sharedfiles/filedetails/?id=3845260548): Automatically integrates Ghost into the animated facial rig with custom purple layered hair and dynamic purple eyebrows.
- Vehicles & Exosuits: Mobile Dragoon, Vehicle Framework
- Languages: English, Simplified Chinese

![Ghost Facial Retexture & Animation Compatibility](./compat-facial.png)

Field-test them yourself — thick armor won't save an enemy whose systems are already yours.

# FAQ

**Q: Why do early drones only affect mechanoids and sometimes hit my own units?**
A: First-generation drones only read mechanoid bands and lack friend-or-foe filtering. Research **Cooperative Identification** for IFF and **Brain-Machine Interface** to extend drone fields to organics.

**Q: Which actions do not break the Tactical Stealth Cloak?**
A: Besides moving, passing through doors, holding position, and aiming (cloak drops only at the moment you actually fire), **hacking work, Ghost's hack/lockpick, rescue carry, drone belt deployments, turret override emitters, and System Crash** are all silent and preserve cloak.

**Q: How do mechanoids reload their drone belts?**
A: While undrafted and idle, mechanoid wearers automatically fetch beacon drones to reload, or you can right-click a beacon drone stack to reload manually.

**Q: Is this compatible with Combat Extended (CE)?**
A: Yes — built-in Combat Extended compatibility is now included (covering Tactical Stealth Cloak armor, ranged EW emitter/drone deployment ranges, and MG-KM "Ghost" combat stats).

**Q: Does this support RimWorld 1.6 or the original DMS?**
A: No. It is built exclusively for **RimWorld 1.7** and **The Dead Man's Switch II**.
