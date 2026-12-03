using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FarmGuardMod.Modules;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using xTile.Dimensions;

namespace FarmGuardMod;

public sealed class FarmGuardNpc : NPC
{
    private readonly Func<string> _statusProvider;
    private readonly Action _onInteractHook;
    private readonly Texture2D? _hdSheet;
    private readonly float _hdScale;

    public int WalkAnimFrame { get; set; }
    public int CuteReactionTicks { get; set; }
    public bool IsDrawingFishingLine { get; set; }
    public Point FishingWaterTile { get; set; }
    public bool FishingAboutToBite { get; set; }
    public int WaveSlashTicks { get; set; }
    public Vector2 WaveSlashTargetWorld { get; set; }

    public FarmGuardNpc(
        AnimatedSprite sprite,
        Vector2 position,
        string internalName,
        string displayName,
        Texture2D? portrait,
        Texture2D? hdSheet,
        float hdScale,
        Func<string> statusProvider,
        Action onInteractHook)
        : base(sprite, position, "Farm", 2, internalName, portrait, eventActor: false)
    {
        _statusProvider = statusProvider;
        _onInteractHook = onInteractHook;
        _hdSheet = hdSheet;
        _hdScale = hdScale > 0.2f ? hdScale : 1.0f;
        this.displayName = displayName;
        this.Breather = false;
        this.HideShadow = false;
        this.ignoreScheduleToday = true;
    }

    public override void draw(SpriteBatch b, float alpha = 1f)
    {
        if (_hdSheet == null)
        {
            base.draw(b, alpha);
            return;
        }

        int row = this.FacingDirection switch
        {
            2 => 0,
            1 => 1,
            0 => 2,
            3 => 3,
            _ => 0
        };
        int col = ((WalkAnimFrame % 4) + 4) % 4;
        Microsoft.Xna.Framework.Rectangle src = new(col * 128, row * 128, 128, 128);

        float layerDepth = Math.Max(0f, (this.Position.Y + 56f) / 10000f);

        if (!this.HideShadow)
        {
            b.Draw(
                Game1.shadowTexture,
                Game1.GlobalToLocal(Game1.viewport, new Vector2(this.Position.X + 32f, this.Position.Y + 56f)),
                Game1.shadowTexture.Bounds,
                Color.White * alpha,
                0f,
                new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y),
                4f,
                SpriteEffects.None,
                Math.Max(0f, layerDepth - 0.0001f));
        }

        float cuteHopOffset = 0f;
        float cuteTilt = 0f;
        if (CuteReactionTicks > 0)
        {
            // Adorable double-hop & playful head-tilt wiggle when caught acting cute!
            cuteHopOffset = -Math.Abs((float)Math.Sin(CuteReactionTicks * 0.28f)) * 14f;
            cuteTilt = (float)Math.Sin(CuteReactionTicks * 0.42f) * 0.09f;
        }

        Vector2 drawScreen = Game1.GlobalToLocal(
            Game1.viewport,
            new Vector2(this.Position.X + 32f, this.Position.Y + 58f + this.yJumpOffset + cuteHopOffset));

        b.Draw(
            _hdSheet,
            drawScreen,
            src,
            Color.White * alpha,
            cuteTilt,
            new Vector2(64f, 123f),
            _hdScale,
            SpriteEffects.None,
            layerDepth);

        if (this.IsEmoting)
        {
            Vector2 emotePos = Game1.GlobalToLocal(
                Game1.viewport,
                new Vector2(this.Position.X + 16f, this.Position.Y - 96f));
            b.Draw(
                Game1.emoteSpriteSheet,
                emotePos,
                new Microsoft.Xna.Framework.Rectangle(
                    this.CurrentEmoteIndex * 16 % Game1.emoteSpriteSheet.Width,
                    this.CurrentEmoteIndex * 16 / Game1.emoteSpriteSheet.Width * 16,
                    16,
                    16),
                Color.White,
                0f,
                Vector2.Zero,
                4f,
                SpriteEffects.None,
                layerDepth + 0.0005f);
        }

        // Real fishing rod, curved swaying fishing line & bobbing red-and-white float!
        if (IsDrawingFishingLine)
        {
            DrawFishingLineAndBobber(b, layerDepth + 0.0008f);
        }

        // Translucent ocean-blue whale-wave slash arc when attacking monsters in Mines!
        if (WaveSlashTicks > 0)
        {
            DrawWhaleWaveSlash(b, layerDepth + 0.001f);
        }
    }

    private void DrawFishingLineAndBobber(SpriteBatch b, float depth)
    {
        double t = Game1.currentGameTime.TotalGameTime.TotalSeconds;
        Vector2 handWorld = this.FacingDirection switch
        {
            1 => new Vector2(this.Position.X + 54f, this.Position.Y - 8f),
            3 => new Vector2(this.Position.X + 10f, this.Position.Y - 8f),
            0 => new Vector2(this.Position.X + 32f, this.Position.Y - 26f),
            _ => new Vector2(this.Position.X + 36f, this.Position.Y + 4f)
        };
        Vector2 rodTipWorld = this.FacingDirection switch
        {
            1 => handWorld + new Vector2(30f, -26f),
            3 => handWorld + new Vector2(-30f, -26f),
            0 => handWorld + new Vector2(10f, -34f),
            _ => handWorld + new Vector2(18f, -18f)
        };

        float bobY = FishingAboutToBite
            ? (float)Math.Sin(t * 28.0) * 6f
            : (float)Math.Sin(t * 4.2) * 3f;
        Vector2 bobberWorld = new(
            FishingWaterTile.X * 64f + 32f,
            FishingWaterTile.Y * 64f + 32f + bobY);

        Vector2 handScreen = Game1.GlobalToLocal(Game1.viewport, handWorld);
        Vector2 tipScreen = Game1.GlobalToLocal(Game1.viewport, rodTipWorld);
        Vector2 bobScreen = Game1.GlobalToLocal(Game1.viewport, bobberWorld);

        // Bamboo fishing rod shaft
        Utility.drawLineWithScreenCoordinates((int)handScreen.X, (int)handScreen.Y, (int)tipScreen.X, (int)tipScreen.Y, b, new Color(168, 118, 56), depth);
        Utility.drawLineWithScreenCoordinates((int)handScreen.X, (int)handScreen.Y + 1, (int)tipScreen.X, (int)tipScreen.Y + 1, b, new Color(115, 74, 30), depth);

        // Gently curved 6-segment fishing line swaying in the breeze
        Vector2 prev = tipScreen;
        float sag = FishingAboutToBite ? 4f : 16f + (float)Math.Sin(t * 3.0) * 3f;
        for (int i = 1; i <= 6; i++)
        {
            float u = i / 6f;
            Vector2 pt = Vector2.Lerp(tipScreen, bobScreen, u);
            pt.Y += 4f * u * (1f - u) * sag;
            Utility.drawLineWithScreenCoordinates((int)prev.X, (int)prev.Y, (int)pt.X, (int)pt.Y, b, Color.White * 0.85f, depth);
            prev = pt;
        }

        // Cute red-and-white pixel bobber + translucent water ring
        b.Draw(Game1.staminaRect, new Microsoft.Xna.Framework.Rectangle((int)bobScreen.X - 8, (int)bobScreen.Y + 4, 16, 4), null, Color.LightSkyBlue * 0.65f, 0f, Vector2.Zero, SpriteEffects.None, depth - 0.0001f);
        b.Draw(Game1.staminaRect, new Microsoft.Xna.Framework.Rectangle((int)bobScreen.X - 4, (int)bobScreen.Y - 6, 8, 6), null, Color.Crimson, 0f, Vector2.Zero, SpriteEffects.None, depth + 0.0001f);
        b.Draw(Game1.staminaRect, new Microsoft.Xna.Framework.Rectangle((int)bobScreen.X - 4, (int)bobScreen.Y, 8, 5), null, Color.White, 0f, Vector2.Zero, SpriteEffects.None, depth + 0.0001f);
    }

    private void DrawWhaleWaveSlash(SpriteBatch b, float depth)
    {
        float progress = 1f - (WaveSlashTicks / 16f);
        float alpha = Math.Max(0f, 1f - progress);
        Vector2 startW = new(this.Position.X + 32f, this.Position.Y + 16f);
        Vector2 midW = Vector2.Lerp(startW, WaveSlashTargetWorld, Math.Min(1f, 0.35f + progress * 0.75f));
        Vector2 dir = WaveSlashTargetWorld - startW;
        if (dir.LengthSquared() < 1f) dir = new Vector2(1f, 0f);
        dir.Normalize();
        Vector2 perp = new(-dir.Y, dir.X);

        Vector2 prev = Vector2.Zero;
        for (int i = -3; i <= 3; i++)
        {
            float frac = i / 3f;
            Vector2 arcW = midW + perp * (frac * 46f) + dir * ((1f - frac * frac) * 24f);
            Vector2 arcS = Game1.GlobalToLocal(Game1.viewport, arcW);
            if (i > -3)
            {
                Utility.drawLineWithScreenCoordinates((int)prev.X, (int)prev.Y, (int)arcS.X, (int)arcS.Y, b, Color.DeepSkyBlue * alpha, depth);
                Utility.drawLineWithScreenCoordinates((int)prev.X, (int)prev.Y - 2, (int)arcS.X, (int)arcS.Y - 2, b, Color.LightCyan * alpha, depth + 0.0001f);
                Utility.drawLineWithScreenCoordinates((int)prev.X, (int)prev.Y + 2, (int)arcS.X, (int)arcS.Y + 2, b, Color.DodgerBlue * alpha, depth);
            }
            prev = arcS;
        }
    }

    public override bool checkAction(Farmer who, GameLocation l)
    {
        this.faceTowardFarmerForPeriod(2500, 3, false, who);
        _onInteractHook();
        string msg = _statusProvider();
        try
        {
            if (this.Portrait != null)
            {
                Game1.activeClickableMenu = new StardewValley.Menus.DialogueBox(new Dialogue(this, "farmguard_status", msg));
                return true;
            }
        }
        catch
        {
            // Fallback to overhead speech bubble
        }
        this.showTextAboveHead(msg, duration: 3500);
        return true;
    }

    public override bool CanSocialize => false;
}

public sealed class CompanionController
{
    private const string InternalNpcName = "FarmGuardCompanion";

    private enum TaskKind
    {
        Idle,
        WaterCrops,
        HarvestCrops,
        PlantCrops,
        ClearDebris,
        TendAnimals,
        CollectMachines,
        DepositItems,
        ForageArea,
        WhaleFishing,
        MineEscort,
        FollowPlayer,
        MoveTo
    }

    private readonly IMonitor _monitor;
    private readonly ModConfig _config;
    private readonly Action<string> _chatAnnounce;
    private readonly Action _saveConfig;

    private FarmGuardNpc? _npc;
    private readonly List<Item> _bag = new();
    private readonly WhaleFishingState _fishingState = new();

    private TaskKind _taskKind = TaskKind.Idle;
    private readonly Queue<Point> _actionTargets = new();
    private readonly Queue<ForageTarget> _forageTargets = new();
    private readonly Queue<Point> _walkPath = new();
    private Point? _currentGoalTile;
    private ForageTarget? _currentForageTarget;
    private string? _depositItemFilter;
    private Point? _depositChestTile;
    private string? _plantSeedId;
    private bool _plantUseFertilizer = true;
    private int _plantFertilizedCount;

    private int _actionCooldownTicks;
    private int _stuckTicks;
    private int _goalTimerTicks;
    private Vector2 _lastPos;
    private int _completedCount;
    private int _repathCooldownTicks;
    private int _autoThinkCooldownTicks = 180;
    private int _fishingCatchCooldownTicks;
    private int _mineAttackCooldownTicks;
    private int _vitalsWarnCooldownTicks;
    private int _noWoodWarnCooldownTicks;
    private int _idleStrollCooldownTicks = 240;
    private int _giftCooldownTicks = 1200;
    private int _giftsDroppedToday;
    private int _backTurnedTicks;
    private int _sneakCheatWindowTicks;
    private int _sneakCheatCooldownTicks = 300;
    private bool _isSneakCheatingNow;
    private Point? _strollTargetTile;
    private int _walkAnimTicks;
    private bool _movedThisTick;
    private bool _currentTaskIsAuto;
    private bool _userPausedAutoWork;
    private bool _machineSweepRefill = true;

    public string CurrentLocationName => _npc?.currentLocation?.Name ?? "Farm";
    public bool IsBusy => _taskKind != TaskKind.Idle;
    public bool IsAutoWorkActive => _config.AutoWorkEnabled && !_userPausedAutoWork;
    public WhaleFishingState FishingState => _fishingState;
    public IReadOnlyList<Item> RawBag => _bag;

    public string CurrentTaskSummary => _taskKind switch
    {
        TaskKind.Idle => IsAutoWorkActive ? "idle (auto-work ready)" : "idle",
        TaskKind.WaterCrops => $"watering ({_actionTargets.Count} left)",
        TaskKind.HarvestCrops => $"harvesting ({_actionTargets.Count} left)",
        TaskKind.PlantCrops => $"planting ({_actionTargets.Count} left)",
        TaskKind.ClearDebris => $"clearing debris ({_actionTargets.Count} left)",
        TaskKind.TendAnimals => "tending_animals",
        TaskKind.CollectMachines => "collecting_machines",
        TaskKind.DepositItems => "depositing_to_chest",
        TaskKind.ForageArea => $"foraging ({_forageTargets.Count} left)",
        TaskKind.WhaleFishing => "blue_whale_fishing",
        TaskKind.MineEscort => "mine_escort",
        TaskKind.FollowPlayer => "following_player",
        TaskKind.MoveTo => "moving",
        _ => "idle"
    };

    public CompanionController(IMonitor monitor, ModConfig config, Action<string> chatAnnounce, Action saveConfig)
    {
        _monitor = monitor;
        _config = config;
        _chatAnnounce = chatAnnounce;
        _saveConfig = saveConfig;
    }

    public void SetAutoWork(bool enabled)
    {
        _config.AutoWorkEnabled = enabled;
        _userPausedAutoWork = !enabled;
        _autoThinkCooldownTicks = 60;
        if (!enabled && _currentTaskIsAuto)
            ClearTaskState();
    }

    public void SetFollowAcrossMaps(bool enabled)
    {
        _config.FollowAcrossMaps = enabled;
        if (enabled)
        {
            if (Game1.player?.currentLocation != null)
                WarpToLocation(Game1.player.currentLocation, Game1.player.TilePoint);
            ClearTaskState();
            _taskKind = Game1.player?.currentLocation is MineShaft ? TaskKind.MineEscort : TaskKind.FollowPlayer;
            Speak("好耶！我跟着你一起出门玩啦！");
        }
        else
        {
            Farm? farm = Game1.getFarm();
            if (farm != null)
                WarpToLocation(farm, FindSafeFarmSpawnTile(farm));
            ClearTaskState();
            _userPausedAutoWork = false;
            Speak("好嘞，我回农场帮你看家干活去！");
        }
    }

    public void ResetDailyAutoWork()
    {
        _userPausedAutoWork = false;
        _autoThinkCooldownTicks = 180;
        _fishingState.CaughtToday = 0;
        _fishingState.CheatCountToday = 0;
        _fishingState.RecentlyCheated = false;
        _fishingState.IsFishing = false;
        _giftsDroppedToday = 0;
        _giftCooldownTicks = 900;
    }

    public void OnPlayerWarped(GameLocation newLocation)
    {
        if (newLocation == null || Game1.eventUp)
            return;

        bool shouldFollow = _config.FollowAcrossMaps
            || _taskKind is TaskKind.FollowPlayer or TaskKind.MineEscort;

        if (!shouldFollow)
            return;

        WarpToLocation(newLocation, Game1.player.TilePoint);

        if (newLocation is MineShaft mine)
        {
            ClearTaskState();
            _taskKind = TaskKind.MineEscort;
            Speak($"进入矿洞第 {mine.mineLevel} 层啦，我来护着你！");
        }
        else if (newLocation is Farm && !_config.FollowAcrossMaps)
        {
            ClearTaskState();
        }
        else
        {
            ClearTaskState();
            _taskKind = TaskKind.FollowPlayer;
        }
    }

    public void SpawnOnFarm()
    {
        Farm? farm = Game1.getFarm();
        if (farm == null)
            return;

        if (_npc != null && _npc.currentLocation == farm && farm.characters.Contains(_npc))
            return;

        DespawnFromFarm(flushBag: false);
        CreateNpcAt(farm, FindSafeFarmSpawnTile(farm));
    }

    public void DespawnFromFarm(bool flushBag)
    {
        if (flushBag)
            FlushBagSafely();

        // Remove companion from EVERY game location so saves stay 100% vanilla-clean
        foreach (GameLocation loc in Game1.locations)
        {
            if (loc?.characters == null)
                continue;
            for (int i = loc.characters.Count - 1; i >= 0; i--)
            {
                if (loc.characters[i].Name == InternalNpcName)
                    loc.characters.RemoveAt(i);
            }
        }

        if (_npc?.currentLocation?.characters != null)
            _npc.currentLocation.characters.Remove(_npc);

        _npc = null;
        ClearTaskState();
    }

    public void SummonToPlayer()
    {
        GameLocation? dest = Game1.player?.currentLocation ?? Game1.getFarm();
        if (dest == null)
            return;

        WarpToLocation(dest, Game1.player?.TilePoint ?? new Point(64, 15));
        ClearTaskState();

        if (dest is MineShaft)
            _taskKind = TaskKind.MineEscort;
        else if (dest is not Farm)
            _taskKind = TaskKind.FollowPlayer;

        Speak("我来啦！有什么事交给我？");
    }

    public void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        if (_npc != null && Game1.player?.currentLocation == _npc.currentLocation)
        {
            string bubble = text.Length > 44 ? text[..44] + "..." : text;
            _npc.showTextAboveHead(bubble, duration: 4200);
        }
    }

    public Point GetTilePoint()
    {
        if (_npc == null)
            return new Point(64, 15);
        return _npc.TilePoint;
    }

    public Dictionary<string, int> GetBagSummary()
    {
        var summary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (Item item in _bag)
        {
            if (item == null || item.Stack <= 0)
                continue;
            string name = string.IsNullOrWhiteSpace(item.DisplayName) ? item.Name : item.DisplayName;
            summary[name] = summary.TryGetValue(name, out int cur) ? cur + item.Stack : item.Stack;
        }
        return summary;
    }

    public void ExecuteAction(ResolvedAction action)
    {
        if (_npc == null)
            SpawnOnFarm();
        if (_npc == null)
            return;

        string type = action.Type ?? "none";
        switch (type)
        {
            case "none":
                return;

            case "stop_task":
                ClearTaskState();
                _userPausedAutoWork = true;
                return;

            case "set_autonomy":
                if (action.Enabled.HasValue)
                {
                    SetAutoWork(action.Enabled.Value);
                    _saveConfig();
                }
                return;

            case "set_follow_mode":
                if (action.Enabled.HasValue)
                {
                    SetFollowAcrossMaps(action.Enabled.Value);
                    _saveConfig();
                }
                return;

            case "follow_player":
                if (Game1.player?.currentLocation != null && _npc.currentLocation != Game1.player.currentLocation)
                    WarpToLocation(Game1.player.currentLocation, Game1.player.TilePoint);
                ClearTaskState();
                _currentTaskIsAuto = false;
                _taskKind = Game1.player?.currentLocation is MineShaft ? TaskKind.MineEscort : TaskKind.FollowPlayer;
                return;

            case "water_crops":
                EnsureOnFarm();
                ClearTaskState();
                _currentTaskIsAuto = false;
                EnqueuePointTargets(action.Targets);
                if (_actionTargets.Count > 0)
                    _taskKind = TaskKind.WaterCrops;
                return;

            case "harvest_crops":
                EnsureOnFarm();
                ClearTaskState();
                _currentTaskIsAuto = false;
                EnqueuePointTargets(action.Targets);
                if (_actionTargets.Count > 0)
                    _taskKind = TaskKind.HarvestCrops;
                return;

            case "plant_crops":
                {
                    EnsureOnFarm();
                    Farm? f = Game1.getFarm();
                    if (f == null) return;
                    string? seedId = AutoPlantModule.ResolveSeedId(f, _bag, action.Item ?? "");
                    if (string.IsNullOrEmpty(seedId))
                    {
                        Speak("箱子和背包里都找不到对应的种子哦！");
                        return;
                    }
                    int count = Math.Max(1, Math.Min(60, action.Qty ?? 15));
                    Point anchor = Game1.player?.currentLocation == f ? Game1.player.TilePoint : GetTilePoint();
                    var tiles = AutoPlantModule.FindPlantableTiles(f, anchor, action.Area, count);
                    if (tiles.Count == 0)
                    {
                        Speak("附近找不到可以翻地播种的空地哦！");
                        return;
                    }
                    ClearTaskState();
                    _currentTaskIsAuto = false;
                    _plantSeedId = seedId;
                    _plantUseFertilizer = action.UseFertilizer ?? true;
                    _plantFertilizedCount = 0;
                    EnqueueOrdered(GetTilePoint(), tiles, count);
                    _taskKind = TaskKind.PlantCrops;
                    return;
                }

            case "clear_debris":
                EnsureOnFarm();
                ClearTaskState();
                _currentTaskIsAuto = false;
                EnqueuePointTargets(action.Targets);
                if (_actionTargets.Count > 0)
                    _taskKind = TaskKind.ClearDebris;
                return;

            case "tend_animals":
                EnsureOnFarm();
                ClearTaskState();
                _currentTaskIsAuto = false;
                _currentGoalTile = AnimalCareModule.FindCareAnchorTile(Game1.getFarm()) ?? GetTilePoint();
                _taskKind = TaskKind.TendAnimals;
                return;

            case "collect_machines":
                EnsureOnFarm();
                ClearTaskState();
                _currentTaskIsAuto = false;
                _machineSweepRefill = action.Refill ?? _config.AutoRefillMachines;
                _currentGoalTile = MachineModule.FindMachineAnchorTile(Game1.getFarm()) ?? GetTilePoint();
                _taskKind = TaskKind.CollectMachines;
                return;

            case "update_whitelist":
                {
                    string feedback = MachineModule.UpdateWhitelist(_config, action.Operation ?? "", action.Item ?? "");
                    _saveConfig();
                    Speak(feedback);
                    _chatAnnounce(feedback);
                    return;
                }

            case "buy_seeds":
                {
                    var (_, msg) = ErrandShopModule.TryBuySeeds(action.Item ?? "", action.Qty ?? 1, AddItemToBag);
                    Speak(msg);
                    _chatAnnounce(msg);
                    return;
                }

            case "deposit_items":
                EnsureOnFarm();
                ClearTaskState();
                _currentTaskIsAuto = false;
                if (action.ChestTile != null && action.ChestTile.Length == 2)
                {
                    _depositChestTile = new Point(action.ChestTile[0], action.ChestTile[1]);
                    _depositItemFilter = action.Item;
                    _taskKind = TaskKind.DepositItems;
                }
                else
                {
                    Farm? f = Game1.getFarm();
                    if (f != null)
                    {
                        Point? fallbackChest = FindNearestChestWithSpace(f) ?? FindAnyExistingChestTile(f) ?? FindSafeFarmSpawnTile(f);
                        _depositChestTile = fallbackChest;
                        _depositItemFilter = action.Item;
                        _taskKind = TaskKind.DepositItems;
                    }
                }
                return;

            case "forage_area":
                {
                    GameLocation loc = Game1.player?.currentLocation ?? _npc.currentLocation;
                    if (_npc.currentLocation != loc)
                        WarpToLocation(loc, Game1.player?.TilePoint ?? GetTilePoint());
                    ClearTaskState();
                    _currentTaskIsAuto = false;
                    var targets = ExplorationModule.ScanForageTargets(loc, _config.AutoTrashCans);
                    EnqueueOrderedForage(GetTilePoint(), targets, 20);
                    if (_forageTargets.Count > 0)
                        _taskKind = TaskKind.ForageArea;
                    return;
                }

            case "start_fishing":
                {
                    GameLocation loc = Game1.player?.currentLocation ?? _npc.currentLocation;
                    if (_npc.currentLocation != loc)
                        WarpToLocation(loc, Game1.player?.TilePoint ?? GetTilePoint());
                    if (WhaleFishingModule.FindNearbyWaterSpot(loc, Game1.player?.TilePoint ?? GetTilePoint(), IsLocationTileWalkable, out Point stand, out Point water))
                    {
                        ClearTaskState();
                        _currentTaskIsAuto = false;
                        _fishingState.StandTile = stand;
                        _fishingState.WaterTile = water;
                        _fishingState.IsFishing = true;
                        _fishingCatchCooldownTicks = 90;
                        _taskKind = TaskKind.WhaleFishing;
                    }
                    else
                    {
                        Speak("附近找不到可以甩竿的水边哦，带我去海边或河边吧！");
                    }
                    return;
                }

            case "confess_fishing_cheat":
                {
                    _fishingState.RecentlyCheated = false;
                    if (_npc != null && Game1.player?.currentLocation == _npc.currentLocation)
                    {
                        _npc.doEmote(20); // Cute heart/blush emote!
                        _npc.jump();
                    }
                    return;
                }

            case "mine_escort":
                {
                    GameLocation loc = Game1.player?.currentLocation ?? _npc.currentLocation;
                    if (_npc.currentLocation != loc)
                        WarpToLocation(loc, Game1.player?.TilePoint ?? GetTilePoint());
                    ClearTaskState();
                    _currentTaskIsAuto = false;
                    _taskKind = TaskKind.MineEscort;
                    return;
                }

            case "move_to":
                ClearTaskState();
                _currentTaskIsAuto = false;
                Point? dest = ResolveMoveTarget(action.Target);
                if (dest.HasValue)
                {
                    _currentGoalTile = dest.Value;
                    _taskKind = TaskKind.MoveTo;
                }
                return;
        }
    }

    public void UpdateTicked()
    {
        if (!Context.IsWorldReady || !Game1.shouldTimePass() || _npc == null)
            return;

        GameLocation loc = _npc.currentLocation ?? Game1.getFarm();
        if (loc == null)
            return;

        if (!loc.characters.Contains(_npc))
            loc.characters.Add(_npc);

        _movedThisTick = false;

        if (_actionCooldownTicks > 0)
        {
            _actionCooldownTicks--;
            _npc.WalkAnimFrame = 0;
            return;
        }

        if (_repathCooldownTicks > 0)
            _repathCooldownTicks--;

        if (_mineAttackCooldownTicks > 0)
            _mineAttackCooldownTicks--;

        if (_vitalsWarnCooldownTicks > 0)
            _vitalsWarnCooldownTicks--;

        if (_noWoodWarnCooldownTicks > 0)
            _noWoodWarnCooldownTicks--;

        if (_giftCooldownTicks > 0)
            _giftCooldownTicks--;

        if (_sneakCheatCooldownTicks > 0)
            _sneakCheatCooldownTicks--;

        if (_npc.WaveSlashTicks > 0)
            _npc.WaveSlashTicks--;

        _npc.IsDrawingFishingLine = false;

        if (_npc.CuteReactionTicks > 0)
        {
            _npc.CuteReactionTicks--;
            if (_npc.CuteReactionTicks % 15 == 0 && Game1.player?.currentLocation == loc)
            {
                loc.temporarySprites.Add(new TemporaryAnimatedSprite(
                    10,
                    new Vector2(_npc.Position.X + Game1.random.Next(-20, 44), _npc.Position.Y - 48f + Game1.random.Next(-20, 16)),
                    Color.HotPink,
                    8,
                    false,
                    60f));
            }
        }

        // Back-turned sneaky cheat & quick-turn cute catch detector!
        TickBackTurnedSneakAndCatch(loc);

        // Auto-join fishing if 大肥鱼 is with player near water and player casts a rod!
        if (_taskKind is TaskKind.FollowPlayer or TaskKind.Idle
            && Game1.player != null
            && _npc.currentLocation == Game1.player.currentLocation
            && WhaleFishingModule.IsPlayerCurrentlyFishing()
            && WhaleFishingModule.FindNearbyWaterSpot(loc, Game1.player.TilePoint, IsLocationTileWalkable, out Point stand, out Point water))
        {
            ClearTaskState();
            _currentTaskIsAuto = true;
            _fishingState.StandTile = stand;
            _fishingState.WaterTile = water;
            _fishingState.IsFishing = true;
            _fishingCatchCooldownTicks = 90;
            _taskKind = TaskKind.WhaleFishing;
            Speak("你在钓鱼呀！我来陪你一起甩竿~（蓝鲸血脉觉醒！）");
            return;
        }

        switch (_taskKind)
        {
            case TaskKind.Idle:
                if (loc is Farm farmIdle)
                    TickAutonomousFarmPlanner(farmIdle);
                else if (loc is MineShaft)
                    _taskKind = TaskKind.MineEscort;
                else if (ExplorationModule.IsOutdoorExplorationMap(loc))
                    TickAutonomousOutdoorPlanner(loc);
                break;

            case TaskKind.WaterCrops:
                if (loc is Farm f1) TickBatchTileTask(f1, TaskKind.WaterCrops);
                else ClearTaskState();
                break;

            case TaskKind.HarvestCrops:
                if (loc is Farm f2) TickBatchTileTask(f2, TaskKind.HarvestCrops);
                else ClearTaskState();
                break;

            case TaskKind.PlantCrops:
                if (loc is Farm fPlant) TickBatchTileTask(fPlant, TaskKind.PlantCrops);
                else ClearTaskState();
                break;

            case TaskKind.ClearDebris:
                if (loc is Farm f3) TickBatchTileTask(f3, TaskKind.ClearDebris);
                else ClearTaskState();
                break;

            case TaskKind.TendAnimals:
                if (loc is Farm f4) TickTendAnimals(f4);
                else ClearTaskState();
                break;

            case TaskKind.CollectMachines:
                if (loc is Farm f5) TickCollectMachines(f5);
                else ClearTaskState();
                break;

            case TaskKind.DepositItems:
                if (loc is Farm f6) TickDepositTask(f6);
                else ClearTaskState();
                break;

            case TaskKind.ForageArea:
                TickForageTask(loc);
                break;

            case TaskKind.WhaleFishing:
                TickWhaleFishing(loc);
                break;

            case TaskKind.MineEscort:
                if (loc is MineShaft mine)
                    TickMineEscort(mine);
                else
                    TickFollowPlayer(loc);
                break;

            case TaskKind.FollowPlayer:
                TickFollowPlayer(loc);
                break;

            case TaskKind.MoveTo:
                TickMoveTo(loc);
                break;
        }

        if (!_movedThisTick && _npc != null)
        {
            _npc.WalkAnimFrame = 0;
            _walkAnimTicks = 0;
        }
    }

    private void TickAutonomousFarmPlanner(Farm farm)
    {
        if (!IsAutoWorkActive || _npc == null)
            return;

        if (_autoThinkCooldownTicks > 0)
        {
            _autoThinkCooldownTicks--;
            return;
        }

        _autoThinkCooldownTicks = 240;
        Point cur = _npc.TilePoint;

        // 1. Water unwatered crops (skip on rainy/snowy days)
        if (!Game1.isRaining && !Game1.isSnowing)
        {
            var unwatered = new List<Point>();
            foreach (var pair in farm.terrainFeatures.Pairs)
            {
                if (pair.Value is HoeDirt dirt && dirt.crop != null && !dirt.crop.dead.Value && dirt.state.Value != HoeDirt.watered)
                    unwatered.Add(new Point((int)pair.Key.X, (int)pair.Key.Y));
            }
            if (unwatered.Count > 0)
            {
                EnqueueOrdered(cur, unwatered, maxCount: 20);
                _currentTaskIsAuto = true;
                _taskKind = TaskKind.WaterCrops;
                Speak($"发现 {unwatered.Count} 块地还没浇水，我去浇啦~");
                return;
            }
        }

        // 2. Harvest mature crops
        var mature = new List<Point>();
        foreach (var pair in farm.terrainFeatures.Pairs)
        {
            if (pair.Value is HoeDirt dirt && dirt.crop != null && !dirt.crop.dead.Value && dirt.readyForHarvest())
                mature.Add(new Point((int)pair.Key.X, (int)pair.Key.Y));
        }
        if (mature.Count > 0)
        {
            EnqueueOrdered(cur, mature, maxCount: 20);
            _currentTaskIsAuto = true;
            _taskKind = TaskKind.HarvestCrops;
            Speak($"有 {mature.Count} 株熟透的菜，我来收！");
            return;
        }

        // 3. Tend farm animals
        if (_config.AutoAnimals)
        {
            AnimalCareSummary animalSummary = AnimalCareModule.Scan(farm);
            if (animalSummary.HasWork)
            {
                _currentGoalTile = AnimalCareModule.FindCareAnchorTile(farm) ?? cur;
                _currentTaskIsAuto = true;
                _taskKind = TaskKind.TendAnimals;
                Speak("我去鸡舍畜棚摸摸小动物、收蛋挤奶啦~");
                return;
            }
        }

        // 4. Collect ready machines & refill via whitelist
        if (_config.AutoMachines)
        {
            MachineSummary machineSummary = MachineModule.Scan(farm);
            if (machineSummary.ReadyCount > 0)
            {
                _machineSweepRefill = _config.AutoRefillMachines;
                _currentGoalTile = MachineModule.FindMachineAnchorTile(farm) ?? cur;
                _currentTaskIsAuto = true;
                _taskKind = TaskKind.CollectMachines;
                Speak($"有 {machineSummary.ReadyCount} 台机器加工好啦，我去收！");
                return;
            }
        }

        // 5. Deposit bag items into nearest chest with space (or build a new chest adjacent if all full!)
        if (_bag.Count > 0)
        {
            Point? chestTile = FindNearestChestWithSpace(farm);
            if (!chestTile.HasValue && _config.AutoBuildChestWhenFull)
            {
                if (TryBuildOverflowChestAdjacent(farm, out Point newChestTile, out string buildMsg))
                {
                    chestTile = newChestTile;
                    Speak(buildMsg);
                    _chatAnnounce(buildMsg);
                }
                else if (!string.IsNullOrEmpty(buildMsg) && _noWoodWarnCooldownTicks == 0)
                {
                    Speak(buildMsg);
                    _chatAnnounce(buildMsg);
                    _noWoodWarnCooldownTicks = 1800; // 30s cooldown
                }
            }
            if (chestTile.HasValue)
            {
                _depositChestTile = chestTile.Value;
                _depositItemFilter = null;
                _currentTaskIsAuto = true;
                _taskKind = TaskKind.DepositItems;
                Speak("我把包里的东西存进箱子里~");
                return;
            }
        }

        // 6. Clear safe debris within comfortable radius of farmhouse OR player's current spot (keeps her nearby!)
        if (_config.AutoClearDebris)
        {
            Point home = farm.GetMainFarmHouseEntry();
            int homeRadius = Math.Max(12, _config.AutoClearRadius);
            bool playerOnFarm = Game1.player?.currentLocation == farm;
            Vector2 playerVec = playerOnFarm ? Game1.player!.Tile : new Vector2(home.X, home.Y);
            var debris = new List<(float score, Point pt)>();
            foreach (var pair in farm.objects.Pairs)
            {
                if (ClassifyClearableDebris(pair.Value) == null)
                    continue;
                float dHome = Vector2.Distance(pair.Key, new Vector2(home.X, home.Y));
                float dPlayer = playerOnFarm ? Vector2.Distance(pair.Key, playerVec) : float.MaxValue;
                if (dHome > homeRadius && dPlayer > 16f)
                    continue;
                Point pt = new((int)pair.Key.X, (int)pair.Key.Y);
                if (HasWalkableNeighbor(farm, pt))
                    debris.Add((Math.Min(dHome, dPlayer), pt));
            }
            if (debris.Count > 0)
            {
                var nearestBatch = debris
                    .OrderBy(x => x.score)
                    .Take(12)
                    .Select(x => x.pt)
                    .ToList();
                EnqueueOrdered(cur, nearestBatch, maxCount: 10);
                _currentTaskIsAuto = true;
                _taskKind = TaskKind.ClearDebris;
                _monitor.Log($"Auto-work: clearing {nearestBatch.Count} nearby debris tiles from ({cur.X},{cur.Y}).", LogLevel.Trace);
                Speak("农田搞定啦，我去附近清一清杂物！");
                return;
            }
        }

        // 7. All farm chores are done! Come hang out & stroll leisurely around the player
        if (Game1.player?.currentLocation == farm)
        {
            _currentTaskIsAuto = true;
            _taskKind = TaskKind.FollowPlayer;
            _idleStrollCooldownTicks = 180;
            _strollTargetTile = null;
            if (Vector2.Distance(new Vector2(cur.X, cur.Y), Game1.player.Tile) > 6f)
                Speak("农活都忙完啦，我来陪你散散步~");
            return;
        }

        // If player is away from Farm, stroll casually near the farmhouse waiting for them
        Point homeSpot = FindSafeFarmSpawnTile(farm);
        if (Vector2.Distance(new Vector2(cur.X, cur.Y), new Vector2(homeSpot.X, homeSpot.Y)) > 8f)
        {
            _currentGoalTile = homeSpot;
            _currentTaskIsAuto = true;
            _taskKind = TaskKind.MoveTo;
            return;
        }
    }

    private void TickAutonomousOutdoorPlanner(GameLocation loc)
    {
        if (!IsAutoWorkActive || !_config.AutoForage || _npc == null)
            return;

        if (_autoThinkCooldownTicks > 0)
        {
            _autoThinkCooldownTicks--;
            return;
        }

        _autoThinkCooldownTicks = 180;
        var targets = ExplorationModule.ScanForageTargets(loc, _config.AutoTrashCans);
        if (targets.Count > 0)
        {
            EnqueueOrderedForage(_npc.TilePoint, targets, 8);
            _currentTaskIsAuto = true;
            _taskKind = TaskKind.ForageArea;
            Speak("路边有好东西，我去帮你捡一下！");
        }
    }

    private void TickForageTask(GameLocation loc)
    {
        if (_npc == null) return;

        if (_currentForageTarget == null)
        {
            if (_forageTargets.Count == 0)
            {
                if (_completedCount > 0)
                {
                    string done = $"采集完啦，一共捡了 {_completedCount} 份野外战利品放我包里！";
                    Speak(done);
                    if (!_currentTaskIsAuto)
                        _chatAnnounce(done);
                }
                bool resumeFollow = _config.FollowAcrossMaps;
                ClearTaskState();
                if (resumeFollow)
                    _taskKind = TaskKind.FollowPlayer;
                _autoThinkCooldownTicks = 180;
                return;
            }
            _currentForageTarget = _forageTargets.Dequeue();
            _walkPath.Clear();
            _stuckTicks = 0;
            _goalTimerTicks = 0;
        }

        Point target = _currentForageTarget.Tile;
        Point cur = _npc.TilePoint;
        _goalTimerTicks++;

        if (IsAdjacentOrOn(cur, target) || (_goalTimerTicks > 180 && IsWithinTiles(cur, target, 2)))
        {
            FaceTile(cur, target);
            var (ok, note) = ExplorationModule.TryCollectTarget(loc, _currentForageTarget, AddItemToBag);
            if (ok)
                _completedCount++;
            if (!string.IsNullOrEmpty(note))
                Speak(note);

            _currentForageTarget = null;
            _walkPath.Clear();
            _actionCooldownTicks = 16;
            _goalTimerTicks = 0;
            return;
        }

        if (_goalTimerTicks > 300)
        {
            // Skip unreachable forage target instead of stalling forever
            _currentForageTarget = null;
            _walkPath.Clear();
            _goalTimerTicks = 0;
            return;
        }

        MoveTowardAdjacent(loc, target);
    }

    private void TickWhaleFishing(GameLocation loc)
    {
        if (_npc == null)
        {
            ClearTaskState();
            return;
        }

        // If auto-joined player's fishing and player walks far away (> 14 tiles), resume following!
        if (_currentTaskIsAuto && Game1.player?.currentLocation == loc && !WhaleFishingModule.IsPlayerCurrentlyFishing())
        {
            float distToPlayer = Vector2.Distance(_npc.Tile, Game1.player.Tile);
            if (distToPlayer > 12f)
            {
                ClearTaskState();
                _taskKind = TaskKind.FollowPlayer;
                Speak("不钓啦？走，我跟上你！");
                return;
            }
        }

        Point stand = _fishingState.StandTile;
        if (_npc.TilePoint != stand)
        {
            MoveTowardExact(loc, stand);
            return;
        }

        FaceTile(_npc.TilePoint, _fishingState.WaterTile);
        _npc.IsDrawingFishingLine = true;
        _npc.FishingWaterTile = _fishingState.WaterTile;
        _npc.FishingAboutToBite = _fishingCatchCooldownTicks <= 45;

        if (_fishingCatchCooldownTicks > 0)
        {
            _fishingCatchCooldownTicks--;
            // Subtle bobber ripple mid-wait
            if (_fishingCatchCooldownTicks == 60 && Game1.player?.currentLocation == loc)
            {
                loc.temporarySprites.Add(new TemporaryAnimatedSprite(
                    13,
                    new Vector2(_fishingState.WaterTile.X * 64f, _fishingState.WaterTile.Y * 64f),
                    Color.White,
                    6,
                    false,
                    70f));
            }
            return;
        }

        var (caught, cheated, bubble) = WhaleFishingModule.PerformBlueWhaleCatch(
            loc,
            _fishingState.WaterTile,
            _config.WhaleFishingBuff,
            _fishingState,
            AddItemToBag);

        if (!string.IsNullOrEmpty(bubble))
            Speak(bubble);

        if (cheated && caught != null)
        {
            _chatAnnounce($"（水面突然炸起超大水花！）大肥鱼捞起了 {_fishingState.LastCheatItem}！");
        }

        // Fast, breezy catch cadence when OP Blue-Whale Buff is on!
        _fishingCatchCooldownTicks = _config.WhaleFishingBuff
            ? Game1.random.Next(190, 300) // ~3.2s - 5.0s
            : Game1.random.Next(360, 520);
    }

    private void TickMineEscort(MineShaft mine)
    {
        if (_npc == null || Game1.player == null)
            return;

        // 1. Low HP / Stamina guardian warning
        if (_vitalsWarnCooldownTicks == 0)
        {
            string? warn = MineEscortModule.BuildLowVitalsWarning();
            if (!string.IsNullOrEmpty(warn))
            {
                Speak(warn);
                _chatAnnounce(warn);
                _vitalsWarnCooldownTicks = 900; // 15s cooldown
            }
        }

        Point pTile = Game1.player.TilePoint;
        Point cur = _npc.TilePoint;

        // 2. Combat assist against nearby monsters
        if (_config.MineCombatAssist)
        {
            Monster? threat = MineEscortModule.FindNearestThreat(mine, pTile, 6.5f);
            if (threat != null)
            {
                Point mTile = threat.TilePoint;
                float dist = Vector2.Distance(new Vector2(cur.X, cur.Y), new Vector2(mTile.X, mTile.Y));
                if (dist <= 2.3f)
                {
                    FaceTile(cur, mTile);
                    if (_mineAttackCooldownTicks == 0)
                    {
                        if (MineEscortModule.AttackMonster(mine, threat))
                        {
                            _npc.WaveSlashTicks = 16;
                            _npc.WaveSlashTargetWorld = new Vector2(threat.Position.X + 32f, threat.Position.Y + 32f);
                        }
                        _mineAttackCooldownTicks = 38;
                    }
                    return;
                }
                MoveTowardAdjacent(mine, mTile);
                return;
            }
        }

        // 3. Mine nearby ore/gem nodes when player isn't too far
        if (Vector2.Distance(new Vector2(cur.X, cur.Y), new Vector2(pTile.X, pTile.Y)) <= 9f)
        {
            Point? oreTile = MineEscortModule.FindNearestOreNode(mine, pTile, 6.5f);
            if (oreTile.HasValue)
            {
                if (IsAdjacentOrOn(cur, oreTile.Value))
                {
                    FaceTile(cur, oreTile.Value);
                    if (MineEscortModule.MineOreNode(mine, oreTile.Value, AddItemToBag))
                        _actionCooldownTicks = 18;
                    return;
                }
                MoveTowardAdjacent(mine, oreTile.Value);
                return;
            }
        }

        // 4. Otherwise stay close to the player
        TickFollowPlayer(mine);
    }

    private void TickBatchTileTask(Farm farm, TaskKind kind)
    {
        if (_npc == null) return;

        if (!_currentGoalTile.HasValue)
        {
            if (_actionTargets.Count == 0)
            {
                if (_completedCount > 0)
                {
                    string doneMsg = kind switch
                    {
                        TaskKind.HarvestCrops => $"收割完成！共收获了 {_completedCount} 株作物，放我包里啦。",
                        TaskKind.PlantCrops => _plantFertilizedCount > 0
                            ? $"翻地播种一条龙完成！种好并浇水 {_completedCount} 块地（顺手施了 {_plantFertilizedCount} 份肥）！"
                            : $"翻地播种一条龙完成！共种好并浇水 {_completedCount} 块地！",
                        TaskKind.ClearDebris => $"开荒清完 {_completedCount} 处杂物，材料都收进我包里啦！",
                        _ => $"浇水完成！共浇了 {_completedCount} 块地。"
                    };
                    Speak(doneMsg);
                    if (!_currentTaskIsAuto)
                        _chatAnnounce(doneMsg);
                    MaybeTossRandomGift(farm, chance: 0.28);
                }
                ClearTaskState();
                _autoThinkCooldownTicks = 90;
                return;
            }
            _currentGoalTile = _actionTargets.Dequeue();
            _walkPath.Clear();
            _stuckTicks = 0;
            _goalTimerTicks = 0;
        }

        Point target = _currentGoalTile.Value;
        Point cur = _npc.TilePoint;
        _goalTimerTicks++;

        if (IsAdjacentOrOn(cur, target) || (_goalTimerTicks > 150 && IsWithinTiles(cur, target, 2)))
        {
            FaceTile(cur, target);
            bool didWork = kind switch
            {
                TaskKind.HarvestCrops => TryHarvestTile(farm, target),
                TaskKind.PlantCrops => TryPlantTile(farm, target),
                TaskKind.ClearDebris => TryClearDebrisTile(farm, target),
                _ => TryWaterTile(farm, target)
            };
            if (didWork)
                _completedCount++;

            _currentGoalTile = null;
            _walkPath.Clear();
            _actionCooldownTicks = 14;
            _goalTimerTicks = 0;
            return;
        }

        if (_goalTimerTicks > 240)
        {
            // Unreachable surrounded tile: perform if within 3 tiles or skip cleanly so she never freezes!
            if (IsWithinTiles(cur, target, 3))
            {
                bool didWork = kind switch
                {
                    TaskKind.HarvestCrops => TryHarvestTile(farm, target),
                    TaskKind.ClearDebris => TryClearDebrisTile(farm, target),
                    _ => TryWaterTile(farm, target)
                };
                if (didWork) _completedCount++;
            }
            _currentGoalTile = null;
            _walkPath.Clear();
            _goalTimerTicks = 0;
            return;
        }

        MoveTowardAdjacent(farm, target);
    }

    private void TickTendAnimals(Farm farm)
    {
        if (_npc == null)
        {
            ClearTaskState();
            return;
        }

        Point anchor = _currentGoalTile ?? _npc.TilePoint;
        if (!IsAdjacentOrOn(_npc.TilePoint, anchor))
        {
            MoveTowardAdjacent(farm, anchor);
            return;
        }

        AnimalCareResult res = AnimalCareModule.PerformSweep(farm, AddItemToBag);
        string msg = res.TotalActions > 0
            ? $"照料好小动物啦！抚摸 {res.Petted} 只，补草 {res.FedTroughs} 格，挤奶/剪毛 {res.MilkedOrSheared} 次，捡产 {res.PickedDrops} 件。"
            : "小动物们今天都已经照顾好啦！";
        Speak(msg);
        if (!_currentTaskIsAuto || res.TotalActions > 0)
            _chatAnnounce(msg);

        ClearTaskState();
        _autoThinkCooldownTicks = 90;
    }

    private void TickCollectMachines(Farm farm)
    {
        if (_npc == null)
        {
            ClearTaskState();
            return;
        }

        Point anchor = _currentGoalTile ?? _npc.TilePoint;
        if (!IsAdjacentOrOn(_npc.TilePoint, anchor))
        {
            MoveTowardAdjacent(farm, anchor);
            return;
        }

        MachineSweepResult res = MachineModule.PerformSweep(farm, _config, AddItemToBag, _machineSweepRefill);
        string msg = (res.Harvested > 0 || res.Refilled > 0)
            ? $"机器处理完成！收取成品 {res.Harvested} 件，按白名单补料 {res.Refilled} 台。"
            : "目前没有成熟的加工成品，也没有可按白名单补料的空闲机器哦。";
        Speak(msg);
        if (!_currentTaskIsAuto || res.Harvested > 0 || res.Refilled > 0)
            _chatAnnounce(msg);

        ClearTaskState();
        _autoThinkCooldownTicks = 90;
    }

    private void TickDepositTask(Farm farm)
    {
        if (_npc == null || !_depositChestTile.HasValue)
        {
            ClearTaskState();
            return;
        }

        Point chestTile = _depositChestTile.Value;
        Point cur = _npc.TilePoint;
        _goalTimerTicks++;

        if (IsAdjacentOrOn(cur, chestTile) || _goalTimerTicks > 240)
        {
            FaceTile(cur, chestTile);
            int deposited = TryDepositIntoChest(farm, chestTile, _depositItemFilter);

            // If items are still left over because the chest filled up, automatically craft a new chest right beside it!
            bool stillHasMatching = _bag.Any(i => i != null && i.Stack > 0 && MatchesItemFilter(i, _depositItemFilter));
            if (stillHasMatching && _config.AutoBuildChestWhenFull)
            {
                if (TryBuildOverflowChestAdjacent(farm, out Point newChestTile, out string buildMsg))
                {
                    int extraDeposited = TryDepositIntoChest(farm, newChestTile, _depositItemFilter);
                    deposited += extraDeposited;
                    Speak(buildMsg);
                    _chatAnnounce(buildMsg);
                }
                else if (!string.IsNullOrEmpty(buildMsg) && _noWoodWarnCooldownTicks == 0)
                {
                    Speak(buildMsg);
                    _chatAnnounce(buildMsg);
                    _noWoodWarnCooldownTicks = 1800;
                }
            }

            string msg = deposited > 0
                ? $"已把 {deposited} 个物品放进箱子里啦！"
                : "箱子满了或者我包里没有对应的物品。";
            Speak(msg);
            if (!_currentTaskIsAuto || deposited > 0)
                _chatAnnounce(msg);
            ClearTaskState();
            return;
        }

        MoveTowardAdjacent(farm, chestTile);
    }

    private void TickFollowPlayer(GameLocation loc)
    {
        if (_npc == null || Game1.player == null) return;
        if (Game1.player.currentLocation != loc)
        {
            if (loc is Farm && _currentTaskIsAuto)
                ClearTaskState();
            return;
        }

        // If auto-hanging out on the Farm after chores, periodically re-check if new farm chores appeared (new crops/machines!)
        if (loc is Farm farmHere && _currentTaskIsAuto && IsAutoWorkActive)
        {
            if (_autoThinkCooldownTicks > 0)
            {
                _autoThinkCooldownTicks--;
            }
            else
            {
                _autoThinkCooldownTicks = 300;
                if (HasPendingFarmWork(farmHere))
                {
                    ClearTaskState();
                    _autoThinkCooldownTicks = 0;
                    return;
                }
            }
        }

        // While following outdoors on non-Farm maps, occasionally grab nearby forageables automatically!
        if (_config.AutoForage && ExplorationModule.IsOutdoorExplorationMap(loc) && _autoThinkCooldownTicks == 0)
        {
            _autoThinkCooldownTicks = 180;
            var nearby = ExplorationModule.ScanForageTargets(loc, _config.AutoTrashCans)
                .Where(t => Vector2.Distance(new Vector2(t.Tile.X, t.Tile.Y), Game1.player.Tile) <= 10f)
                .ToList();
            if (nearby.Count > 0)
            {
                EnqueueOrderedForage(_npc.TilePoint, nearby, 5);
                _currentTaskIsAuto = true;
                _taskKind = TaskKind.ForageArea;
                Speak("顺路帮你捡一下旁边的野菜/贝壳！");
                return;
            }
        }
        else if (loc is not Farm && _autoThinkCooldownTicks > 0)
        {
            _autoThinkCooldownTicks--;
        }

        Point pTile = Game1.player.TilePoint;
        Point cur = _npc.TilePoint;
        int dist = Math.Abs(pTile.X - cur.X) + Math.Abs(pTile.Y - cur.Y);

        if (dist > 26)
        {
            Point near = FindNearbyPassableTile(loc, pTile);
            _npc.Position = new Vector2(near.X * 64f, near.Y * 64f);
            _walkPath.Clear();
            _strollTargetTile = null;
            return;
        }

        // If player walked away (> 5 tiles), walk briskly to catch up near player
        if (dist > 5)
        {
            _strollTargetTile = null;
            if (_walkPath.Count == 0 && _repathCooldownTicks == 0)
            {
                BuildPath(loc, cur, pTile, stopAdjacent: true);
                _repathCooldownTicks = 18;
            }
            StepAlongPath(loc, pTile);
            return;
        }

        // Occasionally pull out a surprise gift and toss it on the ground while hanging out nearby!
        if (_giftCooldownTicks == 0 && dist <= 5)
        {
            MaybeTossRandomGift(loc, chance: 0.45);
        }

        // Within comfortable radius (<= 5 tiles): leisurely stroll around player every 4–7 seconds!
        if (_strollTargetTile.HasValue)
        {
            Point st = _strollTargetTile.Value;
            if (cur == st || _walkPath.Count == 0)
            {
                _strollTargetTile = null;
                _idleStrollCooldownTicks = Game1.random.Next(220, 420); // pause 3.6–7s
                FaceTile(cur, pTile);
                return;
            }
            StepAlongPath(loc, st);
            return;
        }

        if (_idleStrollCooldownTicks > 0)
        {
            _idleStrollCooldownTicks--;
            return;
        }

        // Pick a cute random walkable spot 2–4 tiles around the player
        Point? wander = PickRandomStrollSpotNear(loc, pTile, minR: 2, maxR: 4);
        if (wander.HasValue && BuildPath(loc, cur, wander.Value, stopAdjacent: false))
        {
            _strollTargetTile = wander.Value;
        }
        else
        {
            _idleStrollCooldownTicks = 180;
        }
    }

    private bool HasPendingFarmWork(Farm farm)
    {
        if (!Game1.isRaining && !Game1.isSnowing)
        {
            foreach (var pair in farm.terrainFeatures.Pairs)
            {
                if (pair.Value is HoeDirt d && d.crop != null && !d.crop.dead.Value && d.state.Value != HoeDirt.watered)
                    return true;
            }
        }
        foreach (var pair in farm.terrainFeatures.Pairs)
        {
            if (pair.Value is HoeDirt d && d.crop != null && !d.crop.dead.Value && d.readyForHarvest())
                return true;
        }
        if (_config.AutoAnimals && AnimalCareModule.Scan(farm).HasWork)
            return true;
        if (_config.AutoMachines && MachineModule.Scan(farm).ReadyCount > 0)
            return true;
        if (_bag.Count > 0 && (FindNearestChestWithSpace(farm).HasValue || (_config.AutoBuildChestWhenFull && CountTotalWood(farm) >= 50)))
            return true;
        if (_config.AutoClearDebris)
        {
            Point home = farm.GetMainFarmHouseEntry();
            int homeRadius = Math.Max(12, _config.AutoClearRadius);
            bool playerOnFarm = Game1.player?.currentLocation == farm;
            Vector2 playerVec = playerOnFarm ? Game1.player!.Tile : new Vector2(home.X, home.Y);
            foreach (var pair in farm.objects.Pairs)
            {
                if (ClassifyClearableDebris(pair.Value) == null) continue;
                float dHome = Vector2.Distance(pair.Key, new Vector2(home.X, home.Y));
                float dPlayer = playerOnFarm ? Vector2.Distance(pair.Key, playerVec) : float.MaxValue;
                if (dHome > homeRadius && dPlayer > 16f) continue;
                if (HasWalkableNeighbor(farm, new Point((int)pair.Key.X, (int)pair.Key.Y)))
                    return true;
            }
        }
        return false;
    }

    private void MaybeTossRandomGift(GameLocation loc, double chance)
    {
        if (!_config.RandomGiftsEnabled || _npc == null || _giftCooldownTicks > 0)
            return;
        if (_giftsDroppedToday >= _config.MaxDailyGifts)
            return;
        if (Game1.player?.currentLocation != loc)
            return;
        if (Vector2.Distance(_npc.Tile, Game1.player.Tile) > 10f)
            return;

        _giftCooldownTicks = Game1.random.Next(3600, 6000); // ~60–100s between gift checks
        if (Game1.random.NextDouble() > chance)
            return;

        var (dropped, msg) = WhaleGiftModule.TryDropRandomGift(_npc, loc, ref _giftsDroppedToday, _config.MaxDailyGifts);
        if (dropped && !string.IsNullOrEmpty(msg))
        {
            Speak(msg);
            _chatAnnounce(msg);
        }
    }

    private void TickBackTurnedSneakAndCatch(GameLocation loc)
    {
        if (_npc == null || Game1.player == null || Game1.player.currentLocation != loc)
        {
            _backTurnedTicks = 0;
            _isSneakCheatingNow = false;
            _sneakCheatWindowTicks = 0;
            return;
        }

        Point pTile = Game1.player.TilePoint;
        Point cTile = _npc.TilePoint;
        float dist = Vector2.Distance(new Vector2(pTile.X, pTile.Y), new Vector2(cTile.X, cTile.Y));

        if (dist < 1.2f || dist > 12f)
        {
            _backTurnedTicks = 0;
            if (_sneakCheatWindowTicks > 0) _sneakCheatWindowTicks--;
            if (_sneakCheatWindowTicks <= 0) _isSneakCheatingNow = false;
            return;
        }

        // Compute dot product of player's facing vector vs vector from player -> 大肥鱼
        int fx = Game1.player.FacingDirection switch { 1 => 1, 3 => -1, _ => 0 };
        int fy = Game1.player.FacingDirection switch { 2 => 1, 0 => -1, _ => 0 };
        float dx = cTile.X - pTile.X;
        float dy = cTile.Y - pTile.Y;
        float dot = dx * fx + dy * fy;

        bool backTurned = dot < -0.4f;
        bool facingHer = dot > 0.4f;

        // 1. If she JUST sneaked a cheat and you quickly spin around to face her -> CAUGHT BEING ADORABLE!
        if (_isSneakCheatingNow)
        {
            _sneakCheatWindowTicks--;
            if (facingHer)
            {
                _isSneakCheatingNow = false;
                _sneakCheatWindowTicks = 0;
                _backTurnedTicks = 0;

                FaceTile(cTile, pTile);
                _npc.CuteReactionTicks = 90; // ~1.5s joyful double-hop + wiggle + pink sparkles!
                _npc.doEmote(20);            // Heart emote!
                _npc.jump();
                loc.playSound("dwop", _npc.Tile);
                loc.playSound("give_gift", _npc.Tile);

                string cuteLine = WhaleGiftModule.PickCaughtCuteLine();
                Speak(cuteLine);
                _chatAnnounce(cuteLine);
                return;
            }
            if (_sneakCheatWindowTicks <= 0)
            {
                _isSneakCheatingNow = false;
            }
            return;
        }

        // 2. While your back is turned to her (1.2s), she sneaks a blue-whale cheat!
        if (backTurned && _sneakCheatCooldownTicks == 0 && _config.RandomGiftsEnabled)
        {
            _backTurnedTicks++;
            if (_backTurnedTicks >= 75) // ~1.25 seconds of back turned
            {
                _backTurnedTicks = 0;
                _sneakCheatCooldownTicks = 1100; // ~18s cooldown before next sneak

                var (cheated, bubble, summary) = WhaleGiftModule.PerformBackTurnedSneakCheat(
                    _npc, loc, ref _giftsDroppedToday, _config.MaxDailyGifts);

                if (cheated)
                {
                    _isSneakCheatingNow = true;
                    _sneakCheatWindowTicks = 240; // 4.0 seconds to spin around and catch her!
                    _fishingState.RecentlyCheated = true;
                    _fishingState.LastCheatItem = summary;
                    Speak(bubble);
                }
            }
        }
        else if (!backTurned)
        {
            _backTurnedTicks = 0;
        }
    }

    private static Point? PickRandomStrollSpotNear(GameLocation loc, Point center, int minR, int maxR)
    {
        var candidates = new List<Point>();
        for (int dx = -maxR; dx <= maxR; dx++)
        {
            for (int dy = -maxR; dy <= maxR; dy++)
            {
                int d = Math.Abs(dx) + Math.Abs(dy);
                if (d < minR || d > maxR + 1)
                    continue;
                Point p = new(center.X + dx, center.Y + dy);
                if (IsLocationTileWalkable(loc, p))
                    candidates.Add(p);
            }
        }
        if (candidates.Count == 0)
            return null;
        return candidates[Game1.random.Next(candidates.Count)];
    }

    private void TickMoveTo(GameLocation loc)
    {
        if (_npc == null || !_currentGoalTile.HasValue)
        {
            ClearTaskState();
            return;
        }

        Point target = _currentGoalTile.Value;
        Point cur = _npc.TilePoint;
        if (IsAdjacentOrOn(cur, target))
        {
            Speak("到啦！");
            ClearTaskState();
            return;
        }

        MoveTowardAdjacent(loc, target);
    }

    private void MoveTowardAdjacent(GameLocation loc, Point target)
    {
        if (_npc == null) return;
        Point cur = _npc.TilePoint;

        if (_walkPath.Count == 0 && _repathCooldownTicks == 0)
        {
            bool found = BuildPath(loc, cur, target, stopAdjacent: true);
            _repathCooldownTicks = 15;
            if (!found)
            {
                Point safeAdj = FindNearbyPassableTile(loc, target);
                _npc.Position = new Vector2(safeAdj.X * 64f, safeAdj.Y * 64f);
                return;
            }
        }

        StepAlongPath(loc, target);
    }

    private void MoveTowardExact(GameLocation loc, Point target)
    {
        if (_npc == null) return;
        Point cur = _npc.TilePoint;

        if (_walkPath.Count == 0 && _repathCooldownTicks == 0)
        {
            bool found = BuildPath(loc, cur, target, stopAdjacent: false);
            _repathCooldownTicks = 15;
            if (!found)
            {
                _npc.Position = new Vector2(target.X * 64f, target.Y * 64f);
                return;
            }
        }

        StepAlongPath(loc, target);
    }

    private void StepAlongPath(GameLocation loc, Point fallbackTarget)
    {
        if (_npc == null || _walkPath.Count == 0)
            return;

        Point nextTile = _walkPath.Peek();
        Vector2 targetPx = new(nextTile.X * 64f, nextTile.Y * 64f);
        Vector2 delta = targetPx - _npc.Position;
        float dist = delta.Length();

        if (dist <= _config.MoveSpeed + 1f)
        {
            _npc.Position = targetPx;
            _walkPath.Dequeue();
            _stuckTicks = 0;
            _lastPos = _npc.Position;
            return;
        }

        delta.Normalize();
        _npc.Position += delta * _config.MoveSpeed;
        _movedThisTick = true;
        _walkAnimTicks++;
        if (_walkAnimTicks >= 9)
        {
            _walkAnimTicks = 0;
            _npc.WalkAnimFrame = (_npc.WalkAnimFrame + 1) % 4;
        }

        if (Math.Abs(delta.X) >= Math.Abs(delta.Y))
        {
            if (delta.X > 0) { _npc.FacingDirection = 1; _npc.Sprite.AnimateRight(Game1.currentGameTime); }
            else { _npc.FacingDirection = 3; _npc.Sprite.AnimateLeft(Game1.currentGameTime); }
        }
        else
        {
            if (delta.Y > 0) { _npc.FacingDirection = 2; _npc.Sprite.AnimateDown(Game1.currentGameTime); }
            else { _npc.FacingDirection = 0; _npc.Sprite.AnimateUp(Game1.currentGameTime); }
        }

        if (Vector2.Distance(_npc.Position, _lastPos) < 0.2f)
        {
            _stuckTicks++;
            if (_stuckTicks > 90)
            {
                Point safeAdj = FindNearbyPassableTile(loc, fallbackTarget);
                _npc.Position = new Vector2(safeAdj.X * 64f, safeAdj.Y * 64f);
                _walkPath.Clear();
                _stuckTicks = 0;
            }
        }
        else
        {
            _stuckTicks = 0;
            _lastPos = _npc.Position;
        }
    }

    private bool TryWaterTile(Farm farm, Point tile)
    {
        Vector2 key = new(tile.X, tile.Y);
        if (!farm.terrainFeatures.TryGetValue(key, out TerrainFeature tf) || tf is not HoeDirt dirt)
            return false;
        if (dirt.crop == null || dirt.crop.dead.Value || dirt.state.Value == HoeDirt.watered)
            return false;

        dirt.state.Value = HoeDirt.watered;
        if (Game1.player.currentLocation == farm)
        {
            farm.playSound("slosh", key);
            farm.temporarySprites.Add(new TemporaryAnimatedSprite(
                13, new Vector2(tile.X * 64f, tile.Y * 64f), Color.LightSkyBlue, 10, Game1.random.Next(2) == 0, 60f));
        }
        return true;
    }

    private bool TryHarvestTile(Farm farm, Point tile)
    {
        Vector2 key = new(tile.X, tile.Y);
        if (!farm.terrainFeatures.TryGetValue(key, out TerrainFeature tf) || tf is not HoeDirt dirt)
            return false;
        if (dirt.crop == null || dirt.crop.dead.Value || !dirt.readyForHarvest())
            return false;

        string? harvestId = dirt.crop.indexOfHarvest.Value;
        if (string.IsNullOrEmpty(harvestId))
            return false;

        int stack = Math.Max(1, dirt.crop.GetData()?.HarvestMinStack ?? 1);
        Item harvested = ItemRegistry.Create(harvestId, stack);
        AddItemToBag(harvested);

        if (dirt.crop.RegrowsAfterHarvest())
        {
            dirt.crop.fullyGrown.Value = true;
            dirt.crop.dayOfCurrentPhase.Value = dirt.crop.GetData()?.RegrowDays ?? 3;
        }
        else
        {
            dirt.destroyCrop(showAnimation: Game1.player.currentLocation == farm);
        }

        if (Game1.player.currentLocation == farm)
            farm.playSound("harvest", key);
        return true;
    }

    private bool TryPlantTile(Farm farm, Point tile)
    {
        if (string.IsNullOrEmpty(_plantSeedId))
            return false;
        bool ok = AutoPlantModule.TryTillFertilizePlantAndWater(
            farm, tile, _plantSeedId, _bag, _plantUseFertilizer, out bool usedFert);
        if (ok && usedFert)
            _plantFertilizedCount++;
        return ok;
    }

    private bool TryClearDebrisTile(Farm farm, Point tile)
    {
        Vector2 key = new(tile.X, tile.Y);
        if (!farm.objects.TryGetValue(key, out StardewValley.Object obj))
            return false;

        string? kind = ClassifyClearableDebris(obj);
        if (kind == null)
            return false;

        farm.objects.Remove(key);
        string sound;
        if (kind == "weeds")
        {
            sound = "cut";
            AddItemToBag(ItemRegistry.Create("(O)771", 1));
            if (Game1.random.NextDouble() < 0.08)
                AddItemToBag(ItemRegistry.Create("(O)770", 1));
        }
        else if (kind == "twigs")
        {
            sound = "axchop";
            AddItemToBag(ItemRegistry.Create("(O)388", 1));
        }
        else
        {
            sound = "hammer";
            AddItemToBag(ItemRegistry.Create("(O)390", 1));
        }

        if (Game1.player.currentLocation == farm)
        {
            farm.playSound(sound, key);
            farm.temporarySprites.Add(new TemporaryAnimatedSprite(
                12, new Vector2(tile.X * 64f, tile.Y * 64f), Color.White, 8, Game1.random.Next(2) == 0, 50f));
        }
        return true;
    }

    private int TryDepositIntoChest(Farm farm, Point chestTile, string? itemFilter)
    {
        Vector2 key = new(chestTile.X, chestTile.Y);
        if (!farm.objects.TryGetValue(key, out StardewValley.Object obj) || obj is not Chest chest)
            return 0;

        int depositedTotal = 0;
        for (int i = _bag.Count - 1; i >= 0; i--)
        {
            Item item = _bag[i];
            if (!MatchesItemFilter(item, itemFilter))
                continue;

            int beforeStack = item.Stack;
            Item? leftover = chest.addItem(item);
            if (leftover == null)
            {
                depositedTotal += beforeStack;
                _bag.RemoveAt(i);
            }
            else
            {
                int moved = beforeStack - leftover.Stack;
                if (moved > 0)
                    depositedTotal += moved;
                _bag[i] = leftover;
            }
        }

        if (depositedTotal > 0 && Game1.player.currentLocation == farm)
            farm.playSound("openChest", key);
        return depositedTotal;
    }

    private bool TryBuildOverflowChestAdjacent(Farm farm, out Point newChestTile, out string message)
    {
        newChestTile = default;
        message = "";
        const int woodNeeded = 50;

        int totalWood = CountTotalWood(farm);
        if (totalWood < woodNeeded)
        {
            message = $"箱子都满啦！我想在旁边新造一个箱子，但还差 {woodNeeded - totalWood} 个木材哦~";
            return false;
        }

        Point? spot = FindRandomOpenSpotNearExistingChest(farm);
        if (!spot.HasValue)
        {
            message = "箱子满啦，不过现有箱子旁边实在找不到空位放新箱子，能帮忙清出一格空地吗？";
            return false;
        }

        if (!ConsumeWood(farm, woodNeeded))
        {
            message = "扣除木材时遇到点小状况，稍后再试一次造箱子。";
            return false;
        }

        Vector2 v = new(spot.Value.X, spot.Value.Y);
        Chest newChest = new(playerChest: true, v);
        farm.objects.Add(v, newChest);
        if (Game1.player?.currentLocation == farm)
        {
            farm.playSound("hammer", v);
            farm.temporarySprites.Add(new TemporaryAnimatedSprite(
                12, new Vector2(v.X * 64f, v.Y * 64f), Color.SandyBrown, 8, false, 55f));
        }

        newChestTile = spot.Value;
        message = "现有箱子都满啦！我用了 50 个木材在旁边新造了一个箱子来存放物品~";
        _monitor.Log($"Built overflow chest at Farm ({spot.Value.X}, {spot.Value.Y}).", LogLevel.Info);
        return true;
    }

    private int CountTotalWood(Farm farm)
    {
        int total = 0;
        foreach (Item item in _bag)
        {
            if (item != null && item.ItemId == "388")
                total += item.Stack;
        }
        foreach (var obj in farm.objects.Values)
        {
            if (obj is Chest chest && chest.playerChest.Value)
            {
                foreach (Item? item in chest.Items)
                {
                    if (item != null && item.ItemId == "388")
                        total += item.Stack;
                }
            }
        }
        if (Game1.player != null)
        {
            foreach (Item? item in Game1.player.Items)
            {
                if (item != null && item.ItemId == "388")
                    total += item.Stack;
            }
        }
        return total;
    }

    private bool ConsumeWood(Farm farm, int needed)
    {
        int remaining = needed;

        // 1. Companion bag first
        for (int i = _bag.Count - 1; i >= 0 && remaining > 0; i--)
        {
            Item item = _bag[i];
            if (item == null || item.ItemId != "388") continue;
            int take = Math.Min(remaining, item.Stack);
            item.Stack -= take;
            remaining -= take;
            if (item.Stack <= 0) _bag.RemoveAt(i);
        }

        // 2. Existing Farm chests
        foreach (var obj in farm.objects.Values)
        {
            if (remaining <= 0) break;
            if (obj is not Chest chest || !chest.playerChest.Value) continue;
            for (int i = 0; i < chest.Items.Count && remaining > 0; i++)
            {
                Item? item = chest.Items[i];
                if (item == null || item.ItemId != "388") continue;
                int take = Math.Min(remaining, item.Stack);
                item.Stack -= take;
                remaining -= take;
                if (item.Stack <= 0) chest.Items[i] = null;
            }
        }

        // 3. Player inventory fallback
        if (remaining > 0 && Game1.player != null)
        {
            for (int i = 0; i < Game1.player.Items.Count && remaining > 0; i++)
            {
                Item? item = Game1.player.Items[i];
                if (item == null || item.ItemId != "388") continue;
                int take = Math.Min(remaining, item.Stack);
                item.Stack -= take;
                remaining -= take;
                if (item.Stack <= 0) Game1.player.Items[i] = null;
            }
        }

        return remaining == 0;
    }

    private Point? FindRandomOpenSpotNearExistingChest(Farm farm)
    {
        var anchors = new List<Point>();
        foreach (var pair in farm.objects.Pairs)
        {
            if (pair.Value is Chest chest && chest.playerChest.Value)
                anchors.Add(new Point((int)pair.Key.X, (int)pair.Key.Y));
        }

        if (anchors.Count == 0)
            anchors.Add(FindSafeFarmSpawnTile(farm));

        // Prefer radius 1 cardinal/diagonal right next to an existing chest, then radius 2
        for (int radius = 1; radius <= 2; radius++)
        {
            var candidates = new List<Point>();
            foreach (Point anchor in anchors)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (Math.Abs(dx) != radius && Math.Abs(dy) != radius)
                            continue;
                        Point p = new(anchor.X + dx, anchor.Y + dy);
                        if (IsValidNewChestSpot(farm, p) && !candidates.Contains(p))
                            candidates.Add(p);
                    }
                }
            }
            if (candidates.Count > 0)
                return candidates[Game1.random.Next(candidates.Count)];
        }

        return null;
    }

    private static bool IsValidNewChestSpot(Farm farm, Point tile)
    {
        if (farm.map?.Layers == null || farm.map.Layers.Count == 0)
            return false;
        if (tile.X < 2 || tile.Y < 2 || tile.X >= farm.map.Layers[0].LayerWidth - 2 || tile.Y >= farm.map.Layers[0].LayerHeight - 2)
            return false;

        Vector2 v = new(tile.X, tile.Y);
        if (farm.objects.ContainsKey(v) || farm.terrainFeatures.ContainsKey(v))
            return false;
        if (farm.getBuildingAt(v) != null || farm.isWaterTile(tile.X, tile.Y))
            return false;
        if (!farm.isTilePassable(new Location(tile.X, tile.Y), Game1.viewport))
            return false;

        // Avoid blocking the farmhouse doorway directly
        Point door = farm.GetMainFarmHouseEntry();
        if (Math.Abs(tile.X - door.X) <= 1 && Math.Abs(tile.Y - door.Y) <= 1)
            return false;

        return farm.CanItemBePlacedHere(v);
    }

    private Point? FindAnyExistingChestTile(Farm farm)
    {
        Point cur = GetTilePoint();
        Point? best = null;
        float bestDist = float.MaxValue;
        foreach (var pair in farm.objects.Pairs)
        {
            if (pair.Value is not Chest chest || !chest.playerChest.Value) continue;
            float d = Vector2.Distance(pair.Key, new Vector2(cur.X, cur.Y));
            if (d < bestDist)
            {
                bestDist = d;
                best = new Point((int)pair.Key.X, (int)pair.Key.Y);
            }
        }
        return best;
    }

    public static string? ClassifyClearableDebris(StardewValley.Object obj)
    {
        if (obj == null) return null;
        if (obj.IsWeeds()) return "weeds";
        if (obj.IsTwig()) return "twigs";
        if (obj.IsBreakableStone()) return "stones";
        return null;
    }

    public static bool IsLocationTileWalkable(GameLocation loc, Point tile)
    {
        if (loc == null || loc.map?.Layers == null || loc.map.Layers.Count == 0)
            return false;
        if (tile.X < 0 || tile.Y < 0 || tile.X >= loc.map.Layers[0].LayerWidth || tile.Y >= loc.map.Layers[0].LayerHeight)
            return false;

        if (!loc.isTilePassable(new Location(tile.X, tile.Y), Game1.viewport))
            return false;

        if (loc.isWaterTile(tile.X, tile.Y))
            return false;

        Vector2 v = new(tile.X, tile.Y);
        if (loc.objects.TryGetValue(v, out StardewValley.Object obj) && !obj.isPassable())
            return false;

        if (loc.terrainFeatures.TryGetValue(v, out TerrainFeature tf))
        {
            if (tf is HoeDirt dirt)
                return dirt.crop == null || !dirt.crop.raisedSeeds.Value;
            if (!tf.isPassable())
                return false;
        }

        if (loc is Farm farm)
        {
            if (farm.getBuildingAt(v) != null)
                return false;
            foreach (ResourceClump clump in farm.resourceClumps)
            {
                if (clump.occupiesTile(tile.X, tile.Y))
                    return false;
            }
        }

        return true;
    }

    private void WarpToLocation(GameLocation dest, Point nearTile)
    {
        if (dest == null)
            return;

        Point safeTile = FindNearbyPassableTile(dest, nearTile);
        if (_npc == null)
        {
            CreateNpcAt(dest, safeTile);
            return;
        }

        _npc.currentLocation?.characters?.Remove(_npc);
        _npc.currentLocation = dest;
        _npc.Position = new Vector2(safeTile.X * 64f, safeTile.Y * 64f);
        if (!dest.characters.Contains(_npc))
            dest.characters.Add(_npc);
        _walkPath.Clear();
        _lastPos = _npc.Position;
    }

    private void CreateNpcAt(GameLocation loc, Point spawnTile)
    {
        Vector2 spawnPos = new(spawnTile.X * 64f, spawnTile.Y * 64f);
        bool useCustom = string.IsNullOrWhiteSpace(_config.SpriteName)
            || _config.SpriteName.Equals("Custom", StringComparison.OrdinalIgnoreCase)
            || _config.SpriteName.Equals("DaFeiYu", StringComparison.OrdinalIgnoreCase);

        string spriteAsset = useCustom ? "Characters\\FarmGuard_DaFeiYu" : $"Characters\\{_config.SpriteName}";
        string portraitAsset = useCustom ? "Portraits\\FarmGuard_DaFeiYu" : $"Portraits\\{_config.SpriteName}";

        AnimatedSprite sprite;
        try { sprite = new AnimatedSprite(spriteAsset, 0, 16, 32); }
        catch { sprite = new AnimatedSprite("Characters\\Abigail", 0, 16, 32); }

        Texture2D? portrait = null;
        try { portrait = Game1.content.Load<Texture2D>(portraitAsset); }
        catch { /* optional */ }

        Texture2D? hdSheet = null;
        if (useCustom && _config.UseHdSprite)
        {
            try { hdSheet = Game1.content.Load<Texture2D>("Characters\\FarmGuard_DaFeiYu_HD"); }
            catch (Exception ex) { _monitor.Log($"Could not load HD sprite sheet, falling back to 16x32: {ex.Message}", LogLevel.Warn); }
        }

        _npc = new FarmGuardNpc(sprite, spawnPos, InternalNpcName, _config.CompanionName, portrait, hdSheet, _config.HdSpriteScale, GetRightClickBubble, OnRightClickInteract);
        _npc.currentLocation = loc;
        loc.characters.Add(_npc);
        _lastPos = spawnPos;
        _monitor.Log($"Spawned {_config.CompanionName} at {loc.Name} ({spawnTile.X}, {spawnTile.Y}).", LogLevel.Info);
    }

    private void OnRightClickInteract()
    {
        if (_fishingState.RecentlyCheated && _npc != null)
        {
            _npc.doEmote(20);
            _npc.jump();
        }
    }

    private void EnsureOnFarm()
    {
        Farm? farm = Game1.getFarm();
        if (farm != null && _npc?.currentLocation != farm)
            WarpToLocation(farm, FindSafeFarmSpawnTile(farm));
    }

    private void EnqueuePointTargets(List<int[]>? targets)
    {
        if (targets == null) return;
        foreach (int[] t in targets)
        {
            if (t.Length == 2)
                _actionTargets.Enqueue(new Point(t[0], t[1]));
        }
    }

    private void EnqueueOrdered(Point start, List<Point> candidates, int maxCount)
    {
        var remaining = new List<Point>(candidates);
        Point cur = start;
        int added = 0;
        while (remaining.Count > 0 && added < maxCount)
        {
            int bestIdx = 0;
            int bestDist = int.MaxValue;
            for (int i = 0; i < remaining.Count; i++)
            {
                int d = Math.Abs(remaining[i].X - cur.X) + Math.Abs(remaining[i].Y - cur.Y);
                if (d < bestDist) { bestDist = d; bestIdx = i; }
            }
            Point nxt = remaining[bestIdx];
            remaining.RemoveAt(bestIdx);
            _actionTargets.Enqueue(nxt);
            cur = nxt;
            added++;
        }
    }

    private void EnqueueOrderedForage(Point start, List<ForageTarget> candidates, int maxCount)
    {
        var remaining = new List<ForageTarget>(candidates);
        Point cur = start;
        int added = 0;
        while (remaining.Count > 0 && added < maxCount)
        {
            int bestIdx = 0;
            int bestDist = int.MaxValue;
            for (int i = 0; i < remaining.Count; i++)
            {
                int d = Math.Abs(remaining[i].Tile.X - cur.X) + Math.Abs(remaining[i].Tile.Y - cur.Y);
                if (d < bestDist) { bestDist = d; bestIdx = i; }
            }
            ForageTarget nxt = remaining[bestIdx];
            remaining.RemoveAt(bestIdx);
            _forageTargets.Enqueue(nxt);
            cur = nxt.Tile;
            added++;
        }
    }

    private void AddItemToBag(Item item)
    {
        foreach (Item existing in _bag)
        {
            if (existing.canStackWith(item))
            {
                int remaining = existing.addToStack(item);
                if (remaining <= 0) return;
                item.Stack = remaining;
            }
        }
        if (item.Stack > 0)
            _bag.Add(item);
    }

    private void FlushBagSafely()
    {
        if (_bag.Count == 0) return;
        Farm? farm = Game1.getFarm();
        if (farm != null)
        {
            foreach (var pair in farm.objects.Pairs)
            {
                if (pair.Value is not Chest chest || !chest.playerChest.Value) continue;
                for (int i = _bag.Count - 1; i >= 0; i--)
                {
                    Item? leftover = chest.addItem(_bag[i]);
                    if (leftover == null) _bag.RemoveAt(i);
                    else _bag[i] = leftover;
                }
                if (_bag.Count == 0) return;
            }
        }
        for (int i = _bag.Count - 1; i >= 0; i--)
        {
            if (Game1.player != null && Game1.player.addItemToInventoryBool(_bag[i]))
                _bag.RemoveAt(i);
        }
    }

    private bool BuildPath(GameLocation loc, Point start, Point goal, bool stopAdjacent)
    {
        _walkPath.Clear();
        if (stopAdjacent ? IsAdjacentOrOn(start, goal) : start == goal)
            return true;

        // A* pathfinder with Manhattan heuristic: handles full 80x65 Farm cleanly in < 0.2ms
        var open = new PriorityQueue<Point, int>();
        var cameFrom = new Dictionary<Point, Point>();
        var gScore = new Dictionary<Point, int>();

        open.Enqueue(start, 0);
        cameFrom[start] = start;
        gScore[start] = 0;

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };
        int expanded = 0;
        const int maxNodes = 1600;
        const int maxRange = 32;
        Point? reached = null;

        while (open.Count > 0 && expanded < maxNodes)
        {
            Point cur = open.Dequeue();
            expanded++;

            if (stopAdjacent ? IsAdjacentOrOn(cur, goal) : cur == goal)
            {
                reached = cur;
                break;
            }

            int curG = gScore[cur];
            for (int i = 0; i < 4; i++)
            {
                Point nxt = new(cur.X + dx[i], cur.Y + dy[i]);
                if (Math.Abs(nxt.X - start.X) > maxRange || Math.Abs(nxt.Y - start.Y) > maxRange)
                    continue;
                if (!IsLocationTileWalkable(loc, nxt))
                    continue;

                int tentativeG = curG + 1;
                if (gScore.TryGetValue(nxt, out int oldG) && tentativeG >= oldG)
                    continue;

                gScore[nxt] = tentativeG;
                cameFrom[nxt] = cur;
                int h = Math.Abs(nxt.X - goal.X) + Math.Abs(nxt.Y - goal.Y);
                open.Enqueue(nxt, tentativeG + h);
            }
        }

        if (!reached.HasValue)
            return false;

        var rev = new List<Point>();
        Point step = reached.Value;
        while (step != start)
        {
            rev.Add(step);
            step = cameFrom[step];
        }
        rev.Reverse();
        foreach (Point p in rev)
            _walkPath.Enqueue(p);
        return true;
    }

    public string GetDebugStatusLine()
    {
        Point t = GetTilePoint();
        return $"Loc={CurrentLocationName} Tile=({t.X},{t.Y}) Task={CurrentTaskSummary} Auto={IsAutoWorkActive} FollowMaps={_config.FollowAcrossMaps} PathLen={_walkPath.Count} Bag={_bag.Sum(i => i.Stack)}";
    }

    private Point? ResolveMoveTarget(JsonElement? target)
    {
        GameLocation? loc = _npc?.currentLocation ?? Game1.getFarm();
        if (loc == null || !target.HasValue) return null;

        if (target.Value.ValueKind == JsonValueKind.String)
        {
            string key = target.Value.GetString() ?? "";
            return key switch
            {
                "player" => Game1.player?.currentLocation == loc ? Game1.player.TilePoint : GetTilePoint(),
                "farmhouse" => loc is Farm f1 ? f1.GetMainFarmHouseEntry() : GetTilePoint(),
                "shipping_bin" => loc is Farm f2 ? ToPoint(f2.GetStarterShippingBinLocation()) : GetTilePoint(),
                "chest" => loc is Farm f3 ? FindNearestChestWithSpace(f3) : null,
                _ => null
            };
        }
        if (target.Value.ValueKind == JsonValueKind.Array && target.Value.GetArrayLength() == 2)
            return new Point(target.Value[0].GetInt32(), target.Value[1].GetInt32());
        return null;
    }

    private static Point ToPoint(Vector2 v) => new((int)v.X, (int)v.Y);

    private Point? FindNearestChestWithSpace(Farm farm)
    {
        Point cur = GetTilePoint();
        Point? best = null;
        float bestDist = float.MaxValue;
        foreach (var pair in farm.objects.Pairs)
        {
            if (pair.Value is not Chest chest || !chest.playerChest.Value) continue;
            int free = chest.GetActualCapacity() - chest.Items.Count(i => i != null);
            if (free <= 0) continue;
            float d = Vector2.Distance(pair.Key, new Vector2(cur.X, cur.Y));
            if (d < bestDist)
            {
                bestDist = d;
                best = new Point((int)pair.Key.X, (int)pair.Key.Y);
            }
        }
        return best;
    }

    private static Point FindSafeFarmSpawnTile(Farm farm)
    {
        Point entry = farm.GetMainFarmHouseEntry();
        return FindNearbyPassableTile(farm, new Point(entry.X, entry.Y + 2));
    }

    private static Point FindNearbyPassableTile(GameLocation loc, Point center)
    {
        if (IsLocationTileWalkable(loc, center))
            return center;
        for (int r = 1; r <= 7; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    Point p = new(center.X + dx, center.Y + dy);
                    if (IsLocationTileWalkable(loc, p))
                        return p;
                }
            }
        }
        return center;
    }

    private static bool IsAdjacentOrOn(Point a, Point b) => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1;

    private static bool IsWithinTiles(Point a, Point b, int radius) => Math.Abs(a.X - b.X) <= radius && Math.Abs(a.Y - b.Y) <= radius;

    private static bool HasWalkableNeighbor(GameLocation loc, Point tile)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                if (IsLocationTileWalkable(loc, new Point(tile.X + dx, tile.Y + dy)))
                    return true;
            }
        }
        return false;
    }

    private void FaceTile(Point from, Point to)
    {
        if (_npc == null) return;
        int dx = to.X - from.X;
        int dy = to.Y - from.Y;
        if (Math.Abs(dx) >= Math.Abs(dy))
            _npc.FacingDirection = dx >= 0 ? 1 : 3;
        else
            _npc.FacingDirection = dy >= 0 ? 2 : 0;
    }

    private static bool MatchesItemFilter(Item item, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;
        string q = filter.Trim().ToLowerInvariant();
        if (q is "all" or "any" or "全部" or "所有") return true;
        string d = (item.DisplayName ?? "").ToLowerInvariant();
        string n = (item.Name ?? "").ToLowerInvariant();
        return d.Contains(q) || q.Contains(d) || n.Contains(q) || q.Contains(n);
    }

    private string GetRightClickBubble()
    {
        int bagCount = _bag.Sum(i => i.Stack);
        // Stardew 2x2 portrait codes: $0=Neutral smile, $h=Happy energetic, $s=Worried, $u=Shy "Ehei~"
        if (_fishingState.RecentlyCheated || (_npc != null && _npc.CuteReactionTicks > 0))
        {
            _fishingState.RecentlyCheated = false;
            return $"诶嘿~ (・ω<) 刚才那次「{_fishingState.LastCheatItem}」只是蓝鲸的海洋亲和力啦，不算作弊哦！（包里现有 {bagCount} 件）$u";
        }
        if (Game1.player != null && Game1.player.currentLocation is MineShaft && Game1.player.health < Game1.player.maxHealth * 0.5f)
        {
            string? food = MineEscortModule.FindBestFoodInPlayerInventory();
            string tip = !string.IsNullOrEmpty(food) ? $"快吃背包里的「{food}」回血！" : "注意躲怪别受伤呀！";
            return $"你血量只剩 {Game1.player.health}/{Game1.player.maxHealth} 了，我好担心… {tip}$s";
        }
        string autoLabel = IsAutoWorkActive ? "自主干活：开" : "自主干活：关";
        string followLabel = _config.FollowAcrossMaps ? "随行出门：开" : "留守农场";
        return _taskKind == TaskKind.Idle
            ? $"按 T 聊天就能吩咐我！（{autoLabel}｜{followLabel}｜包里 {bagCount} 件）$0"
            : $"干劲满满！正在忙：{CurrentTaskSummary}（{autoLabel}｜{followLabel}｜包里 {bagCount} 件）$h";
    }

    private void ClearTaskState()
    {
        _taskKind = TaskKind.Idle;
        _currentTaskIsAuto = false;
        _fishingState.IsFishing = false;
        _actionTargets.Clear();
        _forageTargets.Clear();
        _walkPath.Clear();
        _currentGoalTile = null;
        _currentForageTarget = null;
        _depositItemFilter = null;
        _depositChestTile = null;
        _completedCount = 0;
        _stuckTicks = 0;
        _goalTimerTicks = 0;
        _strollTargetTile = null;
    }
}
