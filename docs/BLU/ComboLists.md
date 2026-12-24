# Combo Lists

Attach a list of spells to a Blue Mage spell, so one button plays a whole rotation or an opener. A list is one of two types:

- Priority: each press casts the first spell of the list that can go out
- Sequence: each press casts the next spell of the list, in order

While Phantom Flurry is being channeled, a press on a list's spell does nothing, so mashing the button doesn't cut it short. Move to end it early.

## Building a list

In the feature's settings, pick the spell the list hangs off with "New list on spell...", then add spells to it with "Add a spell...". Drag a spell by its handle and drop it on another one to reorder them. The type is picked next to "Enabled", a new list is a priority list. Any spell of the Blue Magic spellbook can be added, and so can the caster role actions (Lucid Dreaming, Swiftcast...).

"Base spell" moves a list to another spell, keeping its content.

"Roles" limits a list to some ways of playing Blue Mage. Tick one or several: the list then only runs while you have the status of one of them, and its spell is cast as usual the rest of the time. The same list can serve as DPS and as healer, for example.

- None: the list always runs
- Tank: Mighty Guard is up
- DPS: Aetheric Mimicry from a DPS is up
- Healer: Aetheric Mimicry from a healer is up

The ready-made lists come with their role set.

Two lists on the same spell can't share a role: a role held by another list of that spell is greyed out.

A spell can carry one list per role, a tank list and a DPS list on the same button for example. The list of the role you are in goes before the one without a role.

The buttons at the top add a ready-made list that you can then edit. Each is greyed out while its spell already has a list for that role.

- "Create default tank Goblin Punch list": Mortal Flame on a boss, cooldowns, then debuffs and damage over time, Goblin Punch the rest of the time, with Electrogenesis and Sonic Boom when the target is out of melee range
- "Create default DPS Winged Reprobation opener": a sequence list with the Winged Reprobation Moon Flute opener, from Whistle and Tingle before the pull to Phantom Flurry
- "Create default DPS Mortal Flame opener": the same opener for the player who applies Mortal Flame, with Bristle and Mortal Flame in place of the two Winged Reprobation. Only for the first Moon Flute, the Winged Reprobation opener is used after that
- "Create default DPS Sonic Boom list": what to cast between two Moon Flute bursts. The Rose of Destruction on cooldown, Whistle and Tingle before each Winged Reprobation, Song of Torment and your damage over time kept up, Sonic Boom the rest of the time
- "Create default Final Sting sequence": a sequence list for a fully buffed Final Sting, for any role. Off-guard, Whistle, Tingle, Moon Flute, Swiftcast, then Final Sting. Off-guard, Whistle and Tingle are skipped when their status is already up

"Avoid reflects" keeps a list from casting a spell into a target that would send it back. While the target has a reflect status up, the spells it covers are skipped like a spell whose condition isn't met, and the base spell of a priority list isn't cast either: the press does nothing. Only spells aimed at enemies are concerned, buffs and heals always go out.

- magic spells: Reflect, Reflect L, Mantle of the Whorl, Magitek Field, Repelling Spray (magic)
- physical spells: Counter, Repelling Spray (physical), Push Back
- spells of an element: Fire, Ice and Lightning Convergence each reflect the two other elements of the three
- every spell: Burning, Freezing, Cutting, Burying, Drowning, Shocking and Unrelenting Counter, Retaliation

Only your target is looked at. A cone or a circle can still hit another enemy that reflects, and an enemy that reflects without showing a status can't be seen.

Deleting a list, a spell or a condition takes Ctrl+click on its delete button, a plain click does nothing.

## Priority lists

The top spell has the highest priority. On each press, a spell of the list is skipped when:

- it's on cooldown
- it isn't on your active spell list
- it needs a target and you have none, or the target is out of range or out of sight
- one of its conditions isn't met

When every spell of the list is skipped, the spell you pressed is cast. If it needs a target and you have none, the press is handled by the game as usual.

Untick "When none is, cast ..." to have the press do nothing instead. That's how a spell recasts itself until a status shows up: for example a list on Condensed Libra, with Condensed Libra as its only spell under the condition Physical Attenuation missing, casts Libra until the target has Physical Attenuation, then stops.

Once a spell with a Charges condition has started spending its charges, it goes before the rest of the list until they are gone, as long as your presses are less than 3 seconds apart.

## Sequence lists

Each press casts the next spell of the list. The list only moves on once the spell has really been cast: if a cast is interrupted, the next press tries the same spell again, from half a second after the cast started.

A spell is skipped when it isn't on your active spell list, when one of its conditions isn't met, or when it won't be off cooldown within 3 seconds. An ability, the kind weaved between two spells (Feather Rain, J Kick, Swiftcast...), is skipped as soon as it isn't ready: waiting for it would cut into the time left for the rest of the list. A spell that only waits for the end of the recast, for a target or for the target to be in range is not skipped: the press does nothing until it can go out.

The same spell can be in the list several times, Surpanakha four times in a row for example.

The list starts over from the top after 15 seconds without a cast. Once the last spell is cast, presses do nothing until then. The spell the list hangs off is not cast on its own, put it in the list where it belongs.

"Reserve spells" keeps the abilities of a sequence list for that sequence. In a duty made for 8 players or more, a priority list skips an ability of the sequence when casting it now would leave it on cooldown at the moment the sequence is ready again. The sequence counts as ready once every one of its active spells is off cooldown, Surpanakha with all its charges.

With an opener that comes back every 2 minutes, Feather Rain and its 30 seconds of recast is left alone for the last 30 seconds before the opener, and all the time it is ready. An ability with a 2 minute recast is never cast outside the opener.

Only abilities are reserved, the ones weaved between two spells (Feather Rain, J Kick, Nightbloom, Surpanakha, Swiftcast...). Spells cast on the recast, Winged Reprobation and The Rose of Destruction included, are never held back, and neither is the base spell of a priority list. Pressing a reserved ability on your hotbar still casts it. The list has to be enabled and running for your role.

## Spells and targets

While you are a Blue Mage, the settings mark in red the spells that aren't on your active spell list, the base spell included: a base spell that isn't active can't be pressed at all.

Spells that can hit an enemy are cast on your target, everything else is cast on yourself. Spells placed on the ground (Feather Rain...) are put on your target's spot, without the placement circle, and need a target in range like the others.

Spells that start on you, cones and point blank circles like Breath of Magic, have no cast range: they are cast even when the target is too far to be hit. Give them a Target distance condition.

## Conditions

A spell can have any number of conditions, and all of them must be met:

- My buff: a status on you is missing or has less than a number of seconds left, or is up for more than a number of seconds
- Target debuff: same, for a status on your target
- My MP: at or below a percentage, or above it
- Target distance: at or below a number of yalms, or above it, measured to the edge of the target's hitbox
- Target: is a boss, or is not
- Spell: another spell is ready, or is on cooldown. A spell that isn't on your active spell list is never ready
- Charges: the spell waits until it has that many charges stored, then each press uses one until none is left

Spells that are cast for a buff or a debuff (Off-guard, Bristle, Mighty Guard, Breath of Magic...) come with their condition already filled in when you add them: the status is missing. Condensed Libra comes with one condition per attenuation it can apply (Astral, Umbral, Physical), all missing, so it isn't recast while any of them is up. Remove two of them to keep recasting it until you get the one you want. Surpanakha comes with Charges set to 4, so its four charges go out one after the other. Change or remove these like any other.

Use 0 seconds for a plain "missing" or "up". "mine only" ignores statuses applied by other players. It can't be ticked for Mortal Flame: a target only ever has one, whoever cast it.

The status picker lists what is on you or your target right now first, which is the easy way to find the right one: cast the spell once, then pick its status from the top of the list.

## Example

A list on Goblin Punch with:

1. Off-guard, when Target debuff Off-guard is missing
2. Breath of Magic, when Target debuff Breath of Magic is missing (mine only) and Target distance is at or below 10
3. Lucid Dreaming, when My MP is at or below 60%
4. J Kick
5. Triple Trident

keeps Off-guard and your Breath of Magic on the target, uses Lucid Dreaming when MP gets low, uses J Kick and Triple Trident on cooldown, and casts Goblin Punch the rest of the time.

## Notes

Lists only run while you are a Blue Mage. They only take over button presses: a macro line casting a list's spell (`/ac`, `/blueaction`) casts that spell as usual.

A press made during a cast or a recast is held for half a second, like the game's own action queue.

With WrathCombo installed, and for as long as this feature is enabled:

- its Blue Mage combos are disabled, whatever job you are on: a list's pick is cast as is. WrathCombo greys out Blue Mage with "disabled due to update" (its own wording for a job it leaves alone, nothing was updated)
- its auto-rotation is off while you are a Blue Mage, so it no longer costs frame time in fights with many enemies. WrathCombo shows it as controlled by YABOT, and it is back as you had it set when you change job

Both are back to normal when the feature is disabled. The settings of this feature say so when WrathCombo is detected.
