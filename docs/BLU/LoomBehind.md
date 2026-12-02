# Loom Behind Target

Slash command (`/yloombehind [yalms]`) for Blue Mage: casts Loom to a spot behind your target instead of under it, like `/blueaction "Loom" <t>` does.

The spot is 1y from the target's center, on its back side. Pass a number to change the distance, `/yloombehind 3` for 3y.

"Behind" follows where the target is facing, not where you stand. If the spot is further than Loom's 15y range, nothing is cast and an error shows in the middle of the screen. Same when you have no target.

Macro example:

```
/micon "Loom" blueaction
/yloombehind
```
