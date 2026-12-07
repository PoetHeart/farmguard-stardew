![FarmGuard · 大肥鱼，星露谷的蓝鲸农场伙伴](docs/images/farmguard-banner.png)

# 大肥鱼 · 星露谷 AI 队友

早上想多留点时间钓鱼？把农场交给大肥鱼。她会给作物浇水、去鸡舍捡蛋、收走小桶里的酒。想带她一起出门，按 `F10` 就能结伴去海边或矿洞。你可以直接用中文跟她商量今天的安排，她会先看看田里种了什么、箱子里还剩什么，再动手干活。

**[下载安装包](https://github.com/PoetHeart/farmguard-stardew/releases/latest)**　·　[安装指南](#安装指南)　·　[按键速查](#按键速查)　·　[工作原理](#工作原理)

## 和大肥鱼过一天

| 什么时候 | 她能帮上什么忙 | 试着跟她说 |
| --- | --- | --- |
| ☀️ 起床看晨报 | 报运势、天气和生日，看看箱子里有没有寿星喜欢的礼物。 | 「献祭还差什么？」 |
| 🌱 下田干活 | 用现有种子锄地、施肥、播种、浇水，也能收获成熟作物。 | 「把南边空地种满防风草」 |
| 🐔 巡鸡舍和工坊 | 摸动物、添草料、收畜产，取走机器成品。可以指定哪些作物用来补料。 | 「以后把上古水果放小桶酿酒」 |
| 🛒 进镇补货 | 查商店营业时间，再按种子目录和你手里的金币代买。 | 「帮我买 20 个防风草种子」 |
| 🎣 去海边散步 | 沿路采集、在水边陪钓。甩竿后背过身，再突然回头，留意她的小动作。 | 「一起钓鱼」 |
| ⛏️ 下矿探险 | 跟着你换层，帮忙采矿、用水波剑气打怪，血量低时提醒你背包里有什么能吃。 | 「跟我出门」 |

<details>
<summary><strong>更多农场细节与角色互动</strong></summary>

- **箱子满了怎么办？** 自动造箱开启时，她会检查木材。材料够了就消耗 50 木材，在已有箱子附近找空位放新箱子。
- **想留着高品质作物？** 机器默认跳过金星和铱星原料。你也可以说「不要自动加工草莓」或「重置白名单」。
- **想看看她的表情？** 右键大肥鱼就能打开带表情立绘的对话框。干完活或散步时，她偶尔还会把小礼物丢在你脚边。

</details>

## 安装指南

准备好《星露谷物语》1.6、SMAPI 4.x 和 Python 3.9+。Python 服务只使用标准库。

1. **安装 Mod。** 从 [GitHub Releases](https://github.com/PoetHeart/farmguard-stardew/releases/latest) 下载发行版 ZIP 并解压。把里面的 `Mods/FarmGuardMod` 文件夹复制到游戏的 `Mods/` 目录。
2. **配置对话模型。** 在解压目录把 `.env.example` 复制为 `.env`，填入自己的 `OPENAI_API_KEY`。默认模板使用 DeepSeek。使用其他 OpenAI 兼容服务时，一并修改 `OPENAI_BASE_URL` 和 `OPENAI_MODEL`。
3. **启动本地服务。** 双击解压目录中的启动脚本，游玩时保持窗口开启。

   | macOS | Windows |
   | --- | --- |
   | `启动星露谷AI大脑.command` | `Start_FarmGuard_Brain.bat` |

4. **通过 SMAPI 启动游戏并读档。** 去农舍门口找大肥鱼，或按 `F7` 召唤她。按 `T` 打开聊天框，试着问一句「今天有什么农活？」

<details>
<summary><strong>从源码构建</strong></summary>

还需安装支持 .NET 6 目标框架的 .NET SDK。先在仓库根目录按上面的说明配置 `.env`。项目文件中的 `GamePath` 指向 macOS 默认 Steam 安装位置，其他安装位置请修改该路径，或移除该项以启用 ModBuildConfig 自动探测。

在仓库根目录运行以下命令。构建成功后，ModBuildConfig 会把 Mod 部署到游戏目录。

```sh
dotnet build FarmGuardMod/FarmGuardMod.csproj -c Release
python3 brain/server.py
```

Windows 可用 `python brain/server.py` 启动服务，然后通过 SMAPI 进入游戏。

</details>

## 按键速查

| 默认按键 | 用途 |
| --- | --- |
| `T` | 打开游戏聊天框，直接用中文和大肥鱼对话 |
| `F7` | 把大肥鱼召唤到身边 |
| `F8` | 切换直接聊天与 `@ai` 前缀模式，方便和其他玩家聊天 |
| `F9` | 开关自主干活 |
| `F10` | 切换留守农场与跨地图随行 |

也可以在 SMAPI 控制台输入 `fg 跟我出门` 来发送指令。

<details>
<summary><strong>调整外观、自动作业与随行设置</strong></summary>

首次运行后，可编辑 `Mods/FarmGuardMod/config.json`。安装 Generic Mod Config Menu 后，游戏内也有图形配置菜单。

| 想调整的内容 | 配置项 |
| --- | --- |
| 名字与高清小人 | `CompanionName`、`UseHdSprite`、`HdSpriteScale` |
| 自动照料与收纳 | `AutoWorkEnabled`、`AutoAnimals`、`AutoMachines`、`AutoBuildChestWhenFull` |
| 机器补料规则 | `AutoRefillMachines`、`MachineWhitelistAllow`、`MachineWhitelistDeny`、`SkipHighQualityRefill` |
| 出门随行 | `AutoTrashCans`、`WhaleFishingBuff`、`MineCombatAssist` |
| 每日礼物上限 | `MaxDailyGifts` |

</details>

## 工作原理

比如你说「帮我买 20 个防风草种子」，大肥鱼需要知道皮埃尔的店是否营业、有没有这种种子，以及你身上的金币够不够。这些信息来自当前游戏存档。

1. **读取世界状态。** C# Mod 采集作物、动物、机器、箱子与商店等状态，通过本地 HTTP 服务将快照交给 Python 后端。
2. **生成行动计划。** 后端把状态摘要和玩家的话交给对话模型，得到角色回复和结构化动作。未配置 API Key 时，可用内置离线规则处理部分指令。
3. **校验后执行。** 后端根据游戏快照检查动作的前置条件。校验失败时，把原因交回模型重试一次。第二次仍不通过，就返回原因并跳过该动作。

日结和保存时，Mod 会处理大肥鱼携带的物品并移除临时 NPC，保存完成后再把她放回农场。

**源码入口**　[游戏状态采集](FarmGuardMod/WorldStateExtractor.cs) · [队友行为](FarmGuardMod/CompanionController.cs) · [玩法模块](FarmGuardMod/Modules/) · [后端服务](brain/server.py) · [动作校验](brain/world_state.py)

在仓库根目录运行 `python3 brain/test_brain.py` 即可执行后端测试。
