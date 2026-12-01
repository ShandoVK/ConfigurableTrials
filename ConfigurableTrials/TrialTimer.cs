using RoR2;
using System.Reflection;
using UnityEngine.Networking;

namespace ConfigurableTrialPlugin
{
    public partial class ConfigurableTrials
    {

        private static readonly PropertyInfo timeTilDoomsday = typeof(DoomTimer).GetProperty("timeUntilFailure", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo timePause = typeof(DoomTimer).GetField("pauseTime", BindingFlags.NonPublic | BindingFlags.Instance);
        private static DLC4TrialSelector activeTrialSelector;
        private static float bossRushLeftoverTime;

        private void DLC4TrialSelector_Awake(On.RoR2.DLC4TrialSelector.orig_Awake orig, DLC4TrialSelector self)
        {
            orig.Invoke(self);
            activeTrialSelector = self;

            if (NetworkServer.active)
                self.SetRemainingTrialTimeServer(startingTimer.Value);
        }

        private void Run_AdvanceStage(On.RoR2.Run.orig_AdvanceStage orig, Run self, SceneDef nextScene)
        {
            int stagePrev = self.stageClearCount;
            int loopPrev = self.loopClearCount;

            orig.Invoke(self, nextScene);

            if (!NetworkServer.active || !activeTrialSelector)
                return;

            float bonus = 0f;
            if (self.stageClearCount > stagePrev)
                bonus += timeAddedStage.Value;
            if (self.loopClearCount > loopPrev)
                bonus += timeAddedLoop.Value;

            if (bonus <= 0f)
                return;

            float remaining = activeTrialSelector.GetRemainingTrialTimeServer();

            // ritual portal disables at 0s in vanilla, it probably is due to some flag or something
            if (remaining <= 0f)
                return;

            activeTrialSelector.SetRemainingTrialTimeServer(remaining + bonus);
        }

        private void DoomTimer_HideTimersServer(On.RoR2.DoomTimer.orig_HideTimersServer orig, DoomTimer self)
        {
            if (timeAddedBossRush.Value && NetworkServer.active)
            {
                var deadlineBoxed = timeTilDoomsday.GetValue(self);
                if (deadlineBoxed != null)
                {
                    var deadline = (Run.FixedTimeStamp)deadlineBoxed;
                    var timePaused = (Run.FixedTimeStamp)timePause.GetValue(self);

                    float timeLeftover;
                    if (timePaused.isNegativeInfinity)
                        timeLeftover = deadline.timeUntilClamped;
                    else
                        timeLeftover = deadline.t - timePaused.t;

                    if (timeLeftover > 0f)
                        bossRushLeftoverTime = timeLeftover;
                }
            }

            orig(self);
        }

        private void ChampRush_CompleteReaperFight(On.RoR2.ChampRushMissionController.orig_CompleteReaperFight orig, ChampRushMissionController self)
        {
            orig(self);

            float timeLeftover = bossRushLeftoverTime;
            bossRushLeftoverTime = 0f;

            if (!timeAddedBossRush.Value || timeLeftover <= 0f || !NetworkServer.active || !activeTrialSelector)
                return;

            float trialTimer = activeTrialSelector.GetRemainingTrialTimeServer();
            if (trialTimer > 0f)
                activeTrialSelector.SetRemainingTrialTimeServer(trialTimer + timeLeftover);
        }
    }
}
