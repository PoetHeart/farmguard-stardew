# 🐋 大肥鱼 · FarmGuard × Stardew Valley 1.6

> **把大语言模型接入真实《星露谷物语》1.6 的状态对齐 AI 联机队友 Mod（SMAPI 4.x + 零依赖 Python 后端）**

![Stardew Valley 1.6](https://img.shields.io/badge/Stardew%20Valley-1.6.15-4CAF50?style=flat-square)
![SMAPI 4.x](https://img.shields.io/badge/SMAPI-4.0%2B-2196F3?style=flat-square)
![C# .NET 6](https://img.shields.io/badge/Mod-C%23%20%2F%20.NET%206-512BD4?style=flat-square)
![Python Zero Deps](https://img.shields.io/badge/Brain-Python%20Stdlib%20(Zero%20Deps)-3776AB?style=flat-square)
![LLM OpenAI Compatible](https://img.shields.io/badge/LLM-DeepSeek%20%2F%20OpenAI%20Compatible-00A67E?style=flat-square)

<p align="center">
  <img src="FarmGuardMod/assets/dafeiyu_portrait.png" alt="大肥鱼像素对话立绘" width="128" />
  &nbsp;&nbsp;&nbsp;&nbsp;
  <img src="FarmGuardMod/assets/dafeiyu_hd_sprite.png" alt="大肥鱼高清日系像素四向行走图" width="220" />
</p>

**大肥鱼（FarmGuard）** 是一个能在正版《星露谷物语》1.6 里陪你一起种田、摸动物、收机器、逛镇子、钓鱼、下矿的 **AI 蓝鲸女仆队友**。

与直接让大模型自由发挥（容易编造不存在的道具、对已浇水地块空操作、答应作弊刷钻石）不同，本项目实现了 **FarmGuard 三阶段状态对齐管线**：
- **Stage 1（实时世界状态抓取）**：C# SMAPI Mod 实时读取真实农田、畜牧、机器、箱子、日历生日、献祭进度、商店营业时间、水域与矿洞状态；
- **Stage 2（LLM 动作与对话规划）**：通过 DeepSeek / 任意 OpenAI 兼容接口理解自然口语，规划结构化动作与角色回复；
- **Stage 3（确定性状态校验门控）**：在 Python 后端对照真实游戏账本逐项核验前置条件，拦截幻觉并自动触发 **1 次纠错重试 + 安全回退**。

---

## ✨ 核心特色

| 模块 | 能力亮点 | 游戏内体验 / 聊天示例 |
|---|---|---|
| 🌾 **农场托管 & 播种一条龙** | 无指令时自动巡检：**浇水 → 收菜 → 畜牧 → 收机器 → 存箱 → 安全开荒**；喊一句直接 **锄地 + 施肥 + 播种 + 浇水一条龙** | `F9` 开关自主干活；或喊 `把南边空地种满防风草`、`帮我开荒` |
| 📦 **满箱自动造箱** | 所有箱子装满时，核对真实木材 ≥ 50 后自动扣除 50 木材，在现有箱子旁随机空地敲出新箱子并存货（木头不够会诚实提醒） | 自动触发，零刷物作弊 |
| 🐄 **畜牧全套照料** | 进鸡舍/畜棚摸动物加好感+冒爱心、从筒仓补干草、捡鸡蛋/鸭毛/兔脚/松露、挤奶/剪羊毛并自动存箱 | 每日自动执行；或说 `去照料一下小动物` |
| 🍷 **加工机器 + 动态白名单** | 自动收小桶、罐头瓶、蛋黄酱机、奶酪机、熔炉、树液采集器、织布机、榨油机成品；默认按安全白名单避开金/紫星自动补料 | 聊天动态改白名单并持久化：`以后把上古水果也放小桶酿酒`、`不要自动加工草莓`、`允许加工金星作物`、`重置白名单` |
| 📅 **每日晨报 + 跑腿买种子** | 起床自动播报星期、运势、明日天气、**今日生日 NPC + 你箱子里现成的最爱礼物**、节日与献祭缺口；校验营业时间与真实金币代买种子 | 问 `玛妮今天开门吗？`、`献祭还差什么？`；喊 `帮我买20个防风草种子` |
| 🗺️ **跨地图随行 + 野外采集** | 按 `F10` 切换随行模式，陪你逛鹈鹕镇、海滩、煤矿森林、山区、沙漠、姜岛；自动捡野菜/贝壳、摇浆果灌木、**防社死翻垃圾桶**；活干完来你身边散步 | 按 `F10` 或说 `跟我出门`、`帮我采集` |
| 🎣 **蓝鲸钓鱼 + 钓鱼线浮标 + 诶嘿彩蛋** | 水边绘制真实弯曲鱼线与水面晃动浮标，享轻松爽感蓝鲸加成；**背对她会偷偷作弊掏宝/喷水，快速转身抓包触发连环蹦跳卖萌！** | 水边甩竿自动陪钓；背对她 1.2 秒后立刻转身抓包，或聊天拆穿 `你是不是作弊了！` |
| 🎁 **随机掏宝扔地上** | 干完活或陪你散步时偶尔蹦跳冒爱心，把咖啡/海货/晶球/神秘盒（2% 五彩碎片）真实抛到你脚边地上 | 自动触发，每日上限可在 GMCM 菜单调节 |
| ⛏️ **矿洞护航 + 蓝鲸水波剑气** | 下矿自动切层随行，帮挖矿石/宝石，打怪挥出**蓝色水波剑气特效**；低血/低体力时精准报出背包最高回血食物 | 开着随行（`F10`）直接下矿即可 |
| 🎨 **高清小人 + 2×2 多表情立绘 + GMCM** | 512×512 高清日系像素四向行走图 + 128×128 四表情对话立绘（微笑/元气/担心/害羞诶嘿）+ 支持 **Generic Mod Config Menu** 中文图形配置 | 右键大肥鱼看实时表情对话框；安装 GMCM 可直接鼠标改配置 |

---

## 🏗️ 系统架构

```mermaid
flowchart LR
    Game["星露谷 1.6 + SMAPI Mod (C#)"] -->|"POST /api/turn (Live JSON Snapshot)"| S1["Stage 1: 状态压缩摘要"]
    S1 --> S2["Stage 2: DeepSeek / OpenAI 兼容 LLM"]
    S2 --> S3["Stage 3: 确定性状态校验器\n(失败自动重试 1 次 + 安全回退)"]
    S3 -->|"已校验动作 + 最近邻路线 + 回复"| Exec["CompanionController 调度中心"]
    Exec --> M1["农场 / 畜牧 / 机器 / 满箱造箱"]
    Exec --> M2["晨报 / 献祭 / 跑腿买种子"]
    Exec --> M3["跨图随行 / 采集 / 蓝鲸钓鱼 / 矿洞护航"]
```

---

## 🚀 快速开始

### 方式 A：下载开箱即用安装包（推荐普通玩家，免装 .NET SDK）
1. 前往本仓库右侧 [**Releases**](https://github.com/PoetHeart/farmguard-stardew/releases) 下载最新 `FarmGuard-Stardew-v1.0.0.zip` 并解压；
2. 把解压出来的 `Mods/FarmGuardMod` 整个文件夹复制进你《星露谷物语》的 `Mods/` 目录；
3. 复制 `.env.example` 为 `.env` 并填入你的 DeepSeek / OpenAI 兼容 API Key；
4. 双击 `启动星露谷AI大脑.command`（macOS）或 `Start_FarmGuard_Brain.bat`（Windows），再从 Steam 启动《星露谷物语》（SMAPI）即可！

### 方式 B：从源码自行编译
- 正版《星露谷物语》**1.6+** 并已安装 **SMAPI 4.0+**
- **Python 3.9+**（大脑服务端**零第三方依赖**，无需 `pip install`）
- **.NET SDK 6.0+**（仅从源码编译 C# Mod 需要）

### 1. 配置 LLM API 密钥
复制模板文件并填入你的密钥（`.env` 已在 `.gitignore` 中忽略，切勿提交到仓库）：

```bash
cp .env.example .env
```

```env
OPENAI_API_KEY=your_api_key_here
OPENAI_BASE_URL=https://api.deepseek.com/v1
OPENAI_MODEL=deepseek-chat
FARMGUARD_PORT=8765
```

### 2. 编译并自动部署 SMAPI Mod
`FarmGuardMod.csproj` 集成了 `Pathoschild.Stardew.ModBuildConfig`，编译时会自动部署到星露谷的 `Mods/FarmGuardMod/` 目录：

```bash
cd FarmGuardMod
dotnet build -c Release
```

> Windows 用户或非默认 Steam 安装路径可在 `FarmGuardMod/FarmGuardMod.csproj` 中调整 `<GamePath>`（或删除该行让 ModBuildConfig 自动探测）。

### 3. 两步开玩
1. **启动 Python 大脑**：
   - macOS：直接双击 [启动星露谷AI大脑.command](启动星露谷AI大脑.command)
   - 终端通用：`python3 brain/server.py`
2. **启动《星露谷物语》**（SMAPI），读档进入农场，农舍门口就能看到 **大肥鱼**！

---

## ⌨️ 游戏内按键与常用指令

| 按键 / 命令 | 功能说明 |
|---|---|
| `T`（聊天框） | 默认直接打中文即可与大肥鱼对话（无需前缀） |
| `F7` | 一键召唤大肥鱼到你身边（支持跨地图） |
| `F8` | 切换「直接聊天模式」/「`@ai` 前缀模式」（和好友联机防误触） |
| `F9` | 一键开关「自主干活模式」 |
| `F10` | 一键切换「留守农场托管」/「随行出门陪玩」 |
| SMAPI 控制台 `fg <话>` | 直接从 SMAPI 终端给大肥鱼发指令测试 |

---

## ⚙️ 自定义配置与存档安全

首次启动游戏后，SMAPI 会在 `Mods/FarmGuardMod/config.json` 自动生成配置文件，支持精细调整：
- `CompanionName`：队友显示名（默认 `"大肥鱼"`）
- `UseHdSprite` / `HdSpriteScale`：高清像素小人开关与缩放比例（默认 `true` / `1.0`，设为 `false` 可切回 16×32 星露谷原版比例像素图）
- `AutoWorkEnabled` / `AutoAnimals` / `AutoMachines` / `AutoRefillMachines` / `AutoBuildChestWhenFull`
- `MachineWhitelistAllow` / `MachineWhitelistDeny` / `SkipHighQualityRefill`（也可直接在游戏里用聊天动态修改）
- `WhaleFishingBuff` / `MineCombatAssist` / `AutoTrashCans`

> **🛡️ 100% 存档安全承诺**：每次睡觉、存档或退回标题前（`DayEnding` / `Saving` / `ReturnedToTitle`），Mod 会自动把大肥鱼包内未存物品归还农场箱子或玩家背包，并从全地图彻底清理自定义 NPC 实例。**随时卸载 Mod 均不会影响或损坏原版存档。**

---

## 📁 目录结构

```text
farmguard-stardew/
├── brain/                        # 零依赖 Python FarmGuard 三阶段大脑 (HTTP :8765)
│   ├── server.py                 # HTTP 服务 + Stage 1-3 管线 + 1次重试回退
│   ├── world_state.py            # 实时状态压缩摘要 + 确定性校验与路线排序
│   ├── llm_client.py             # DeepSeek / OpenAI 兼容客户端 + 离线兜底
│   └── test_brain.py             # 16 项全模块状态校验单元测试
├── FarmGuardMod/                 # C# SMAPI 4.x Mod (.NET 6)
│   ├── ModEntry.cs               # SMAPI 事件、聊天监听、快捷键与自定义贴图加载
│   ├── CompanionController.cs    # 跨地图调度、BFS 寻路、防卡死、高清绘制与满箱造箱
│   ├── WorldStateExtractor.cs    # 星露谷 1.6 实时世界账本采集
│   ├── Modules/                  # 6 大功能扩展模块（畜牧/机器/晨报/跑腿/采集/蓝鲸钓鱼/矿洞）
│   └── assets/                   # 大肥鱼高清 512x512 行走图、16x32 复古图与 64x64 立绘
├── tools/                        # 像素图切帧去背与生成脚本
├── 启动星露谷AI大脑.command        # macOS 一键启动脚本
└── .env.example                  # API 配置模板
```

---

## 🧪 运行后端测试

```bash
python3 brain/test_brain.py
```
