using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Objects.Types;
using ECommons.DalamudServices;
using Lumina.Excel.Sheets;

namespace YABOT.Features.BLU
{
    // a list with AvoidReflect leaves out the spells its target would send back.
    // the Status sheet has no flag for a reflect, the effect is server side: the ids below come from
    // the status descriptions ("reflecting", "countering") and are kept by hand
    public unsafe partial class ComboLists
    {
        // Reflect, Reflect L, Mantle of the Whorl, Magitek Field, Repelling Spray
        private static readonly HashSet<uint> ReflectsMagic = new() { 518, 2337, 1649, 477, 2166, 342, 556, 558 };

        // Counter, Repelling Spray, Push Back
        private static readonly HashSet<uint> ReflectsPhysical = new() { 519, 555, 557, 870 };

        // the seven elemental Counter statuses, Retaliation
        private static readonly HashSet<uint> ReflectsAll = new() { 948, 949, 950, 951, 952, 953, 954, 2184 };

        // Action.Aspect: 1 fire, 2 ice, 3 wind, 4 earth, 5 lightning, 6 water, 7 none
        private static readonly Dictionary<uint, byte[]> ReflectsAspects = new()
        {
            [1275] = new byte[] { 2, 5 }, // Fire Convergence
            [1276] = new byte[] { 1, 5 }, // Ice Convergence
            [1277] = new byte[] { 1, 2 }, // Lightning Convergence
        };

        // spells the spellbook shows as aimed at enemies. Action.AttackType is "magic" for buffs and heals
        // too, and CanTargetHostile is false for cones and point blank circles
        private static HashSet<uint>? _hitsEnemies;

        private static HashSet<uint> HitsEnemies => _hitsEnemies ??= Svc.Data.GetExcelSheet<AozAction>()
            .Where(a => a.Action.RowId != 0
                && Svc.Data.GetExcelSheet<AozActionTransient>().TryGetRow(a.RowId, out var shown) && shown.TargetsEnemy)
            .Select(a => a.Action.RowId)
            .ToHashSet();

        // ponytail: only the target is looked at, a cone or a circle can still clip another enemy with a
        // reflect up. a debuff with no damage (Off-guard) counts as a magic attack and is left out too
        private static bool Reflected(uint action, IBattleChara? target)
        {
            if (target == null || !HitsEnemies.Contains(action)) return false;

            var row = ActionRow(action);
            // AttackType 1 to 4 is slashing, piercing, blunt, shot. the rest is magic
            var typed = row.AttackType.RowId is >= 1 and <= 4 ? ReflectsPhysical : ReflectsMagic;
            return target.StatusList.Any(s =>
                ReflectsAll.Contains(s.StatusId)
                || typed.Contains(s.StatusId)
                || (ReflectsAspects.TryGetValue(s.StatusId, out var aspects) && aspects.Contains(row.Aspect)));
        }
    }
}
