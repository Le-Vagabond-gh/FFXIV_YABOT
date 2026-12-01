using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Command;
using ECommons.DalamudServices;
using ECommons.Reflection;
using FFXIVClientStructs.FFXIV.Client.Game;
using YABOT.FeaturesSetup;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace YABOT.Features.BLU
{
    // same idea as MimicryHelper by RedMage1993 (https://github.com/RedMage1993/MimicryHelper)
    public unsafe class MimicRole : BaseFeature
    {
        private const string CommandName = "/mimic";
        private const string OriginalPluginName = "mimicryHelper";
        private const uint AethericMimicry = 18322;
        private const uint BlueMageJobId = 36;

        // ClassJob.Role: 1 tank, 2 melee dps, 3 ranged dps, 4 healer
        private static readonly Dictionary<string, byte[]> Roles = new()
        {
            ["t"] = [1], ["tank"] = [1],
            ["d"] = [2, 3], ["dps"] = [2, 3],
            ["h"] = [4], ["heal"] = [4], ["healer"] = [4],
        };

        public override string Name => "Mimic Role";

        public override string Description =>
            "Adds /mimic <t|h|d>: casts Aetheric Mimicry on the nearest player with a tank, healer or DPS job, party member or not.";

        public override FeatureType FeatureType => FeatureType.BLU;

        public override IEnumerable<(string Command, string Aliases, string Description)> CommandReferences =>
            new[] { (CommandName, "<t|h|d>", "Cast Aetheric Mimicry on the nearest tank, healer or DPS.") };

        // MimicryHelper registers the same command, whichever loads first owns it
        public override bool FeatureDisabled
        {
            get => !Enabled && (DalamudReflector.TryGetDalamudPlugin(OriginalPluginName, out _, suppressErrors: true, ignoreCache: false)
                || Svc.Commands.Commands.ContainsKey(CommandName));
            protected set { }
        }

        public override string DisabledReason
        {
            get => $"{CommandName} is already registered by another plugin (MimicryHelper).";
            set { }
        }

        public override void Enable()
        {
            Svc.Commands.AddHandler(CommandName, new CommandInfo(OnCommand)
            {
                HelpMessage = "Cast Aetheric Mimicry on the nearest player of a role: /mimic <t|h|d>",
                ShowInHelp = true,
            });
            base.Enable();
        }

        public override void Disable()
        {
            Svc.Commands.RemoveHandler(CommandName);
            base.Disable();
        }

        private void OnCommand(string cmd, string argStr)
        {
            try
            {
                if (!Roles.TryGetValue(argStr.Trim().ToLowerInvariant(), out var roles))
                {
                    Svc.Chat.PrintError($"[YABOT] Usage: {CommandName} <t|h|d>");
                    return;
                }

                var me = Svc.Objects.LocalPlayer;
                if (me == null) return;

                // a blue mage has a dps role but gives no mimicry
                var target = Svc.Objects.OfType<IPlayerCharacter>()
                    .Where(p => p.GameObjectId != me.GameObjectId
                        && p.ClassJob.IsValid
                        && p.ClassJob.RowId != BlueMageJobId
                        && roles.Contains(p.ClassJob.Value.Role))
                    .MinBy(p => Vector3.DistanceSquared(p.Position, me.Position));

                if (target == null)
                {
                    Svc.Chat.PrintError("[YABOT] No player of that role nearby to mimic.");
                    return;
                }

                var job = target.ClassJob.Value.Abbreviation.ToString();
                if (ActionManager.Instance()->UseAction(ActionType.Action, AethericMimicry, target.GameObjectId))
                    Svc.Chat.Print($"[YABOT] Mimicking {target.Name} ({job}).");
                else
                    Svc.Chat.PrintError($"[YABOT] Could not cast Aetheric Mimicry on {target.Name} ({job}).");
            }
            catch (Exception e)
            {
                Svc.Log.Error(e, "MimicRole");
            }
        }
    }
}
