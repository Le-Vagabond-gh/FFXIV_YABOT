using FFXIVClientStructs.FFXIV.Client.Game;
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
            "Pressing Diamondback uses Swiftcast first when it's available, so Diamondback comes out instantly.";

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

        private bool OnUseAction(ActionManager* am, ActionType type, uint id, ulong target)
        {
            // status 0 = usable right now: off cooldown, not mid-cast, and on a job that has it
            if (type == ActionType.Action && id == Diamondback && am->GetActionStatus(ActionType.Action, Swiftcast) == 0)
                am->UseAction(ActionType.Action, Swiftcast);

            // never swallow the press: Diamondback goes in the game's action queue behind Swiftcast
            return false;
        }
    }
}
