using System;
using System.Collections.Generic;
using VoiceModeKind = DragonflyHunter.Core.VoiceMode;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Local preferences for the First Edition playtest: mix, proximity voice, look, and comfort.
    /// UnityEngine-free so the menu can bind it and EditMode tests can round-trip it without a scene.
    /// Assign properties from controls; <see cref="Changed"/> fires only when a stored value actually changes.
    /// Use <see cref="Edit"/> when several controls apply together, so listeners and the repository save once.
    /// </summary>
    public sealed class PlayerSettings : IEquatable<PlayerSettings>
    {
        public const int SchemaVersion = 1;

        /// <summary>File name under <c>Application.persistentDataPath</c>. The store is given the full path.</summary>
        public const string FileName = "player-settings.json";

        public const float MinVolume = 0f;
        public const float MaxVolume = 1f;
        public const float DefaultMasterVolume = 1f;
        public const float DefaultMusicVolume = 0.8f;
        public const float DefaultSfxVolume = 1f;
        public const float DefaultVoiceVolume = 1f;
        public const float DefaultAmbienceVolume = 0.8f;
        public const float DefaultCreatureVolume = 1f;

        /// <summary>1 is unity gain. 0 silences the mic input. 2 is a modest boost for a quiet headset.</summary>
        public const float MinMicInputGain = 0f;
        public const float MaxMicInputGain = 2f;
        public const float DefaultMicInputGain = 1f;

        public const float MinLookSensitivity = 0.1f;
        public const float MaxLookSensitivity = 5f;
        public const float DefaultMouseSensitivity = 1f;
        public const float DefaultGamepadSensitivity = 1f;

        /// <summary>Matches the chase camera's base field of view. Darting still kicks above this.</summary>
        public const float MinFieldOfView = 55f;
        public const float MaxFieldOfView = 110f;
        public const float DefaultFieldOfView = 70f;

        public const float MinScreenShake = 0f;
        public const float MaxScreenShake = 1f;
        public const float DefaultScreenShake = 1f;

        /// <summary>
        /// Control name the push-to-talk key shows as. Default matches the V key
        /// <c>ProximityVoice</c> listens for until the controls screen writes a new name or binding path.
        /// </summary>
        public const string DefaultPushToTalkBinding = "V";

        public const int MaxPushToTalkBindingLength = 128;

        public const int MaxJsonChars = 65536;

        private float masterVolume;
        private float musicVolume;
        private float sfxVolume;
        private float ambienceVolume;
        private float creatureVolume;
        private float voiceVolume;
        private VoiceModeKind voiceMode;
        private string pushToTalkBinding;
        private float micInputGain;
        private float mouseSensitivity;
        private float gamepadSensitivity;
        private bool invertY;
        private float fieldOfView;
        private float screenShake;
        private bool captionsEnabled;
        private bool voiceChatEnabled;
        private int loadedSchemaVersion;
        private List<UnknownMember> unknown;

        private int editDepth;
        private bool dirty;
        private bool notifying;

        private PlayerSettings(LoadedValues values)
        {
            masterVolume = values.MasterVolume;
            musicVolume = values.MusicVolume;
            sfxVolume = values.SfxVolume;
            ambienceVolume = values.AmbienceVolume;
            creatureVolume = values.CreatureVolume;
            voiceVolume = values.VoiceVolume;
            voiceMode = values.VoiceMode;
            pushToTalkBinding = values.PushToTalkBinding;
            micInputGain = values.MicInputGain;
            mouseSensitivity = values.MouseSensitivity;
            gamepadSensitivity = values.GamepadSensitivity;
            invertY = values.InvertY;
            fieldOfView = values.FieldOfView;
            screenShake = values.ScreenShake;
            captionsEnabled = values.CaptionsEnabled;
            voiceChatEnabled = values.VoiceChatEnabled;
            loadedSchemaVersion = values.Schema < 1 ? SchemaVersion : values.Schema;
            if (values.Unknown != null && values.Unknown.Count > 0)
                unknown = new List<UnknownMember>(values.Unknown);
        }

        public static PlayerSettings CreateDefault() => new PlayerSettings(LoadedValues.CreateDefault());

        /// <summary>
        /// Schema of the document this instance was loaded from. Future documents keep their number
        /// so a save from this build does not claim to have downgraded them.
        /// </summary>
        public int LoadedSchemaVersion => loadedSchemaVersion;

        /// <summary>Raised after one or more stored values change. Not raised when a set clamps back to the current value.</summary>
        public event Action Changed;

        public float MasterVolume
        {
            get => masterVolume;
            set => Assign(ref masterVolume, Sanitize(value, MinVolume, MaxVolume, masterVolume));
        }

        public float MusicVolume
        {
            get => musicVolume;
            set => Assign(ref musicVolume, Sanitize(value, MinVolume, MaxVolume, musicVolume));
        }

        public float SfxVolume
        {
            get => sfxVolume;
            set => Assign(ref sfxVolume, Sanitize(value, MinVolume, MaxVolume, sfxVolume));
        }

        /// <summary>The marsh's ambient bed: wind, water and the insect and dusk choruses.</summary>
        public float AmbienceVolume
        {
            get => ambienceVolume;
            set => Assign(ref ambienceVolume, Sanitize(value, MinVolume, MaxVolume, ambienceVolume));
        }

        /// <summary>Other bugs and birds: wing buzz, calls.</summary>
        public float CreatureVolume
        {
            get => creatureVolume;
            set => Assign(ref creatureVolume, Sanitize(value, MinVolume, MaxVolume, creatureVolume));
        }

        public float VoiceVolume
        {
            get => voiceVolume;
            set => Assign(ref voiceVolume, Sanitize(value, MinVolume, MaxVolume, voiceVolume));
        }

        public VoiceModeKind VoiceMode
        {
            get => voiceMode;
            set
            {
                if (!Enum.IsDefined(typeof(VoiceModeKind), value)) return;
                Assign(ref voiceMode, value);
            }
        }

        public string PushToTalkBinding
        {
            get => pushToTalkBinding;
            set
            {
                if (!TryNormalizePushToTalkBinding(value, out string normalized)) return;
                Assign(ref pushToTalkBinding, normalized);
            }
        }

        public float MicInputGain
        {
            get => micInputGain;
            set => Assign(ref micInputGain, Sanitize(value, MinMicInputGain, MaxMicInputGain, micInputGain));
        }

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => Assign(ref mouseSensitivity, Sanitize(value, MinLookSensitivity, MaxLookSensitivity, mouseSensitivity));
        }

        public float GamepadSensitivity
        {
            get => gamepadSensitivity;
            set => Assign(ref gamepadSensitivity, Sanitize(value, MinLookSensitivity, MaxLookSensitivity, gamepadSensitivity));
        }

        public bool InvertY
        {
            get => invertY;
            set => Assign(ref invertY, value);
        }

        /// <summary>Base field of view in degrees for the chase camera.</summary>
        public float FieldOfView
        {
            get => fieldOfView;
            set => Assign(ref fieldOfView, Sanitize(value, MinFieldOfView, MaxFieldOfView, fieldOfView));
        }

        /// <summary>0 removes punch and rumble. 1 leaves authored camera shake unchanged.</summary>
        public float ScreenShake
        {
            get => screenShake;
            set => Assign(ref screenShake, Sanitize(value, MinScreenShake, MaxScreenShake, screenShake));
        }

        public bool CaptionsEnabled
        {
            get => captionsEnabled;
            set => Assign(ref captionsEnabled, value);
        }

        /// <summary>False mutes proximity voice in both directions without forgetting <see cref="VoiceVolume"/>.</summary>
        public bool VoiceChatEnabled
        {
            get => voiceChatEnabled;
            set => Assign(ref voiceChatEnabled, value);
        }

        /// <summary>Music gain with the master fader applied. Use this or the separate faders, not both, on one source.</summary>
        public float EffectiveMusicVolume => masterVolume * musicVolume;

        /// <summary>SFX gain with the master fader applied.</summary>
        public float EffectiveSfxVolume => masterVolume * sfxVolume;

        /// <summary>Incoming voice gain. 0 while voice chat is off, so a mute does not zero the slider.</summary>
        public float EffectiveVoiceVolume => voiceChatEnabled ? masterVolume * voiceVolume : 0f;

        /// <summary>
        /// Runs <paramref name="change"/> and raises <see cref="Changed"/> once if anything differed.
        /// A handler that assigns properties is applied before listeners return.
        /// </summary>
        public void Edit(Action<PlayerSettings> change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            editDepth++;
            try
            {
                change(this);
            }
            finally
            {
                editDepth--;
                if (editDepth == 0) Publish();
            }
        }

        public void ResetToDefaults()
        {
            Edit(draft =>
            {
                draft.MasterVolume = DefaultMasterVolume;
                draft.MusicVolume = DefaultMusicVolume;
                draft.SfxVolume = DefaultSfxVolume;
                draft.AmbienceVolume = DefaultAmbienceVolume;
                draft.CreatureVolume = DefaultCreatureVolume;
                draft.VoiceVolume = DefaultVoiceVolume;
                draft.VoiceMode = VoiceModeKind.PushToTalk;
                draft.PushToTalkBinding = DefaultPushToTalkBinding;
                draft.MicInputGain = DefaultMicInputGain;
                draft.MouseSensitivity = DefaultMouseSensitivity;
                draft.GamepadSensitivity = DefaultGamepadSensitivity;
                draft.InvertY = false;
                draft.FieldOfView = DefaultFieldOfView;
                draft.ScreenShake = DefaultScreenShake;
                draft.CaptionsEnabled = false;
                draft.VoiceChatEnabled = true;
                if (draft.loadedSchemaVersion != SchemaVersion)
                {
                    draft.loadedSchemaVersion = SchemaVersion;
                    draft.dirty = true;
                }
                if (draft.unknown != null)
                {
                    draft.unknown = null;
                    draft.dirty = true;
                }
            });
        }

        /// <summary>Copies stored values, schema, and any unknown future fields. Subscribers stay on this instance.</summary>
        public void CopyFrom(PlayerSettings source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (ReferenceEquals(this, source)) return;
            Edit(draft =>
            {
                draft.MasterVolume = source.masterVolume;
                draft.MusicVolume = source.musicVolume;
                draft.SfxVolume = source.sfxVolume;
                draft.AmbienceVolume = source.ambienceVolume;
                draft.CreatureVolume = source.creatureVolume;
                draft.VoiceVolume = source.voiceVolume;
                draft.VoiceMode = source.voiceMode;
                draft.PushToTalkBinding = source.pushToTalkBinding;
                draft.MicInputGain = source.micInputGain;
                draft.MouseSensitivity = source.mouseSensitivity;
                draft.GamepadSensitivity = source.gamepadSensitivity;
                draft.InvertY = source.invertY;
                draft.FieldOfView = source.fieldOfView;
                draft.ScreenShake = source.screenShake;
                draft.CaptionsEnabled = source.captionsEnabled;
                draft.VoiceChatEnabled = source.voiceChatEnabled;
                draft.AdoptPersistence(source);
            });
        }

        /// <summary>A new instance with the same stored values and no subscribers.</summary>
        public PlayerSettings Clone()
        {
            PlayerSettings copy = CreateDefault();
            copy.CopyFieldsFrom(this);
            return copy;
        }

        public string ToJson() => SettingsJson.Write(this);

        /// <summary>
        /// Loads a document. False when the text is not a JSON object; <paramref name="settings"/> is still a
        /// default instance so callers need not null-check it. Missing and unknown fields use defaults.
        /// A field with the wrong JSON type uses that field's default. Values outside the legal range are clamped.
        /// </summary>
        public static bool TryFromJson(string json, out PlayerSettings settings)
        {
            if (SettingsJson.TryRead(json, out settings)) return true;
            settings = CreateDefault();
            return false;
        }

        /// <summary>
        /// True when <paramref name="value"/> can be stored as a push-to-talk binding.
        /// Trims ends. Rejects empty text, control characters, and names longer than <see cref="MaxPushToTalkBindingLength"/>.
        /// The setter ignores rejected text and keeps the previous binding.
        /// </summary>
        public static bool TryNormalizePushToTalkBinding(string value, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(value)) return false;
            // Reject controls before trimming. Trim would otherwise turn "V\n" into "V".
            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsControl(value[i])) return false;
            }
            string trimmed = value.Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxPushToTalkBindingLength) return false;
            normalized = trimmed;
            return true;
        }

        public bool Equals(PlayerSettings other)
        {
            if (other == null) return false;
            if (ReferenceEquals(this, other)) return true;
            return masterVolume == other.masterVolume
                && musicVolume == other.musicVolume
                && sfxVolume == other.sfxVolume
                && ambienceVolume == other.ambienceVolume
                && creatureVolume == other.creatureVolume
                && voiceVolume == other.voiceVolume
                && voiceMode == other.voiceMode
                && pushToTalkBinding == other.pushToTalkBinding
                && micInputGain == other.micInputGain
                && mouseSensitivity == other.mouseSensitivity
                && gamepadSensitivity == other.gamepadSensitivity
                && invertY == other.invertY
                && fieldOfView == other.fieldOfView
                && screenShake == other.screenShake
                && captionsEnabled == other.captionsEnabled
                && voiceChatEnabled == other.voiceChatEnabled;
        }

        public override bool Equals(object obj) => Equals(obj as PlayerSettings);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = (hash * 31) + masterVolume.GetHashCode();
                hash = (hash * 31) + musicVolume.GetHashCode();
                hash = (hash * 31) + sfxVolume.GetHashCode();
                hash = (hash * 31) + ambienceVolume.GetHashCode();
                hash = (hash * 31) + creatureVolume.GetHashCode();
                hash = (hash * 31) + voiceVolume.GetHashCode();
                hash = (hash * 31) + voiceMode.GetHashCode();
                hash = (hash * 31) + (pushToTalkBinding == null ? 0 : pushToTalkBinding.GetHashCode());
                hash = (hash * 31) + micInputGain.GetHashCode();
                hash = (hash * 31) + mouseSensitivity.GetHashCode();
                hash = (hash * 31) + gamepadSensitivity.GetHashCode();
                hash = (hash * 31) + invertY.GetHashCode();
                hash = (hash * 31) + fieldOfView.GetHashCode();
                hash = (hash * 31) + screenShake.GetHashCode();
                hash = (hash * 31) + captionsEnabled.GetHashCode();
                hash = (hash * 31) + voiceChatEnabled.GetHashCode();
                return hash;
            }
        }

        public override string ToString() =>
            "PlayerSettings " + voiceMode + " fov " + fieldOfView.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        internal int SchemaToWrite => loadedSchemaVersion > SchemaVersion ? loadedSchemaVersion : SchemaVersion;

        internal IReadOnlyList<UnknownMember> UnknownMembers =>
            unknown ?? (IReadOnlyList<UnknownMember>)EmptyUnknown;

        internal static PlayerSettings CreateLoaded(LoadedValues values) => new PlayerSettings(values);

        internal readonly struct UnknownMember
        {
            public readonly string Key;
            public readonly string RawJson;

            public UnknownMember(string key, string rawJson)
            {
                Key = key;
                RawJson = rawJson;
            }
        }

        internal struct LoadedValues
        {
            public int Schema;
            public float MasterVolume;
            public float MusicVolume;
            public float SfxVolume;
            public float AmbienceVolume;
            public float CreatureVolume;
            public float VoiceVolume;
            public VoiceModeKind VoiceMode;
            public string PushToTalkBinding;
            public float MicInputGain;
            public float MouseSensitivity;
            public float GamepadSensitivity;
            public bool InvertY;
            public float FieldOfView;
            public float ScreenShake;
            public bool CaptionsEnabled;
            public bool VoiceChatEnabled;
            public List<UnknownMember> Unknown;

            public static LoadedValues CreateDefault()
            {
                return new LoadedValues
                {
                    Schema = SchemaVersion,
                    MasterVolume = DefaultMasterVolume,
                    MusicVolume = DefaultMusicVolume,
                    SfxVolume = DefaultSfxVolume,
                    AmbienceVolume = DefaultAmbienceVolume,
                    CreatureVolume = DefaultCreatureVolume,
                    VoiceVolume = DefaultVoiceVolume,
                    VoiceMode = VoiceModeKind.PushToTalk,
                    PushToTalkBinding = DefaultPushToTalkBinding,
                    MicInputGain = DefaultMicInputGain,
                    MouseSensitivity = DefaultMouseSensitivity,
                    GamepadSensitivity = DefaultGamepadSensitivity,
                    InvertY = false,
                    FieldOfView = DefaultFieldOfView,
                    ScreenShake = DefaultScreenShake,
                    CaptionsEnabled = false,
                    VoiceChatEnabled = true,
                    Unknown = null,
                };
            }
        }

        private static readonly UnknownMember[] EmptyUnknown = Array.Empty<UnknownMember>();

        private void Assign<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            dirty = true;
            Publish();
        }

        private void Publish()
        {
            if (editDepth > 0 || notifying || !dirty) return;
            notifying = true;
            try
            {
                int guard = 0;
                while (dirty && guard < 8)
                {
                    dirty = false;
                    guard++;
                    Changed?.Invoke();
                }
            }
            finally
            {
                notifying = false;
            }
        }

        private void AdoptPersistence(PlayerSettings source)
        {
            if (loadedSchemaVersion != source.loadedSchemaVersion)
            {
                loadedSchemaVersion = source.loadedSchemaVersion;
                dirty = true;
            }
            if (SameUnknown(source)) return;
            unknown = source.unknown == null ? null : new List<UnknownMember>(source.unknown);
            dirty = true;
        }

        private bool SameUnknown(PlayerSettings source)
        {
            int count = unknown == null ? 0 : unknown.Count;
            int other = source.unknown == null ? 0 : source.unknown.Count;
            if (count != other) return false;
            for (int i = 0; i < count; i++)
            {
                if (unknown[i].Key != source.unknown[i].Key) return false;
                if (unknown[i].RawJson != source.unknown[i].RawJson) return false;
            }
            return true;
        }

        private void CopyFieldsFrom(PlayerSettings source)
        {
            masterVolume = source.masterVolume;
            musicVolume = source.musicVolume;
            sfxVolume = source.sfxVolume;
            ambienceVolume = source.ambienceVolume;
            creatureVolume = source.creatureVolume;
            voiceVolume = source.voiceVolume;
            voiceMode = source.voiceMode;
            pushToTalkBinding = source.pushToTalkBinding;
            micInputGain = source.micInputGain;
            mouseSensitivity = source.mouseSensitivity;
            gamepadSensitivity = source.gamepadSensitivity;
            invertY = source.invertY;
            fieldOfView = source.fieldOfView;
            screenShake = source.screenShake;
            captionsEnabled = source.captionsEnabled;
            voiceChatEnabled = source.voiceChatEnabled;
            loadedSchemaVersion = source.loadedSchemaVersion;
            unknown = source.unknown == null ? null : new List<UnknownMember>(source.unknown);
        }

        private static float Sanitize(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            // -0 compares equal to 0 but hashes differently. Store a single zero.
            if (value == 0f) return 0f;
            return value;
        }
    }
}
