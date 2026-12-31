namespace DragonflyHunter.Core
{
    /// <summary>
    /// The words the mantis HUD and a grabbed bug's prompt show, kept beside the rules so they always name what the
    /// rules allow: a victim is only told to dash when it has a dash, Dust Burst only when it has one, and to mash only
    /// out of a hold long enough for it.
    /// </summary>
    public static class MantisHudText
    {
        /// <summary>A short status under the grab ring. <paramref name="struggling"/>: the held bug has begun to break free.</summary>
        public static string GrabStatus(MantisGrabPhase phase, bool canGrab, bool struggling = false)
        {
            if (!canGrab) return "No grasping forelegs";
            switch (phase)
            {
                case MantisGrabPhase.WindUp:
                case MantisGrabPhase.Resolving: return "Striking";
                case MantisGrabPhase.Holding: return struggling ? "It is breaking free!" : "Holding";
                case MantisGrabPhase.Recovering: return "Recovering";
                default: return "Grab ready";
            }
        }

        /// <summary>A camouflage line: hidden, hiding (still and filling), stalking (losing cover slowly), or seen.</summary>
        public static string CamouflageStatus(float level, bool still, bool stalking = false)
        {
            if (level >= 1f) return "Hidden: ambush ready";
            if (still) return "Hiding...";
            return stalking && level > 0f ? "Stalking: cover fading slowly" : "Hold still to hide";
        }

        /// <summary>
        /// How far off others notice the mantis, as a percentage of the usual range in steps of 5, from the visibility the
        /// marsh's senses use (stillness, reeds, plants and rain).
        /// </summary>
        public static int SpottedPercent(float visibility)
        {
            if (float.IsNaN(visibility)) return 100;
            return (int)(MantisMath.Clamp01(visibility) * 20f + 0.5f) * 5;
        }

        /// <summary>The camouflage line with how far off the mantis is noticed. Allocates: build it only when a value changes.</summary>
        public static string HiddenLine(string status, int spottedPercent) => $"{status}   ·   noticed from {spottedPercent}% range";

        /// <summary>
        /// The escape keys that can free a grabbed bug, most reliable first. <paramref name="canMash"/> is
        /// <see cref="MantisGrabTuning.CanMashOut"/> for this hold: mashing is never offered when the hold ends first.
        /// </summary>
        public static string EscapePrompt(bool canMash, bool canDash, bool hasDustBurst)
        {
            string prompt = "";
            if (canDash) prompt = Join(prompt, "Shift / A: dash out");
            if (hasDustBurst) prompt = Join(prompt, "Q / LT: Dust Burst");
            if (canMash) prompt = Join(prompt, "Mash Space / RB to break free");
            return prompt.Length > 0 ? prompt : "Nothing ready to break free: its grip is short";
        }

        private static string Join(string line, string next) => line.Length > 0 ? line + "   ·   " + next : next;

        /// <summary>The mantis player's line for a grab that did not connect, or "" when another line covers it.</summary>
        public static string MissLine(MantisGrabMiss miss, string targetName)
        {
            string name = string.IsNullOrEmpty(targetName) ? "bug" : targetName;
            switch (miss)
            {
                case MantisGrabMiss.None:
                case MantisGrabMiss.Absorbed:
                case MantisGrabMiss.TargetDead: return "";
                case MantisGrabMiss.OutOfRange: return "Grab fell short";
                case MantisGrabMiss.TooLarge: return $"The {name} is too big to grab";
                case MantisGrabMiss.Evading: return $"The {name} dodged your grab";
                case MantisGrabMiss.Protected: return "No grabs during hatch protection";
                case MantisGrabMiss.LineageImmune: return "That is your own family";
                case MantisGrabMiss.IllegalMatchup: return $"You can't grab a {name}";
                case MantisGrabMiss.RegrabImmune: return $"The {name} just broke free: give it a moment";
                case MantisGrabMiss.AttackerUnable: return "You can't grab right now";
                default: return "Grab missed";
            }
        }

        /// <summary>The held bug's line when a hold ends, or "" when it died or the host ended it.</summary>
        public static string FreedLine(MantisGrabRelease reason)
        {
            switch (reason)
            {
                case MantisGrabRelease.MashEscape:
                case MantisGrabRelease.DashEscape: return "You broke free!";
                case MantisGrabRelease.DustBurst: return "Dust broke the mantis's grip!";
                case MantisGrabRelease.MantisHit: return "The mantis lost its grip!";
                case MantisGrabRelease.Expired: return "The mantis let go";
                default: return "";
            }
        }

        /// <summary>The mantis player's line when a hold ends early, or "" when the hold ran out or killed.</summary>
        public static string LostGripLine(MantisGrabRelease reason, string victimName)
        {
            string name = string.IsNullOrEmpty(victimName) ? "bug" : victimName;
            switch (reason)
            {
                case MantisGrabRelease.MashEscape: return $"The {name} struggled free";
                case MantisGrabRelease.DashEscape: return $"The {name} dashed free";
                case MantisGrabRelease.DustBurst: return "Dust broke your grip";
                case MantisGrabRelease.MantisHit: return "You were hit and lost your grip";
                default: return "";
            }
        }
    }
}

