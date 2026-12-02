using ECommons.DalamudServices;
using FFXIVClientStructs.FFXIV.Client.Game;
using YABOT.FeaturesSetup;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace YABOT.Features.BLU
{
    public unsafe class LoomBehind : CommandFeature
    {
        private const uint Loom = 11401;
        private const float DefaultYalms = 1f;

        public override string Name => "Loom Behind Target";
        public override string Command { get; set; } = "/yloombehind";
        public override string HelpMessage => "Loom behind your target: /yloombehind [yalms], 1y from its center by default";
        public override bool ShowInHelp => true;
        // stays FeatureType.Commands (always on), BLU only gets the info line
        public override IEnumerable<FeatureType> AdditionalCategories => new[] { FeatureType.BLU };

        public override string Description =>
            "Adds /yloombehind [yalms]: casts Loom to a spot behind your target, 1y from its center by default, instead of under it.";

        protected override void OnCommand(List<string> args)
        {
            try
            {
                var yalms = DefaultYalms;
                if (args[0].Length > 0 && !float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out yalms))
                {
                    Svc.Chat.PrintError($"[YABOT] Usage: {Command} [yalms]");
                    return;
                }

                var me = Svc.Objects.LocalPlayer;
                if (me == null) return;

                var target = Svc.Targets.Target;
                if (target == null)
                {
                    Svc.Toasts.ShowError("Loom: no target.");
                    return;
                }

                // rotation 0 faces +Z, facing direction is (sin, cos)
                var pos = target.Position - new Vector3(MathF.Sin(target.Rotation), 0, MathF.Cos(target.Rotation)) * yalms;

                // UseActionLocation skips the range check UseAction does, the server just drops the cast
                if (Vector3.Distance(me.Position, pos) > ActionManager.GetActionRange(Loom))
                {
                    Svc.Toasts.ShowError("Loom: the spot behind the target is out of range.");
                    return;
                }

                ActionManager.Instance()->UseActionLocation(ActionType.Action, Loom, location: &pos);
            }
            catch (Exception e)
            {
                Svc.Log.Error(e, "LoomBehind");
            }
        }
    }
}
