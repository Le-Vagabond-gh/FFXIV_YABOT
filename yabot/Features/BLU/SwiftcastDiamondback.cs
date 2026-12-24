using ECommons.DalamudServices;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using YABOT.FeaturesSetup;
using YABOT.Helpers;

namespace YABOT.Features.BLU
{
    public unsafe class SwiftcastDiamondback : BaseFeature
    {
        private const uint Diamondback = 11424;
        private const uint Swiftcast = 7561;

        public override string Name => "Swiftcast Diamondback";

        public override string Description =>
            "Pressing Diamondback interrupts the current cast and uses Swiftcast first when it's available, so Diamondback comes out instantly.";

        public override FeatureType FeatureType => FeatureType.BLU;

        public override void Enable()
        {
            UseActionHook.Subscribe(OnUseAction);
            base.Enable();
        }

        public override void Disable()
        {
            UseActionHook.Unsubscribe(OnUseAction);
            base.Disable();
        }

        private bool OnUseAction(ActionManager* am, ActionType type, uint id, ulong target, ActionManager.UseActionMode mode)
        {
            if (type != ActionType.Action || id != Diamondback)
                return false;

            if (Svc.Objects.LocalPlayer is { IsCasting: true, CastActionId: not Diamondback })
            {
                // the cast only ends once the server acks the cancel, and until then both Swiftcast and
                // Diamondback are refused: swallow this press and replay it when the cast is gone.
                // a cancel that never goes through drops the replay, replaying mid-cast would loop here
                UIState.Instance()->Hotbar.CancelCast();
                TaskManager.Abort();
                TaskManager.Enqueue(() => Svc.Objects.LocalPlayer is not { IsCasting: true }, new(timeLimitMS: 1000, abortOnTimeout: true));
                TaskManager.Enqueue(() => { ActionManager.Instance()->UseAction(ActionType.Action, Diamondback, target); });
                return true;
            }

            // status 0 = usable right now: off cooldown, not mid-cast, and on a job that has it
            if (am->GetActionStatus(ActionType.Action, Swiftcast) == 0)
                am->UseAction(ActionType.Action, Swiftcast);

            // don't swallow the press here: Diamondback goes in the game's action queue behind Swiftcast
            return false;
        }
    }
}
