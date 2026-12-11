using System;
using System.Linq;
using ECommons.GameHelpers;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace YABOT.Features.BLU
{
    // a sequence list with Reserve keeps its spells out of the priority lists: a cooldown spent on
    // filler 10s before the opener is ready is missing from the opener
    public unsafe partial class ComboLists
    {
        // trials, raids and alliance raids, whatever the number of players in them
        private static bool BigDuty =>
            Content.ContentFinderConditionRow?.ContentMemberType.ValueNullable?.MembersPerParty >= 8;

        // seconds before the spell is back with every charge
        private static float UntilFull(uint action)
        {
            var am = ActionManager.Instance();
            return MathF.Max(am->GetRecastTime(ActionType.Action, action) - am->GetRecastTimeElapsed(ActionType.Action, action), 0);
        }

        // the sequence is ready once all of its spells are
        private static float ReadyIn(ComboList list) =>
            list.Entries.Where(e => Slotted(e.Action)).Select(e => UntilFull(e.Action)).DefaultIfEmpty(0).Max();

        // cast now, the spell wouldn't be back when a sequence that holds it is ready
        private bool Reserved(uint action)
        {
            // abilities only. the filler between two openers is made of spells on the GCD, and Winged
            // Reprobation only starts its recast on the fourth cast: its two last ones belong to the filler
            if (!IsAbility(action) || !BigDuty) return false;

            var back = UntilFull(action) + ActionRow(action).Recast100ms / 10f;
            return Config.Lists.Any(l => l.Enabled && l.Sequence && l.Reserve && RoleUp(l)
                && l.Entries.Any(e => e.Action == action) && ReadyIn(l) < back);
        }
    }
}
