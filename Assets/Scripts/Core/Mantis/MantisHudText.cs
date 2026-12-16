namespace DragonflyHunter.Core
{
    /// <summary>
    /// The words the mantis HUD and a grabbed bug's prompt show, kept beside the rules so they always name what the
    /// rules allow: a victim is only told to dash when it has a dash, and Dust Burst only when it has one.
    /// </summary>
    public static class MantisHudText
    {
        /// <summary>A short status under the grab ring.</summary>
        public static string GrabStatus(MantisGrabPhase phase, bool canGrab)
        {
            if (!canGrab) return "No grasping forelegs";
            switch (phase)
            {
                case MantisGrabPhase.WindUp:
                case MantisGrabPhase.Resolving: return "Striking";
                case MantisGrabPhase.Holding: return "Holding";
                case MantisGrabPhase.Recovering: return "Recovering";
                default: return "Grab ready";
            }
        }

        /// <summary>A camouflage line: hidden, hiding (still and filling), or seen.</summary>
        public static string CamouflageStatus(float level, bool still)
        {
            if (level >= 1f) return "Hidden: ambush ready";
            return still ? "Hiding..." : "Hold still to hide";
        }

        /// <summary>The escape keys a grabbed bug can use, most reliable first.</summary>
        public static string EscapePrompt(bool canDash, bool hasDustBurst)
        {
            string prompt = "Mash Space / RB to break free";
            if (canDash) prompt += "   ·   Shift / A: dash out";
            if (hasDustBurst) prompt += "   ·   Q / LT: Dust Burst";
            return prompt;
        }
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

