using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FarmGuardMod.Modules;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace FarmGuardMod;

public sealed class ModEntry : Mod
{
    private ModConfig _config = new();
    private CompanionController _companion = null!;
    private HttpClient _http = null!;

    private readonly ConcurrentQueue<TurnResponse> _pendingResponses = new();
    private readonly List<string> _recentChat = new();
    private readonly HashSet<ChatMessage> _seenMessages = new();
    private bool _isRequestInFlight;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _companion = new CompanionController(Monitor, _config, PostCompanionChat, () => Helper.WriteConfig(_config));

        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.Content.AssetRequested += OnAssetRequested;
        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.DayEnding += OnDayEnding;
        helper.Events.GameLoop.Saving += OnSaving;
        helper.Events.GameLoop.Saved += OnSaved;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.Player.Warped += OnPlayerWarped;

        helper.ConsoleCommands.Add(
            "fg",
            "Send a message directly to FarmGuard AI companion. Usage: fg 帮我浇水",
            OnConsoleCommand);

        helper.ConsoleCommands.Add(
            "fgstatus",
            "Print live position, task, and pathfinding status of FarmGuard AI companion.",
            (_, _) => Monitor.Log(_companion.GetDebugStatusLine(), LogLevel.Info));

        Monitor.Log($"FarmGuard AI Companion loaded! BrainUrl={_config.BrainUrl}, DirectChat={_config.DirectChatEnabled}", LogLevel.Info);
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        var gmcm = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (gmcm == null)
            return;

        gmcm.Register(
            mod: ModManifest,
            reset: () => _config = new ModConfig(),
            save: () => Helper.WriteConfig(_config));

        gmcm.AddSectionTitle(ModManifest, () => "基础与外观");
        gmcm.AddTextOption(ModManifest, () => _config.CompanionName, v => _config.CompanionName = v, () => "AI 队友名字");
        gmcm.AddTextOption(ModManifest, () => _config.BrainUrl, v => _config.BrainUrl = v, () => "Python 大脑地址");
        gmcm.AddBoolOption(ModManifest, () => _config.UseHdSprite, v => _config.UseHdSprite = v, () => "启用高清日系像素小人");
        gmcm.AddNumberOption(ModManifest, () => _config.HdSpriteScale, v => _config.HdSpriteScale = v, () => "高清小人缩放比例", min: 0.6f, max: 1.5f, interval: 0.05f);
        gmcm.AddBoolOption(ModManifest, () => _config.DirectChatEnabled, v => _config.DirectChatEnabled = v, () => "聊天框直接打字触发（免前缀）");
        gmcm.AddTextOption(ModManifest, () => _config.ChatPrefix, v => _config.ChatPrefix = v, () => "前缀触发词（关闭直聊时生效）");
        gmcm.AddBoolOption(ModManifest, () => _config.MorningBriefEnabled, v => _config.MorningBriefEnabled = v, () => "每日晨报（生日/献祭/运势）");

        gmcm.AddSectionTitle(ModManifest, () => "农场自主托管");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoWorkEnabled, v => _companion.SetAutoWork(v), () => "自主干活总开关");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoClearDebris, v => _config.AutoClearDebris = v, () => "自动安全开荒（杂草/树枝/石头）");
        gmcm.AddNumberOption(ModManifest, () => _config.AutoClearRadius, v => _config.AutoClearRadius = v, () => "农舍周边开荒半径（格）", min: 10, max: 90, interval: 2);
        gmcm.AddBoolOption(ModManifest, () => _config.AutoAnimals, v => _config.AutoAnimals = v, () => "自动畜牧照料（摸动物/补草/收产）");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoMachines, v => _config.AutoMachines = v, () => "自动收加工机器成品");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoRefillMachines, v => _config.AutoRefillMachines = v, () => "按安全白名单自动补料");
        gmcm.AddBoolOption(ModManifest, () => _config.SkipHighQualityRefill, v => _config.SkipHighQualityRefill = v, () => "补料默认避开金星/紫星品质");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoBuildChestWhenFull, v => _config.AutoBuildChestWhenFull = v, () => "满箱自动扣 50 木材造新箱子");

        gmcm.AddSectionTitle(ModManifest, () => "陪玩、蓝鲸彩蛋与矿洞护航");
        gmcm.AddBoolOption(ModManifest, () => _config.FollowAcrossMaps, v => _companion.SetFollowAcrossMaps(v), () => "跨地图随行陪玩");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoForage, v => _config.AutoForage = v, () => "室外自动野外采集");
        gmcm.AddBoolOption(ModManifest, () => _config.AutoTrashCans, v => _config.AutoTrashCans = v, () => "防社死翻镇上垃圾桶");
        gmcm.AddBoolOption(ModManifest, () => _config.WhaleFishingBuff, v => _config.WhaleFishingBuff = v, () => "蓝鲸钓鱼超级加成与作弊彩蛋");
        gmcm.AddBoolOption(ModManifest, () => _config.MineCombatAssist, v => _config.MineCombatAssist = v, () => "矿洞协助打怪护航");
        gmcm.AddBoolOption(ModManifest, () => _config.RandomGiftsEnabled, v => _config.RandomGiftsEnabled = v, () => "随机掏宝扔地上 & 背对作弊彩蛋");
        gmcm.AddNumberOption(ModManifest, () => _config.MaxDailyGifts, v => _config.MaxDailyGifts = v, () => "每日随机礼物上限", min: 0, max: 15, interval: 1);
        gmcm.AddNumberOption(ModManifest, () => _config.MoveSpeed, v => _config.MoveSpeed = v, () => "移动速度", min: 2.0f, max: 6.0f, interval: 0.2f);

        gmcm.AddSectionTitle(ModManifest, () => "快捷键绑定");
        gmcm.AddKeybind(ModManifest, () => _config.SummonKey, v => _config.SummonKey = v, () => "召唤大肥鱼到身边");
        gmcm.AddKeybind(ModManifest, () => _config.ToggleChatKey, v => _config.ToggleChatKey = v, () => "切换直聊 / 前缀模式");
        gmcm.AddKeybind(ModManifest, () => _config.ToggleAutoWorkKey, v => _config.ToggleAutoWorkKey = v, () => "开关自主干活");
        gmcm.AddKeybind(ModManifest, () => _config.ToggleFollowMapKey, v => _config.ToggleFollowMapKey = v, () => "切换留守农场 / 跨图随行");

        Monitor.Log("Registered FarmGuard Chinese settings menu in GMCM!", LogLevel.Info);
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo("Characters/FarmGuard_DaFeiYu"))
        {
            e.LoadFromModFile<Texture2D>("assets/dafeiyu_sprite.png", AssetLoadPriority.Exclusive);
        }
        else if (e.NameWithoutLocale.IsEquivalentTo("Characters/FarmGuard_DaFeiYu_HD"))
        {
            e.LoadFromModFile<Texture2D>("assets/dafeiyu_hd_sprite.png", AssetLoadPriority.Exclusive);
        }
        else if (e.NameWithoutLocale.IsEquivalentTo("Portraits/FarmGuard_DaFeiYu")
                 || e.NameWithoutLocale.IsEquivalentTo("Portraits/FarmGuardCompanion"))
        {
            e.LoadFromModFile<Texture2D>("assets/dafeiyu_portrait.png", AssetLoadPriority.Exclusive);
        }
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        _seenMessages.Clear();
        SnapshotExistingChatMessages();
        _companion.SpawnOnFarm();
        CheckBrainHealthAsync();
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        ExplorationModule.ResetDaily();
        _companion.ResetDailyAutoWork();
        _companion.SpawnOnFarm();
        if (_config.MorningBriefEnabled)
        {
            MorningBriefData brief = MorningBriefModule.Build(Game1.getFarm());
            PostCompanionChat(brief.SummaryText);
            _companion.Speak($"早安！今天{brief.DayOfWeek}，运势：{brief.LuckText}");
        }
    }

    private void OnPlayerWarped(object? sender, WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer || !Context.IsWorldReady || Game1.eventUp)
            return;
        _companion.OnPlayerWarped(e.NewLocation);
    }

    private void OnDayEnding(object? sender, DayEndingEventArgs e)
    {
        _companion.DespawnFromFarm(flushBag: true);
    }

    private void OnSaving(object? sender, SavingEventArgs e)
    {
        // Keep save files 100% vanilla-clean
        _companion.DespawnFromFarm(flushBag: true);
    }

    private void OnSaved(object? sender, SavedEventArgs e)
    {
        if (Context.IsWorldReady)
            _companion.SpawnOnFarm();
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        _companion.DespawnFromFarm(flushBag: false);
        _seenMessages.Clear();
        _recentChat.Clear();
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        if (Game1.chatBox != null && Game1.chatBox.isActive())
            return;

        if (e.Button == _config.SummonKey)
        {
            _companion.SummonToPlayer();
            Game1.addHUDMessage(new HUDMessage($"{_config.CompanionName} 已来到你身边！", HUDMessage.newQuest_type));
        }
        else if (e.Button == _config.ToggleChatKey)
        {
            _config.DirectChatEnabled = !_config.DirectChatEnabled;
            Helper.WriteConfig(_config);
            string modeText = _config.DirectChatEnabled
                ? "已开启直接聊天模式（按 T 打字即对话）"
                : $"已切换前缀模式（需以 {_config.ChatPrefix} 开头）";
            Game1.addHUDMessage(new HUDMessage($"[FarmGuard] {modeText}", HUDMessage.newQuest_type));
        }
        else if (e.Button == _config.ToggleAutoWorkKey)
        {
            bool next = !_companion.IsAutoWorkActive;
            _companion.SetAutoWork(next);
            Helper.WriteConfig(_config);
            string autoText = next
                ? "已开启自主干活模式（自动浇水/收菜/畜牧/机器/开荒）"
                : "已暂停自主干活模式（仅听候你的指令）";
            Game1.addHUDMessage(new HUDMessage($"[{_config.CompanionName}] {autoText}", HUDMessage.newQuest_type));
        }
        else if (e.Button == _config.ToggleFollowMapKey)
        {
            bool next = !_config.FollowAcrossMaps;
            _companion.SetFollowAcrossMaps(next);
            Helper.WriteConfig(_config);
            string followText = next
                ? "已切换「随行陪玩模式」（跨地图跟着你采集/钓鱼/下矿！）"
                : "已切换「留守农场托管模式」（回农场专心干活！）";
            Game1.addHUDMessage(new HUDMessage($"[{_config.CompanionName}] {followText}", HUDMessage.newQuest_type));
        }
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        _companion.UpdateTicked();

        // Drain completed async responses on main game thread
        while (_pendingResponses.TryDequeue(out TurnResponse? resp))
        {
            ApplyBrainResponse(resp);
        }

        // Poll chatBox every 6 ticks (~10 times/sec) for new player chat messages & keep macOS IME anchored
        if (e.IsMultipleOf(6))
        {
            MacImeFix.UpdateIfActive();
            PollChatBox();
        }
    }

    private void OnConsoleCommand(string command, string[] args)
    {
        if (!Context.IsWorldReady)
        {
            Monitor.Log("Please load a save first.", LogLevel.Warn);
            return;
        }
        string text = string.Join(" ", args).Trim();
        if (string.IsNullOrEmpty(text))
        {
            Monitor.Log("Usage: fg <message>", LogLevel.Info);
            return;
        }
        DispatchPlayerUtterance(text);
    }

    private void SnapshotExistingChatMessages()
    {
        if (Game1.chatBox == null)
            return;
        try
        {
            var messages = Helper.Reflection.GetField<List<ChatMessage>>(Game1.chatBox, "messages").GetValue();
            if (messages != null)
            {
                foreach (var msg in messages)
                    _seenMessages.Add(msg);
            }
        }
        catch (Exception ex)
        {
            Monitor.Log($"Could not inspect chatBox.messages: {ex.Message}", LogLevel.Trace);
        }
    }

    private void PollChatBox()
    {
        if (Game1.chatBox == null)
            return;

        List<ChatMessage>? messages;
        try
        {
            messages = Helper.Reflection.GetField<List<ChatMessage>>(Game1.chatBox, "messages").GetValue();
        }
        catch
        {
            return;
        }

        if (messages == null || messages.Count == 0)
            return;

        foreach (ChatMessage msg in messages)
        {
            if (!_seenMessages.Add(msg))
                continue;

            string raw = string.Concat(msg.message.Select(s => s.message ?? "")).Trim();
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            // Ignore companion's own messages
            if (raw.StartsWith($"[{_config.CompanionName}]", StringComparison.Ordinal))
                continue;

            if (!TryExtractPlayerUtterance(raw, out string utterance))
                continue;

            if (!_config.DirectChatEnabled)
            {
                if (!utterance.StartsWith(_config.ChatPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                utterance = utterance[_config.ChatPrefix.Length..].Trim();
                if (string.IsNullOrWhiteSpace(utterance))
                    continue;
            }

            DispatchPlayerUtterance(utterance);
        }
    }

    private static bool TryExtractPlayerUtterance(string raw, out string utterance)
    {
        utterance = "";
        string playerName = Game1.player?.Name ?? "";
        if (string.IsNullOrWhiteSpace(playerName))
            return false;

        // Matches "PlayerName: hello" or "PlayerName：hello"
        string[] prefixes = { $"{playerName}:", $"{playerName}：" };
        foreach (string p in prefixes)
        {
            if (raw.StartsWith(p, StringComparison.Ordinal))
            {
                utterance = raw[p.Length..].Trim();
                return !string.IsNullOrWhiteSpace(utterance);
            }
        }
        return false;
    }

    private void DispatchPlayerUtterance(string utterance)
    {
        if (_isRequestInFlight)
        {
            PostCompanionChat("等我一下，我还在想刚才那句话呢~");
            return;
        }

        _isRequestInFlight = true;
        _recentChat.Add($"Player: {utterance}");
        if (_recentChat.Count > 16)
            _recentChat.RemoveAt(0);

        FarmStateSnapshot snapshot = WorldStateExtractor.Capture(_companion, _config, _recentChat);
        var reqObj = new TurnRequest { Utterance = utterance, State = snapshot };
        string jsonBody = JsonSerializer.Serialize(reqObj);
        string url = $"{_config.BrainUrl.TrimEnd('/')}/api/turn";

        _companion.Speak("嗯...我看看农场情况~");

        Task.Run(async () =>
        {
            try
            {
                using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                using HttpResponseMessage httpResp = await _http.PostAsync(url, content);
                string respText = await httpResp.Content.ReadAsStringAsync();

                TurnResponse? parsed = JsonSerializer.Deserialize<TurnResponse>(respText);
                if (parsed == null)
                {
                    _pendingResponses.Enqueue(new TurnResponse
                    {
                        Ok = false,
                        Reply = "大脑返回了空消息，请检查 Python 后台日志。"
                    });
                }
                else
                {
                    _pendingResponses.Enqueue(parsed);
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Brain HTTP request failed: {ex.Message}", LogLevel.Warn);
                _pendingResponses.Enqueue(new TurnResponse
                {
                    Ok = false,
                    Reply = "连不上 FarmGuard Python 大脑！请先双击启动大脑服务。"
                });
            }
            finally
            {
                _isRequestInFlight = false;
            }
        });
    }

    private void ApplyBrainResponse(TurnResponse resp)
    {
        string reply = string.IsNullOrWhiteSpace(resp.Reply) ? "收到！" : resp.Reply.Trim();
        _recentChat.Add($"{_config.CompanionName}: {reply}");
        if (_recentChat.Count > 16)
            _recentChat.RemoveAt(0);

        PostCompanionChat(reply);
        _companion.Speak(reply);

        if (resp.Ok && resp.Action != null)
        {
            _companion.ExecuteAction(resp.Action);
            if (resp.Trace != null)
            {
                Monitor.Log(
                    $"Action={resp.Action.Type} targets={resp.Action.Targets?.Count ?? 0} retried={resp.Trace.Retried} fallback={resp.Trace.FallbackUsed} latency={resp.Trace.TotalLatencyMs:F0}ms",
                    LogLevel.Debug);
            }
        }
    }

    private void PostCompanionChat(string text)
    {
        if (Game1.chatBox == null || string.IsNullOrWhiteSpace(text))
            return;

        Game1.chatBox.addMessage($"[{_config.CompanionName}] {text}", Color.LightGreen);
        // Mark our newly added chat message as seen so we never re-trigger on it
        SnapshotExistingChatMessages();
    }

    private void CheckBrainHealthAsync()
    {
        string url = $"{_config.BrainUrl.TrimEnd('/')}/health";
        Task.Run(async () =>
        {
            try
            {
                using HttpResponseMessage resp = await _http.GetAsync(url);
                if (resp.IsSuccessStatusCode)
                {
                    Monitor.Log("Connected to FarmGuard Python Brain successfully!", LogLevel.Info);
                    return;
                }
            }
            catch
            {
                // fall through
            }

            _pendingResponses.Enqueue(new TurnResponse
            {
                Ok = false,
                Reply = "提示：FarmGuard Python 大脑还没启动哦！双击「启动星露谷AI大脑.command」即可连上。"
            });
        });
    }
}
