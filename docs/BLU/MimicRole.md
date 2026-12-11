# Mimic Role

Slash command (`/mimic <t|h|d>`) for Blue Mage: casts Aetheric Mimicry on the nearest player with a tank, healer or DPS job, so you don't have to find and target one yourself. `tank`, `heal`, `healer` and `dps` work too.

`/mimic` on its own opens a small prompt at the mouse cursor with a tank, a healer and a DPS mask. Click a role to cast, click anywhere else or press Escape to dismiss it.

Any player around you counts, party member or not. Other Blue Mages count as DPS. The usual Aetheric Mimicry rules still apply, so the player has to be in range.

If you already have a mimicry, it is removed first, so the cast always gives you the new role instead of toggling the current one off. Nothing is removed when the player is out of range or out of sight.

The chat line confirming the mimicry also tells you what the job tasted like. A given player on a given job tastes the same all day, and may taste different tomorrow.

Based on [MimicryHelper](https://github.com/RedMage1993/MimicryHelper) by RedMage1993, without the button window. Both use the same `/mimic` command, so this tweak is disabled while MimicryHelper is loaded.
