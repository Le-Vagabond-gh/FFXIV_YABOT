using System.Collections.Generic;
using ECommons.DalamudServices;

namespace YABOT.Features.BLU
{
    // ready-made lists offered at the top of the settings, and the conditions a spell starts with
    public unsafe partial class ComboLists
    {
        private const uint GoblinPunch = 34563, SonicBoom = 18308, WingedReprobation = 34576, FinalSting = 11407, MortalFlame = 34579, Bristle = 11393, PhantomFlurry = 23288;

        // tank setup: Mortal Flame on a boss, cooldowns, then the debuffs and damage over time, Goblin Punch as the filler
        private static ComboList DefaultTankGoblinPunch() => new()
        {
            Trigger = GoblinPunch,
            Roles = { Role.Tank },
            Entries =
            {
                Spell(34579, Missing(ConditionKind.TargetStatus, MortalFlameStatus), new Condition { Kind = ConditionKind.TargetIsBoss }), // Mortal Flame
                Spell(23290), // Nightbloom
                Spell(11426), // Feather Rain
                Spell(18325), // J Kick
                Spell(18323, new Condition { Kind = ConditionKind.Charges, Value = 4 }), // Surpanakha
                Spell(18305), // Magic Hammer
                Spell(11388, Missing(ConditionKind.TargetStatus, 1715), Within(8)), // Bad Breath -> Malodorous
                Spell(7562, new Condition { Kind = ConditionKind.Mp, Value = 75 }), // Lucid Dreaming
                Spell(34567, Missing(ConditionKind.TargetStatus, 3712, mine: true), Within(10)), // Breath of Magic
                Spell(18320, Missing(ConditionKind.MyStatus, 2120)), // Devour -> HP Boost
                Spell(11386, Missing(ConditionKind.TargetStatus, 1714, mine: true)), // Song of Torment -> Bleeding
                // out of melee range, where Goblin Punch can't reach
                Spell(18298, Beyond(3)), // Electrogenesis
                Spell(SonicBoom, Beyond(3)),
            },
        };

        // DPS filler between two Moon Flute bursts, after mage.blue's priority: The Rose of Destruction on
        // cooldown, each Winged Reprobation behind a Whistle and a Tingle, the damage over time kept up
        private static ComboList DefaultDpsSonicBoom() => new()
        {
            Trigger = SonicBoom,
            Roles = { Role.Dps },
            Entries =
            {
                Spell(23275), // The Rose of Destruction
                Spell(18309, Missing(ConditionKind.MyStatus, 2118), Ready(WingedReprobation)), // Whistle -> Harmonized
                Spell(23265, Missing(ConditionKind.MyStatus, 2492), Ready(WingedReprobation)), // Tingle -> Tingling
                Spell(WingedReprobation),
                Spell(11386, Missing(ConditionKind.TargetStatus, 1714, mine: true)), // Song of Torment -> Bleeding
                // whichever of the two is in the active spells
                Spell(34567, Missing(ConditionKind.TargetStatus, 3712, mine: true), Within(10)), // Breath of Magic
                Spell(34579, Missing(ConditionKind.TargetStatus, MortalFlameStatus)), // Mortal Flame
            },
        };

        // mage.blue's Moon Flute openers, started with Whistle 2 GCDs before the pull. they only differ by
        // the two GCDs around Feather Rain and Sea Shanty
        private static ComboList DefaultOpenerWingedReprobation() =>
            MoonFluteOpener(WingedReprobation, WingedReprobation, WingedReprobation);

        // the first opener of whoever applies Mortal Flame, the Winged Reprobation one comes after
        private static ComboList DefaultOpenerMortalFlame() =>
            MoonFluteOpener(MortalFlame, Bristle, MortalFlame);

        private static ComboList MoonFluteOpener(uint trigger, uint firstGcd, uint secondGcd) => new()
        {
            Trigger = trigger,
            Sequence = true,
            Roles = { Role.Dps },
            Entries =
            {
                Spell(18309), // Whistle
                Spell(23265), // Tingle
                Spell(23275), // The Rose of Destruction
                // J Kick's long animation lock delays the next spell by 0.6s: before Moon Flute that
                // time isn't taken out of Waxing Nocturne
                Spell(18325), // J Kick
                Spell(11415), // Moon Flute
                Spell(23264), // Triple Trident
                Spell(23290), // Nightbloom
                Spell(firstGcd),
                Spell(11426), // Feather Rain
                Spell(34580), // Sea Shanty
                Spell(secondGcd),
                Spell(11429), // Shock Strike
                Spell(34582), // Being Mortal
                Spell(Bristle),
                Spell(7561),  // Swiftcast
                Spell(18323), Spell(18323), Spell(18323), Spell(18323), // Surpanakha
                Spell(23285), // Matra Magic
                Spell(23288), // Phantom Flurry
            },
        };

        // fully buffed Final Sting. Moon Flute goes last of the buffs, its 15s have to cover the sting.
        // a buff already up is skipped. no Basic Instinct: it can't be cast in a party and a step that
        // can't go out blocks the sequence
        private static ComboList DefaultFinalSting() => new()
        {
            Trigger = FinalSting,
            Sequence = true,
            Entries =
            {
                Spell(11411, Missing(ConditionKind.TargetStatus, 1717)), // Off-guard
                Spell(18309, Missing(ConditionKind.MyStatus, 2118)), // Whistle -> Harmonized
                Spell(23265, Missing(ConditionKind.MyStatus, 2492)), // Tingle -> Tingling
                Spell(11415), // Moon Flute
                Spell(7561),  // Swiftcast
                Spell(FinalSting),
            },
        };

        // spell -> the status it is cast for, and whether only your own counts (damage over time).
        // the game data doesn't link a spell to its status, ids are checked against the Status sheet
        private static readonly Dictionary<uint, (uint Status, bool Mine)> AppliedStatus = new()
        {
            [11411] = (1717, false), // Off-guard
            [11421] = (1721, false), // Peculiar Light
            [34578] = (3642, false), // Candy Cane
            [34567] = (3712, true),  // Breath of Magic
            [34579] = (MortalFlameStatus, false), // Mortal Flame
            [11388] = (1715, false), // Bad Breath -> Malodorous (damage down)
            [11386] = (1714, true),  // Song of Torment -> Bleeding
            [11393] = (1716, false), // Bristle -> Boost
            [18309] = (2118, false), // Whistle -> Harmonized
            [23265] = (2492, false), // Tingle -> Tingling
            [18320] = (2120, false), // Devour -> HP Boost
            [11417] = (1719, false), // Mighty Guard
            [11410] = (1737, false), // Toad Oil
            [11418] = (1720, false), // Ice Spikes
            [11431] = (1724, false), // Veil of the Whorl
            [11424] = (1722, false), // Diamondback
            [18304] = (2114, false), // Gobskin
            [18315] = (2119, false), // Cactguard
            [23272] = (2495, false), // Angel's Snack
            [23273] = (2496, false), // Chelonian Gate
            [23276] = (2498, false), // Basic Instinct
            [23280] = (2500, false), // Dragon Force
            [34565] = (3631, false), // Schiltron
        };

        private static readonly Dictionary<uint, uint[]> AppliedOneOf = new()
        {
            [18321] = [2121, 2122, 2123], // Condensed Libra -> Astral, Umbral or Physical Attenuation
        };

        // a spell cast for its status starts with "that status is missing", so it isn't recast while it's up
        private static Entry NewEntry(uint action)
        {
            var entry = new Entry { Action = action };
            var row = ActionRow(action);

            // Surpanakha: only worth starting with every charge stored
            if (row.MaxCharges > 1)
                entry.Conditions.Add(new Condition { Kind = ConditionKind.Charges, Value = row.MaxCharges });

            // spells that put one status out of several on the target: not recast while any of them is up
            if (AppliedOneOf.TryGetValue(action, out var statuses))
                foreach (var status in statuses)
                    entry.Conditions.Add(Missing(ConditionKind.TargetStatus, status));

            if (!AppliedStatus.TryGetValue(action, out var applied)) return entry;

            // StatusCategory 2 is detrimental: it goes on the target
            var debuff = Svc.Data.GetExcelSheet<Lumina.Excel.Sheets.Status>().GetRow(applied.Status).StatusCategory == 2;
            entry.Conditions.Add(Missing(debuff ? ConditionKind.TargetStatus : ConditionKind.MyStatus, applied.Status, applied.Mine));

            // a debuff from a spell that starts on you (Breath of Magic): nothing stops the cast when
            // the target is out of the area
            if (debuff && !row.CanTargetHostile && row.EffectRange > 0)
                entry.Conditions.Add(Within(row.EffectRange));

            return entry;
        }

        private static Condition Ready(uint action) =>
            new() { Kind = ConditionKind.SpellReady, Action = action };

        private static Entry Spell(uint action, params Condition[] conditions) =>
            new() { Action = action, Conditions = new List<Condition>(conditions) };

        private static Condition Missing(ConditionKind kind, uint status, bool mine = false) =>
            new() { Kind = kind, Status = status, Mine = mine };

        private static Condition Beyond(float yalms) =>
            new() { Kind = ConditionKind.TargetDistance, Above = true, Value = yalms };

        private static Condition Within(float yalms) =>
            new() { Kind = ConditionKind.TargetDistance, Value = yalms };
    }
}
