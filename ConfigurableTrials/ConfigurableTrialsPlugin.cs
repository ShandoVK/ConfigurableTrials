using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using RiskOfOptions;
using RiskOfOptions.Options;
using RoR2;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ConfigurableTrialPlugin
{

    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency("com.rune580.riskofoptions", BepInDependency.DependencyFlags.SoftDependency)]

    public partial class ConfigurableTrials : BaseUnityPlugin
    {
        public const string PluginGUID = "ShandoIsSad.ConfigurableTrials";
        public const string PluginAuthor = "ShandoVK";
        public const string PluginName = "ConfigurableTrials";
        public const string PluginVersion = "0.7.8";

        public enum TrialRewardVersion { Pickup, Selector, Random }

        public static ConfigEntry<float> startingTimer;
        public static ConfigEntry<float> timeAddedStage;
        public static ConfigEntry<float> timeAddedLoop;
        public static ConfigEntry<bool> timeAddedBossRush;
        public static ConfigEntry<bool> enableCustomStartItems;
        public static ConfigEntry<bool> enableDebuff;
        public static ConfigEntry<TrialRewardVersion> trialRewardMode;
        public static ConfigEntry<int> rewardMilestone;

        // dlc4 trial scenes and their variants (each scene has 3 variants), add to here if gearbox ever makes that claptrap trial or some other stupid thing
        private static readonly Dictionary<string, ConfigEntry<bool>> trialVariantToggle = new Dictionary<string, ConfigEntry<bool>>();
        private static readonly Dictionary<string, (string section, (string id, string name)[] variants)> SceneVariants = new Dictionary<string, (string, (string, string)[])>
        {
            { "sad1", ("Winnowing of Predation", new[]
                {
                    ("MakingMoneyAndDollars", "Trial of Infernal Greed"),
                    ("BreakTheTargets", "Trial of Broken Glass"),
                    ("OpenTheChests", "Trial of the Scavenger's Dream")
                })
            },

            { "soul1", ("Winnowing of Mortality", new[]
                {
                    ("SpeedRunVariant_A", "Trial of the Agile"),
                    ("SpeedRunVariant_B", "Trial of the Fleet-Footed"),
                    ("SpeedRunVariant_C", "Trial of the Conduit")
                })
            },

            { "surv2", ("Winnowing of Survival", new[]
                {
                    ("UmbraVariant", "Trial of the Lesser Echoes"),
                    ("ProcCityVariant", "Trial of Casualty"),
                    ("MonstersOffMapVariant", "Trial of the Abyss")
                })
            },
        };

        private static readonly HashSet<ItemTier> vanillaTiers = new HashSet<ItemTier>
        {
            ItemTier.Tier1, ItemTier.Tier2, ItemTier.Tier3, ItemTier.Boss, ItemTier.Lunar, ItemTier.VoidTier1, ItemTier.VoidTier2, ItemTier.VoidTier3, ItemTier.VoidBoss, ItemTier.Cursed, ItemTier.FoodTier
        };

        private static readonly HashSet<string> customTiers = new HashSet<string>
        {
            "Core",
            "VoidLunarTierDef"
            //Sibylline & Highlander items don't actually store unlike other items, so they persist into trials. Not sure if this is intentional \(- n -)/
        };

        // reference for anyone looking at this ig, these are the vanilla defaults for trial starting items: Greed: GoldenGoose:3, Procs: Clover, LowHealthOrbSpawner, Abyss: SprintDamage:10
        private static readonly Dictionary<string, ConfigEntry<string>> trialStartItems = new Dictionary<string, ConfigEntry<string>>();
        private static readonly Dictionary<string, string> customStartItems = new Dictionary<string, string>
        {
            {"MakingMoneyAndDollars", "GoldenGoose:3, MysticsItems_Idol, MinersHelmet:3, ITEM_PERMASPIKE, ITEM_ECONOMYWEAPON, CLASSICITEMSRETURNS_ITEM_JEWEL:2, CLASSICITEMSRETURNS_ITEM_WEAKENONCONTACT:3, BloodTester:5, LITLegacyGOLDENGUN"},
            {"BreakTheTargets", "RechargeableJump, ITEM_HORSE_HOOF, _4_TON_JETPACK_FAITHFUL_4TON_JETPACK_ITEM, MintCondition"},
            {"OpenTheChests", "SwiftSkateboard, ITEM_TSUNAMI_IONIC_COLA, ITEM_HORSE_HOOF"},
            {"SpeedRunVariant_A", "RechargeableJump, _4_TON_JETPACK_FAITHFUL_4TON_JETPACK_ITEM, JetBoots"},
            {"SpeedRunVariant_B", "RechargeableJump, JumpDamageStrike, SwiftSkateboard, MysticsItems_Flow:3, ITEM_TSUNAMI_IONIC_COLA"},
            {"SpeedRunVariant_C", "RechargeableJump, WatchMetronome:2, ITEM_SANDSWEPT_TORN_FEATHER, MintCondition"},
            {"UmbraVariant", "DroidHead, ExplorersScarf:3, ITEM_BLUELEMURIAN:3, ITEM_TSUNAMI_SUPPRESSOR, ITEM_PLATINUM_FISTS, ITEM_SANDSWEPT_UNIVERSAL_VIP_PASS:2, MysticsItems_KeepShopTerminalOpen:2, ITEM_DISCOUNTCARDNEW:2"},
            {"ProcCityVariant", "Clover, LowHealthOrbSpawner, ITEM_TSUNAMI_SUPPRESSOR, CLASSICITEMSRETURNS_ITEM_WEAKENONCONTACT:3, ITEM_DOUBLE_BAND, ITEM_SANDSWEPT_UNIVERSAL_VIP_PASS:2, MysticsItems_KeepShopTerminalOpen:2, ITEM_DISCOUNTCARDNEW:2"},
            {"MonstersOffMapVariant", "SprintDamage:10, ITEM_SANDSWEPT_MAKESHIFT_PLATE, MysticsItems_BackArmor:5, ITEM_HORSE_HOOF, MATTER_ACCELERATOR_FAITHFUL_MATTER_ACCELERATOR_ITEM:3, GuardingAmulet:5, LITLegacyREPULSIONARMOR"},
        };

        private static List<ItemIndex> hexList;

        public void Awake()
        {
            Log.Init(Logger);

            // config
            startingTimer = Config.Bind(
                "Timer",
                "Initial time limit for trials",
                240f,
                new ConfigDescription("Starting timer for N’kuhana Trials, in seconds. Vanilla is 240s (4:00)",
                new AcceptableValueRange<float>(0f, 2592000f)));

            timeAddedStage = Config.Bind(
                "Timer",
                "Time added per stage cleared",
                0f,
                new ConfigDescription("For each stage you clear, the timer increases by this value. Set it to 0 to disable",
                new AcceptableValueRange<float>(0f, 86400f)));

            timeAddedLoop = Config.Bind(
                "Timer",
                "Time added per loop finished",
                0f,
                new ConfigDescription("For each time you loop, the timer increases by this value. Set it to 0 to disable",
                new AcceptableValueRange<float>(0f, 86400f)));

            timeAddedBossRush = Config.Bind(
                "Timer",
                "Time added for clearing boss rush",
                false,
                new ConfigDescription("Upon finishing Soulbound Threshold, leftover time from the boss rush portion is refunded to the timer."));

            enableCustomStartItems = Config.Bind(
                "Trial Items",
                "Enable custom starting items per trial",
                false,
                new ConfigDescription("Allows for changing items that are temporarily given to the player for doing trial challenges. Strongly recommended to look at/edit the entry fields if you have a lot of item mods enabled."));

            enableDebuff = Config.Bind(
                "Trial Items",
                "Enable Hexes per trial",
                false,
                new ConfigDescription("Gives temporary hexes to the player at the start of a trial.\n'Upgrade reward pool threshold' also works with this feature to increase number of hexes given on every x number of trials"));

            trialRewardMode = Config.Bind(
                "Trial Rewards",
                "Rewards given",
                TrialRewardVersion.Selector,
                new ConfigDescription("How items are given for trial completion.\nPickup: Take 1 item picked up in trial (Vanilla)\nRandom: A random item as if a chest\nSelector: Choice between 3 items, alike Void Potentials"));

            rewardMilestone = Config.Bind(
                "Trial Rewards",
                "Upgrade reward pool threshold",
                5,
                new ConfigDescription("Upon clearing x number of trials, upgrades the rewards for random & selector modes. These rewards based on a Large Chest's item weights. Set 0 to disable this feature", new AcceptableValueRange<int>(0, 20)));

            foreach (var scene in SceneVariants.Values)
            {
                foreach (var (trialId, trialName) in scene.variants)
                {
                    trialVariantToggle[trialId] = Config.Bind(
                        scene.section,
                        trialId,
                        true,
                        $"Allows the '{trialName}' to appear");

                    trialStartItems[trialId] = Config.Bind(
                        "Trial Items",
                        trialId,
                        customStartItems.TryGetValue(trialId, out var defaultItems) ? defaultItems : "",
                        $"Ethereal items for use in the '{trialName}'.\n\n" + "Formatted like so: ItemID:Count, ItemID:Count\n" + "Example: SprintDamage, Hoof:5\n");
                }
            }

            // options compat
            if (RiskOfOptionsCompat.Enabled)
            {
                RiskOfOptionsCompat.AddFloatField(startingTimer);
                RiskOfOptionsCompat.AddFloatField(timeAddedStage);
                RiskOfOptionsCompat.AddFloatField(timeAddedLoop);
                RiskOfOptionsCompat.AddCheckbox(timeAddedBossRush, true);
                RiskOfOptionsCompat.AddCheckbox(enableCustomStartItems, true);
                RiskOfOptionsCompat.AddCheckbox(enableDebuff);
                RiskOfOptionsCompat.AddChoice(trialRewardMode);
                RiskOfOptionsCompat.AddIntSlider(rewardMilestone);

                foreach (var toggle in trialVariantToggle.Values)
                    RiskOfOptionsCompat.AddCheckbox(toggle, true);
                foreach (var entry in trialStartItems.Values)
                    RiskOfOptionsCompat.AddStringField(entry);
            }

            On.RoR2.Run.AdvanceStage += Run_AdvanceStage;
            On.RoR2.TrialVariantEventRelay.IsAvailableServer += TrialVariantEventRelay_IsAvailableServer;

            On.RoR2.DoomTimer.HideTimersServer += DoomTimer_HideTimersServer;
            On.RoR2.ChampRushMissionController.CompleteReaperFight += ChampRush_CompleteReaperFight;

            On.RoR2.UI.PickupPickerPanel.SetPickupOptions += PickupPickerPanel_SetPickupOptions;
            On.RoR2.TrialVariantEventRelay.OnVariantChosen += TrialVariantEventRelay_OnVariantChosen;
            On.RoR2.GrantItemsToTeam.GrantItemsServer += GrantItemsToTeam_GrantItemsServer;
            On.RoR2.ItemCatalog.SetItemDefs += ItemCatalog_SetItemDefs; // potentially temporary hackjob for missing CanBeRental tags for items

            On.RoR2.CreateItemPotentialFromPickedUpItems.PreparePickupSpawns += TrialReward_Prepare;
            On.RoR2.CreateItemPotentialFromPickedUpItems.SpawnDroplet += TrialReward_SpawnDroplet;
            TrialController.onInstanceDiscovered += OnTrialControllerDiscovered;
            Run.onRunStartGlobal += run => trialsCompleted = 0;

            On.RoR2.DLC4TrialSelector.Awake += DLC4TrialSelector_Awake;
            On.RoR2.DLC4TrialSelector.CanAddTrial += DLC4TrialSelector_CanAddTrial;
            On.RoR2.DLC4TrialSelector.RemoveTrialSceneFromCollectionServer += DLC4TrialSelector_RemoveTrialSceneFromCollectionServer;
        }
    }

    public static class RiskOfOptionsCompat
    {
        private static bool? _enabled;
        public static bool Enabled => _enabled ??= Chainloader.PluginInfos.ContainsKey("com.rune580.riskofoptions");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AddCheckbox(ConfigEntry<bool> entry, bool restartRequired = false) => ModSettingsManager.AddOption(new CheckBoxOption(entry, restartRequired));

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AddIntSlider(ConfigEntry<int> entry) => ModSettingsManager.AddOption(new IntSliderOption(entry));

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AddFloatField(ConfigEntry<float> entry) => ModSettingsManager.AddOption(new FloatFieldOption(entry));

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AddStringField(ConfigEntry<string> entry) => ModSettingsManager.AddOption(new StringInputFieldOption(entry));

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AddChoice<T>(ConfigEntry<T> entry, bool restartRequired = false) where T : Enum => ModSettingsManager.AddOption(new ChoiceOption(entry, restartRequired));
    }
}
