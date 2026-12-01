using RoR2;
using System;
using System.Linq;
using System.Reflection;
using UnityEngine.Networking;

namespace ConfigurableTrialPlugin
{
    public partial class ConfigurableTrials
    {
        private static readonly FieldInfo trialSelectionField = typeof(DLC4TrialSelector).GetField("_trialSelection", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo canAddTrialMethod = typeof(DLC4TrialSelector).GetMethod("CanAddTrial", BindingFlags.NonPublic | BindingFlags.Instance);

        // trial blacklist
        private static bool IsVariantEnabled(string customName)
        {
            return !trialVariantToggle.TryGetValue(customName, out var entry) || entry.Value;
        }

        private bool DLC4TrialSelector_CanAddTrial(On.RoR2.DLC4TrialSelector.orig_CanAddTrial orig, DLC4TrialSelector self, SceneDef sceneDef)
        {
            if (!orig.Invoke(self, sceneDef))
                return false;

            if (SceneVariants.TryGetValue(sceneDef.cachedName, out var scene))
                return scene.variants.Any(v => IsVariantEnabled(v.id));

            return true;
        }

        private bool TrialVariantEventRelay_IsAvailableServer(On.RoR2.TrialVariantEventRelay.orig_IsAvailableServer orig, TrialVariantEventRelay self)
        {
            return orig.Invoke(self) && IsVariantEnabled(self.customName);
        }


        // stage refresh
        private void DLC4TrialSelector_RemoveTrialSceneFromCollectionServer(On.RoR2.DLC4TrialSelector.orig_RemoveTrialSceneFromCollectionServer orig, DLC4TrialSelector self, TrialController trialController)
        {
            orig.Invoke(self, trialController);

            if (!NetworkServer.active || !Run.instance)
                return;

            // if you put the stages back but don't reset the event flags that tag their completion, you just get softlocked into an empty map
            foreach (var variant in trialController.trialVariants)
            {
                if (variant.exhaustOnSuccess)
                    Run.instance.ResetEventFlag($"{variant.customName}_Exhausted");
            }

            if (self.IsAnyTrialAvailableServer())
                return;

            var selection = (WeightedSelection<SceneDef>)trialSelectionField.GetValue(self);
            var filter = (Func<SceneDef, bool>)Delegate.CreateDelegate(typeof(Func<SceneDef, bool>), self, canAddTrialMethod);

            self.trialsSceneCollection.AddToWeightedSelection(selection, filter);
        }
    }
}
