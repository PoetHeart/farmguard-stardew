using System.Collections.Generic;
using StardewModdingAPI;

namespace FarmGuardMod;

public sealed class ModConfig
{
    public string BrainUrl { get; set; } = "http://127.0.0.1:8765";
    public string CompanionName { get; set; } = "大肥鱼";
    public string SpriteName { get; set; } = "Custom";
    public bool UseHdSprite { get; set; } = true;
    public float HdSpriteScale { get; set; } = 1.0f;
    public bool DirectChatEnabled { get; set; } = true;
    public string ChatPrefix { get; set; } = "@ai";
    public SButton SummonKey { get; set; } = SButton.F7;
    public SButton ToggleChatKey { get; set; } = SButton.F8;
    public SButton ToggleAutoWorkKey { get; set; } = SButton.F9;
    public SButton ToggleFollowMapKey { get; set; } = SButton.F10;
    public bool AutoWorkEnabled { get; set; } = true;
    public bool AutoClearDebris { get; set; } = true;
    public bool AutoAnimals { get; set; } = true;
    public bool AutoMachines { get; set; } = true;
    public bool AutoRefillMachines { get; set; } = true;
    public bool AutoBuildChestWhenFull { get; set; } = true;
    public bool SkipHighQualityRefill { get; set; } = true;
    public List<string> MachineWhitelistAllow { get; set; } = new();
    public List<string> MachineWhitelistDeny { get; set; } = new();
    public bool MorningBriefEnabled { get; set; } = true;
    public bool FollowAcrossMaps { get; set; } = false;
    public bool AutoForage { get; set; } = true;
    public bool AutoTrashCans { get; set; } = true;
    public bool WhaleFishingBuff { get; set; } = true;
    public bool MineCombatAssist { get; set; } = true;
    public bool RandomGiftsEnabled { get; set; } = true;
    public int MaxDailyGifts { get; set; } = 5;
    public int AutoClearRadius { get; set; } = 28;
    public float MoveSpeed { get; set; } = 3.2f;
}
