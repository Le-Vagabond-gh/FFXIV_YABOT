using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using ECommons.DalamudServices;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using FFXIVClientStructs.FFXIV.Client.Game.InstanceContent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using YABOT.FeaturesSetup;

namespace YABOT.Features.UI
{
    public unsafe class AutoCloseGuildhestObjectives : BaseFeature
    {
        // same addon as the quest accept window, hence the guildhest check before closing
        private const string AddonName = "JournalAccept";

        public override string Name => "Auto-Close Guildhest Objectives";

        public override string Description => "Automatically closes the objectives window that opens at the start of a guildhest.";

        public override FeatureType FeatureType => FeatureType.UI;

        public override void Enable()
        {
            Svc.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, AddonName, OnSetup);
            base.Enable();
        }

        private void OnSetup(AddonEvent type, AddonArgs args)
        {
            TaskManager.EnqueueDelay(100);
            TaskManager.Enqueue(() => CloseWindow());
        }

        private static bool InGuildhest()
        {
            var ef = EventFramework.Instance();
            var director = ef == null ? null : ef->GetInstanceContentDirector();
            return director != null && director->InstanceContentType == InstanceContentType.GuildOrder;
        }

        private void CloseWindow()
        {
            try
            {
                if (!InGuildhest())
                    return;

                var addon = (AtkUnitBase*)Svc.GameGui.GetAddonByName(AddonName).Address;
                if (addon != null && addon->IsVisible)
                    addon->Close(true);
            }
            catch (System.Exception e)
            {
                Svc.Log.Error(e, "AutoCloseGuildhestObjectives");
            }
        }

        public override void Disable()
        {
            TaskManager.Abort();
            Svc.AddonLifecycle.UnregisterListener(OnSetup);
            base.Disable();
        }
    }
}
