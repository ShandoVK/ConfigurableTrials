using RoR2;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;

namespace ConfigurableTrialPlugin
{
    public partial class ConfigurableTrials
    {
        private static int trialsCompleted;
        private const int selectorOptions = 3;
        private const int itemsRowBase = 5; private const int rowExpandThreshold = 4;
        private const int itemsDisplay = itemsRowBase * rowExpandThreshold;
        private const int expandLimit = 8; private const float minItemSize = 48f;
        private static readonly ConditionalWeakTable<GridLayoutGroup, object> originalItemSizes = new ConditionalWeakTable<GridLayoutGroup, object>();

        private static void OnTrialControllerDiscovered(TrialController controller)
        {
            controller.onTrialStateChangeGlobal -= OnTrialStateChanged;
            controller.onTrialStateChangeGlobal += OnTrialStateChanged;
        }

        private static void OnTrialStateChanged(TrialController.TrialControllerState oldState, TrialController.TrialControllerState newState)
        {
            if (!NetworkServer.active)
                return;

            if (newState == TrialController.TrialControllerState.MissionComplete && oldState != TrialController.TrialControllerState.MissionComplete)
                trialsCompleted++;
        }

        private static bool IsTrialRewardDropper(CreateItemPotentialFromPickedUpItems self)
        {
            return self.pickupPrefab && self.pickupPrefab.name.StartsWith("TrialPotentialBlessing");
        }

        private bool TrialReward_Prepare(On.RoR2.CreateItemPotentialFromPickedUpItems.orig_PreparePickupSpawns orig, CreateItemPotentialFromPickedUpItems self)
        {
            bool result = orig(self);

            if (!result && trialRewardMode.Value != TrialRewardVersion.Pickup && IsTrialRewardDropper(self))
                return true;

            return result;
        }

        private void TrialReward_SpawnDroplet(On.RoR2.CreateItemPotentialFromPickedUpItems.orig_SpawnDroplet orig, CreateItemPotentialFromPickedUpItems self, Vector3 velocity)
        {
            if (trialRewardMode.Value == TrialRewardVersion.Pickup || !IsTrialRewardDropper(self))
            {
                orig(self, velocity);
                return;
            }

            bool random = trialRewardMode.Value == TrialRewardVersion.Random;
            var options = RollRewardOptions(random ? 1 : selectorOptions);
            if (options.Length == 0)
                return;

            Transform spawn = self.pickupSpawnPoint ? self.pickupSpawnPoint : self.transform;

            if (random)
            {
                PickupDropletController.CreatePickupDroplet(new GenericPickupController.CreatePickupInfo { pickup = options[0].pickup, rotation = Quaternion.identity, position = spawn.position }, spawn.position, velocity);
                return;
            }

            ItemTier highest = ItemTier.NoTier;
            foreach (var opt in options)
            {
                var def = PickupCatalog.GetPickupDef(opt.pickup.pickupIndex);
                if (def != null && (highest == ItemTier.NoTier || def.itemTier > highest))
                    highest = def.itemTier;
            }

            var pickup = new UniquePickup(PickupCatalog.FindPickupIndex(highest));
            pickup.ignoreArtifactBasedPickupReplacements = self.ignoreArtifactPickupReplacements;

            PickupDropletController.CreatePickupDroplet(new GenericPickupController.CreatePickupInfo { pickup = pickup, pickerOptions = options, maxOptionCount = Mathf.Min(options.Length, self.maxOptions), rotation = Quaternion.identity, position = spawn.position, prefabOverride = self.pickupPrefab }, spawn.position, velocity);
        }

        private static PickupPickerController.Option[] RollRewardOptions(int count)
        {
            var run = Run.instance;
            var rng = new Xoroshiro128Plus(run.treasureRng.nextUlong);

            int interval = rewardMilestone.Value;
            bool upgraded = interval > 0 && trialsCompleted > 0 && trialsCompleted % interval == 0;

            var tiers = upgraded ? new[] { (pool: run.availableTier2DropList, weight: 80f, name: "T2"), (pool: run.availableTier3DropList, weight: 20f, name: "T3") }
                : new[] { (pool: run.availableTier1DropList, weight: 79.2f, name: "T1"), (pool: run.availableTier2DropList, weight: 19.8f, name: "T2"), (pool: run.availableTier3DropList, weight: 0.99f, name: "T3") };

            float totalWeight = tiers.Sum(t => t.weight);
            var chosen = new List<PickupIndex>();

            for (int attempts = 0; chosen.Count < count && attempts < count * 20; attempts++)
            {
                float roll = rng.nextNormalizedFloat * totalWeight;
                var tier = tiers[tiers.Length - 1];
                foreach (var t in tiers)
                {
                    roll -= t.weight;
                    if (roll <= 0f) { tier = t; break; }
                }

                var candidates = tier.pool.Where(p => !chosen.Contains(p)).ToList();
                if (candidates.Count == 0)
                    continue;

                var pick = rng.NextElementUniform(candidates);
                chosen.Add(pick);
            }

            return chosen
                .Select(p => new PickupPickerController.Option { available = true, pickup = new UniquePickup(p) }).ToArray();
        }
    }
}
