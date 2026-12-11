using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Command;
using ECommons.DalamudServices;
using ECommons.Reflection;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using YABOT.FeaturesSetup;
using YABOT.UI;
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

        // Aetheric Mimicry: Tank, DPS, Healer
        private static readonly uint[] MimicryStatuses = [2124, 2125, 2126];

        // ClassJob.Role: 1 tank, 2 melee dps, 3 ranged dps, 4 healer
        private static readonly Dictionary<string, byte[]> Roles = new()
        {
            ["t"] = [1], ["tank"] = [1],
            ["d"] = [2, 3], ["dps"] = [2, 3],
            ["h"] = [4], ["heal"] = [4], ["healer"] = [4],
        };

        private const string PromptId = "###YABOT_MimicPrompt";

        // images are embedded from yabot/Resources
        private static readonly (string Label, string Role, string Image)[] PromptButtons =
            [("Tank", "t", "blu_tank"), ("Healer", "h", "blu_heal"), ("DPS", "d", "blu_dps")];

        private Overlays Overlay = null!;
        private bool promptRequested;
        private bool promptOpen;

        public override string Name => "Mimic Role";

        public override string Description =>
            "Adds /mimic <t|h|d>: casts Aetheric Mimicry on the nearest player with a tank, healer or DPS job, party member or not. Without a role, /mimic asks which one.";

        public override FeatureType FeatureType => FeatureType.BLU;

        public override IEnumerable<(string Command, string Aliases, string Description)> CommandReferences =>
            new[] { (CommandName, "[t|h|d]", "Cast Aetheric Mimicry on the nearest tank, healer or DPS. Without a role, asks which one.") };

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
                HelpMessage = "Cast Aetheric Mimicry on the nearest player of a role: /mimic [t|h|d], no role opens a prompt",
                ShowInHelp = true,
            });
            Overlay = new(this);
            base.Enable();
        }

        public override void Disable()
        {
            Svc.Commands.RemoveHandler(CommandName);
            promptRequested = promptOpen = false;
            if (Overlay != null)
            {
                P.Ws.RemoveWindow(Overlay);
                Overlay = null!;
            }
            base.Disable();
        }

        public override bool DrawConditions() => promptRequested || promptOpen;

        public override void Draw()
        {
            // OpenPopup and BeginPopup have to share an ID stack, so the request is deferred to here
            if (promptRequested)
            {
                ImGui.OpenPopup(PromptId);
                promptRequested = false;
                promptOpen = true;
            }

            if (!ImGui.BeginPopup(PromptId))
            {
                promptOpen = false;
                return;
            }

            var assembly = typeof(MimicRole).Assembly;
            foreach (var (label, role, image) in PromptButtons)
            {
                // text button until the image is loaded. drawn at half size, an exact 2:1 so it stays sharp
                var tex = Svc.Texture.GetFromManifestResource(assembly, $"YABOT.Resources.{image}.png").GetWrapOrDefault();
                var clicked = tex != null
                    ? ImGui.ImageButton(tex.Handle, tex.Size / 2)
                    : ImGui.Button(label);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(label);
                if (clicked)
                {
                    Mimic(Roles[role]);
                    ImGui.CloseCurrentPopup();
                }
                ImGui.SameLine();
            }

            // keyboard nav is off in Dalamud, so escape doesn't close popups on its own
            if (ImGui.IsKeyPressed(ImGuiKey.Escape))
                ImGui.CloseCurrentPopup();

            ImGui.EndPopup();
        }

        private void OnCommand(string cmd, string argStr)
        {
            var arg = argStr.Trim().ToLowerInvariant();
            if (arg.Length == 0)
                promptRequested = true;
            else if (Roles.TryGetValue(arg, out var roles))
                Mimic(roles);
            else
                Svc.Chat.PrintError($"[YABOT] Usage: {CommandName} [t|h|d]");
        }

        private static readonly ECommons.Automation.NeoTaskManager.TaskManagerConfiguration CastWait = new() { TimeLimitMS = 3000 };

        // by job abbreviation, anything not listed (base classes, new jobs) gets the bland ones
        private static readonly string[] BlandFlavours = ["chicken", "nothing in particular", "tap water"];

        private static readonly Dictionary<string, string[]> Flavours = new()
        {
            ["PLD"] = ["holy water", "shield polish", "vanilla, the hallowed kind",
                "incense", "a sword oath, lightly salted", "the hit meant for someone else"],
            ["WAR"] = ["raw steak", "blood and protein powder", "an entire wheel of cheese",
                "iron", "rage, medium rare", "inner beast, a bit gamey"],
            ["DRK"] = ["licorice", "99% dark chocolate", "black coffee, no sugar, no joy",
                "squid ink", "salt, from the tears", "the abyss, well done"],
            ["GNB"] = ["gunpowder", "cartridge brass", "burnt leather",
                "spent casings", "hot sauce, no mercy", "aftershave"],
            ["WHM"] = ["marshmallow", "lilies", "lilies, with a hint of blood",
                "pure white sugar", "whipped cream", "glare, sugar-free"],
            ["SCH"] = ["old books", "fairy dust", "ink and student debt",
                "chalk", "an energy drink, already drained", "a fairy's homework"],
            ["AST"] = ["stardust", "starfruit", "cardboard, it was the wrong card",
                "fortune cookie", "moon cheese", "sun-dried gravity"],
            ["SGE"] = ["herbal tea", "antiseptic", "cough syrup",
                "eucalyptus", "bitter medicine", "a philosophy lecture"],
            ["MNK"] = ["sweat", "protein shake", "a knuckle sandwich",
                "bandage tape", "greased lightning", "six chakras, lightly bruised"],
            ["DRG"] = ["the floor", "dragon fruit", "floor tiles, again",
                "lance oil", "leftover wyrm", "a mistimed jump"],
            ["NIN"] = ["mud", "smoke bomb", "rabbit, somehow",
                "frog legs", "star anise", "shadow, very lean"],
            ["SAM"] = ["green tea", "sake", "cherry blossom",
                "plum wine", "rice ball", "cold steel"],
            ["RPR"] = ["pomegranate", "grave soil", "plum, with a void aftertaste",
                "blackberry", "communion wine", "the harvest, slightly overripe"],
            ["VPR"] = ["venom", "snake oil", "twice-fried snake",
                "antivenom", "serpent's tail soup", "two blades of mint"],
            ["BRD"] = ["honey mead", "wood and catgut", "a song that won't leave",
                "rosin", "campfire smoke", "the wanderer's last ration"],
            ["MCH"] = ["machine oil", "hot metal", "battery acid",
                "drill bits", "wildfire, extra spicy", "exhaust fumes, royal grade"],
            ["DNC"] = ["glitter", "cotton candy", "feathers",
                "rose petals", "sequins", "a standard finish, sweet"],
            ["BLM"] = ["burnt toast", "ashes", "ice cream, then burnt toast",
                "ozone", "frostbite", "an umbral ice lolly"],
            ["SMN"] = ["carbuncle fur", "ruby rock candy", "three flavours on rotation",
                "phoenix down", "emerald mint", "bahamut, flame-grilled"],
            ["RDM"] = ["red wine", "rose water", "black and white pepper, in equal amounts",
                "crimson jam", "verstone candy", "strawberry and fencing chalk"],
            ["PCT"] = ["wet paint", "crayons", "turpentine",
                "pom pudding", "rainbow sherbet", "a moogle, in oils"],
            ["BLU"] = ["blueberry", "everything it ever ate", "whatever that monster was", "morbol, breath included",
                "cactuar juice", "blue cheese", "a spell nobody farmed"],
        };

        // same player on the same job tastes the same all day. FNV-1a because string.GetHashCode
        // is seeded per process, the flavour would change on every game restart
        private static string Flavour(string job, string who)
        {
            var flavours = Flavours.GetValueOrDefault(job, BlandFlavours);
            var hash = $"{who}{DateTime.Today:yyyyMMdd}".Aggregate(2166136261u, (h, c) => (h ^ c) * 16777619u);
            return flavours[hash % (uint)flavours.Length];
        }

        private static bool HasMimicry() =>
            Svc.Objects.LocalPlayer?.StatusList.Any(s => MimicryStatuses.Contains(s.StatusId)) ?? false;

        private static bool Cast(ulong targetId)
        {
            try
            {
                return ActionManager.Instance()->UseAction(ActionType.Action, AethericMimicry, targetId);
            }
            catch (Exception e)
            {
                Svc.Log.Error(e, "MimicRole");
                return false;
            }
        }

        private void Mimic(byte[] roles)
        {
            try
            {
                var me = Svc.Objects.LocalPlayer;
                if (me == null) return;

                // a blue mage has a dps role, so it counts for d
                var target = Svc.Objects.OfType<IPlayerCharacter>()
                    .Where(p => p.GameObjectId != me.GameObjectId
                        && p.ClassJob.IsValid
                        && roles.Contains(p.ClassJob.Value.Role))
                    .MinBy(p => Vector3.DistanceSquared(p.Position, me.Position));

                if (target == null)
                {
                    Svc.Chat.PrintError("[YABOT] No player of that role nearby to mimic.");
                    return;
                }

                var job = target.ClassJob.Value.Abbreviation.ToString();

                // checked before dropping the current mimicry, a failed cast shouldn't cost the buff
                if (ActionManager.GetActionInRangeOrLoS(AethericMimicry, (GameObject*)me.Address, (GameObject*)target.Address) != 0)
                {
                    Svc.Chat.PrintError($"[YABOT] {target.Name} ({job}) is out of range or out of sight.");
                    return;
                }

                var targetId = target.GameObjectId;
                var who = $"{target.Name} ({job})";
                var flavour = Flavour(job, $"{who}{target.HomeWorld.RowId}");
                var hadMimicry = HasMimicry();

                // with a mimicry on, this cast only takes it off
                if (!Cast(targetId))
                {
                    Svc.Chat.PrintError($"[YABOT] Could not cast Aetheric Mimicry on {who}.");
                    return;
                }

                // every step gives up after 3s, and a step giving up drops the ones after it
                TaskManager.Abort();
                if (hadMimicry)
                {
                    // ExecuteStatusOff does nothing on these statuses, recasting is the only way to drop one.
                    // the second cast waits for the server to drop it and retries until it goes through
                    TaskManager.Enqueue(() => !HasMimicry(), CastWait);
                    TaskManager.Enqueue(() => Cast(targetId), CastWait);
                }

                // only announced once the status is up, an interrupted cast says nothing
                TaskManager.Enqueue(() =>
                {
                    if (!HasMimicry()) return false;
                    Svc.Chat.Print($"[YABOT] Mimicked {who}. Tastes like {flavour}.");
                    return true;
                }, CastWait);
            }
            catch (Exception e)
            {
                Svc.Log.Error(e, "MimicRole");
            }
        }
    }
}
