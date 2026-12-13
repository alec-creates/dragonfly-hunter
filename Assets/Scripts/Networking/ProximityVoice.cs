using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Proximity voice for an online marsh through Vivox. Joins one positional channel per session (named after
    /// the session id) and leaves it when the session ends. Push-to-talk is the default: the microphone stays
    /// muted until V (gamepad View / Select) is held. Open mic is a saved option. The local bug's position is sent
    /// a few times a second, so voices fade with distance and pan with the camera.
    /// Plain C#: the marsh menu owns one, ticks it and draws its controls.
    /// </summary>
    public sealed class ProximityVoice
    {
        public enum VoiceState { Off, Joining, InChannel, Failed }

        private const string OpenMicPref = "voice.openMic";
        private const string MuteVoicesPref = "voice.muteOthers";

        public VoiceState State { get; private set; } = VoiceState.Off;
        public string Error { get; private set; } = "";
        public bool OpenMic { get; private set; }
        public bool MuteOthers { get; private set; }
        public bool Transmitting { get; private set; }

        private string wantedChannel;
        private string channel;
        private bool micMuted;
        private float nextPositionTime;

        /// <summary>Reads the saved options. Call from Start: PlayerPrefs cannot be read while the owner is constructed.</summary>
        public void LoadSettings()
        {
            OpenMic = PlayerPrefs.GetInt(OpenMicPref, 0) == 1;
            MuteOthers = PlayerPrefs.GetInt(MuteVoicesPref, 0) == 1;
        }

        public string Status => State switch
        {
            VoiceState.Joining => "Voice: connecting...",
            VoiceState.InChannel => Transmitting ? "Voice: talking" : (OpenMic ? "Voice: open mic" : "Voice: hold V to talk"),
            VoiceState.Failed => "Voice failed: " + Error,
            _ => "Voice: off",
        };

        /// <summary>
        /// Call every frame. <paramref name="sessionId"/> is the current online session, or null when there is
        /// none; <paramref name="speaker"/> is the local bug (null while it has none) and <paramref name="view"/>
        /// the camera whose facing decides left and right.
        /// </summary>
        public void Tick(string sessionId, Transform speaker, Transform view)
        {
            wantedChannel = sessionId;
            if (wantedChannel == null && State == VoiceState.Failed) Retry(); // a new marsh tries again
            if (State != VoiceState.Joining && wantedChannel != channel)
            {
                if (channel != null) _ = LeaveAsync();
                else if (wantedChannel != null && State != VoiceState.Failed) _ = JoinAsync(wantedChannel);
            }
            if (State != VoiceState.InChannel) return;

            bool talk = OpenMic || PushToTalkHeld();
            SetMic(talk);
            Transmitting = talk;

            if (speaker != null && view != null && Time.unscaledTime >= nextPositionTime)
            {
                nextPositionTime = Time.unscaledTime + MarshSessionConfig.VoicePositionInterval;
                // Ears and mouth sit on the bug; the camera only turns the head, so panning matches the screen.
                Vector3 at = speaker.position;
                VivoxService.Instance.Set3DPosition(at, at, view.forward, view.up, channel);
            }
        }

        /// <summary>Retry after a failure (the menu shows a button).</summary>
        public void Retry()
        {
            if (State != VoiceState.Failed) return;
            State = VoiceState.Off;
            Error = "";
        }

        public void SetOpenMic(bool on)
        {
            OpenMic = on;
            PlayerPrefs.SetInt(OpenMicPref, on ? 1 : 0);
        }

        public void SetMuteOthers(bool on)
        {
            MuteOthers = on;
            PlayerPrefs.SetInt(MuteVoicesPref, on ? 1 : 0);
            if (State != VoiceState.InChannel) return;
            if (on) VivoxService.Instance.MuteOutputDevice();
            else VivoxService.Instance.UnmuteOutputDevice();
        }

        /// <summary>How many other players in the channel are speaking right now.</summary>
        public int OthersSpeaking()
        {
            if (State != VoiceState.InChannel) return 0;
            if (!VivoxService.Instance.ActiveChannels.TryGetValue(channel, out ReadOnlyCollection<VivoxParticipant> people)) return 0;
            int count = 0;
            for (int i = 0; i < people.Count; i++)
            {
                if (!people[i].IsSelf && people[i].SpeechDetected) count++;
            }
            return count;
        }

        /// <summary>Leaves the channel when the menu goes away; the Vivox login stays for the next marsh.</summary>
        public void Dispose()
        {
            wantedChannel = null;
            if (channel != null && VivoxService.Instance != null) _ = VivoxService.Instance.LeaveChannelAsync(channel);
            channel = null;
            State = VoiceState.Off;
        }

        private async Task JoinAsync(string channelName)
        {
            State = VoiceState.Joining;
            try
            {
                IVivoxService vivox = VivoxService.Instance;
                await vivox.InitializeAsync();
                await vivox.LoginAsync();
                var hearing = new Channel3DProperties(
                    MarshSessionConfig.VoiceAudibleDistance,
                    MarshSessionConfig.VoiceConversationalDistance,
                    MarshSessionConfig.VoiceFadeIntensity,
                    AudioFadeModel.InverseByDistance);
                await vivox.JoinPositionalChannelAsync(channelName, ChatCapability.AudioOnly, hearing);

                channel = channelName;
                micMuted = false;
                SetMic(OpenMic);
                if (MuteOthers) vivox.MuteOutputDevice();
                else vivox.UnmuteOutputDevice();
                nextPositionTime = 0f;
                State = VoiceState.InChannel;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voice] Could not join voice: " + e.Message);
                Error = e.Message;
                State = VoiceState.Failed;
            }
        }

        private async Task LeaveAsync()
        {
            string leaving = channel;
            channel = null;
            Transmitting = false;
            State = VoiceState.Joining; // busy until the leave finishes
            try
            {
                await VivoxService.Instance.LeaveChannelAsync(leaving);
                // Leave the microphone open for anything else on this machine.
                VivoxService.Instance.UnmuteInputDevice();
                VivoxService.Instance.UnmuteOutputDevice();
                micMuted = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voice] Leaving voice failed: " + e.Message);
            }
            State = VoiceState.Off;
        }

        private void SetMic(bool talk)
        {
            if (talk == !micMuted) return;
            micMuted = !talk;
            if (talk) VivoxService.Instance.UnmuteInputDevice();
            else VivoxService.Instance.MuteInputDevice();
        }

        private static bool PushToTalkHeld() =>
            (Keyboard.current != null && Keyboard.current.vKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.selectButton.isPressed);
    }
}
