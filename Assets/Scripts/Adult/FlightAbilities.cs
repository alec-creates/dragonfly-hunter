using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The owner's side of an adult's dash and signature ability, shared by <see cref="DragonflyController"/> and
    /// <see cref="MothController"/>: the dash charges (two for the dragonfly, one for the moth), how long a dash runs,
    /// the Dust Burst cooldown, and how dusted this bug is. Numbers come from the species' <see cref="SpeciesCombatProfile"/>.
    /// The controller spends charges as the player presses; online, the network glue listens to <see cref="DashStarted"/>
    /// and <see cref="BurstUsed"/>, asks the host, and calls <see cref="Refused"/> if the host says no. Plain C#.
    /// </summary>
    public sealed class FlightAbilities
    {
        /// <summary>A charge this close to back counts as ready when the host checks, to absorb network jitter.</summary>
        public const float HostGraceSeconds = 0.3f;

        private float dashLeft;
        private Vector3 dashDirection;

        public FlightAbilities(SpeciesId species)
        {
            Profile = SpeciesCombatProfile.For(species);
            Dash = new DashCharges(Profile.DashCharges, Profile.DashRechargeSeconds);
            Burst = Profile.HasDustBurst ? new DashCharges(1, Profile.DustCooldown) : null;
        }

        public SpeciesCombatProfile Profile { get; }
        public DashCharges Dash { get; }
        /// <summary>Dust Burst's cooldown as one charge, or null for a species without it.</summary>
        public DashCharges Burst { get; }
        public bool IsDashing => dashLeft > 0f;
        /// <summary>Where the current dash is headed (unit length). Fixed when it starts.</summary>
        public Vector3 DashDirection => dashDirection;
        /// <summary>The recharge multiplier from parts and perks this frame (below 1 is faster), for the host to mirror.</summary>
        public float RechargeScale { get; private set; } = 1f;
        /// <summary>0 to 1: how dusted this bug is, set by the combat glue from where the world is decided.</summary>
        public float DustStrength { get; set; }
        /// <summary>Speed multiplier from hazard plants (a sundew's hold and slow), set by the hazard glue on this bug's own machine.</summary>
        public float HazardSpeedScale { get; set; } = 1f;
        /// <summary>Held fast by a hazard plant: no dashing until it lets go.</summary>
        public bool HazardHeld { get; set; }
        /// <summary>Speed multiplier from carried Gene Samples (<see cref="AbdomenLoot.SpeedScale"/>), set by the extraction glue.</summary>
        public float LootSpeedScale { get; set; } = 1f;
        /// <summary>Speed multiplier from dust, hazard plants and carried samples right now.</summary>
        public float SpeedScale =>
            DustExposure.SpeedScale(DustStrength, SpeciesCombatProfile.For(SpeciesId.Moth).DustSlow) * Mathf.Clamp01(HazardSpeedScale)
            * Mathf.Clamp01(LootSpeedScale);

        /// <summary>A dash started on this machine. The glue asks the host to confirm it.</summary>
        public event Action DashStarted;
        /// <summary>Dust Burst was released on this machine. The glue asks the host to release it.</summary>
        public event Action BurstUsed;

        /// <summary>
        /// Per frame. <paramref name="cooldownScale"/> is the dart cooldown stat (Silent Wings slows it); a glide speed-up
        /// passes a larger <paramref name="rechargeRate"/>.
        /// </summary>
        public void Tick(float deltaTime, float cooldownScale, float rechargeRate = 1f)
        {
            RechargeScale = Mathf.Clamp(cooldownScale / Mathf.Max(0.01f, rechargeRate), 0.2f, 5f);
            Dash.Configure(Profile.DashCharges, Profile.DashRechargeSeconds * Mathf.Max(0.2f, cooldownScale));
            Dash.Tick(deltaTime * Mathf.Max(0f, rechargeRate));
            if (Burst != null)
            {
                Burst.Configure(1, Profile.DustCooldown);
                Burst.Tick(deltaTime);
            }
            dashLeft = Mathf.Max(0f, dashLeft - deltaTime);
        }

        /// <summary>Starts a dash along <paramref name="direction"/> if a charge is ready and no dash is running.</summary>
        public bool TryDash(Vector3 direction)
        {
            if (IsDashing || HazardHeld || !Dash.TryUse()) return false;
            dashDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            dashLeft = Profile.DashSeconds;
            DashStarted?.Invoke();
            return true;
        }

        /// <summary>Releases Dust Burst if this species has it and it is ready.</summary>
        public bool TryBurst()
        {
            if (Burst == null || !Burst.TryUse()) return false;
            BurstUsed?.Invoke();
            return true;
        }

        /// <summary>
        /// Velocity this frame while dashing: eases from <paramref name="current"/> toward dash speed at the profile's
        /// acceleration. Wing parts scale the speed, and with it the distance.
        /// </summary>
        public Vector3 DashVelocity(Vector3 current, float speedScale, float deltaTime)
        {
            Vector3 target = dashDirection * Profile.DashSpeed * speedScale * SpeedScale;
            return Vector3.MoveTowards(current, target, Profile.DashAcceleration * deltaTime);
        }

        /// <summary>The velocity a dash hands back to normal flight when it ends: the carried share.</summary>
        public Vector3 EndDash(Vector3 current) => current * Profile.DashCarry;

        /// <summary>The host refused the last dash or burst: stop it and take the host's charges.</summary>
        public void Refused(bool dash, int charges, float progress)
        {
            if (dash)
            {
                dashLeft = 0f;
                Dash.SetState(charges, progress);
            }
            else Burst?.SetState(charges, progress);
        }

        /// <summary>A new life or round: everything ready, nothing running, no dust.</summary>
        public void Reset()
        {
            dashLeft = 0f;
            Dash.Refill();
            Burst?.Refill();
            DustStrength = 0f;
            HazardSpeedScale = 1f;
            HazardHeld = false;
        }

        /// <summary>Input is blocked (a menu, a fade): the dash stops, charges keep.</summary>
        public void Halt() => dashLeft = 0f;
    }
}
