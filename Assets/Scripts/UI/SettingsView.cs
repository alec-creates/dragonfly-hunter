using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The settings screen, shared by the main menu and the pause menu: Audio, Controls and Video tabs bound to
    /// <see cref="GameSettings"/>. Every change is written to <see cref="PlayerSettings"/> straight away, which saves the
    /// file and lets <see cref="SettingsApplier"/> (and proximity voice) apply it live.
    /// </summary>
    public sealed class SettingsView
    {
        private static readonly string[] TabNames = { "Audio", "Controls", "Video" };
        private static readonly string[] VoiceModes = { "Push-to-talk", "Open mic" };
        private static readonly string[] DisplayModes = { "Fullscreen", "Windowed" };

        private const float VolumeStep = 0.05f;
        private const float SensitivityStep = 0.05f;
        private const float FovStep = 1f;
        private const float ShakeStep = 0.05f;

        private int tab;

        public int Tab
        {
            get => tab;
            set => tab = Mathf.Clamp(value, 0, TabNames.Length - 1);
        }

        /// <summary>Height the panel needs, in screen pixels.</summary>
        public static float PanelHeight => UiTheme.S(780f);

        /// <summary>Draws the panel's contents inside <paramref name="panel"/>. Returns true when Back is pressed.</summary>
        public bool Draw(UiNav nav, Rect panel)
        {
            PlayerSettings settings = GameSettings.Current;
            float pad = UiTheme.S(40f);
            float x = panel.x + pad;
            float width = panel.width - pad * 2f;
            float y = panel.y + pad;

            GUI.Label(new Rect(x, y, width, UiTheme.S(40f)), "Settings", UiTheme.Heading);
            y += UiTheme.S(58f);
            tab = UiWidgets.Tabs(nav, new Rect(x - UiTheme.S(16f), y, width, UiTheme.S(44f)), TabNames, tab);
            y += UiTheme.S(52f);
            UiTheme.Divider(x, y, width);
            y += UiTheme.S(20f);

            float rowHeight = UiTheme.S(56f);
            float rowGap = UiTheme.S(4f);
            var row = new Rect(x - UiTheme.S(16f), y, width + UiTheme.S(32f), rowHeight);
            switch (tab)
            {
                case 0:
                    settings.MasterVolume = UiWidgets.Slider(nav, row, "Master volume", settings.MasterVolume, 0f, 1f, VolumeStep, Percent(settings.MasterVolume));
                    row.y += rowHeight + rowGap;
                    settings.AmbienceVolume = UiWidgets.Slider(nav, row, "Ambience volume", settings.AmbienceVolume, 0f, 1f, VolumeStep, Percent(settings.AmbienceVolume));
                    row.y += rowHeight + rowGap;
                    settings.CreatureVolume = UiWidgets.Slider(nav, row, "Creatures volume", settings.CreatureVolume, 0f, 1f, VolumeStep, Percent(settings.CreatureVolume));
                    row.y += rowHeight + rowGap;
                    settings.SfxVolume = UiWidgets.Slider(nav, row, "Effects volume", settings.SfxVolume, 0f, 1f, VolumeStep, Percent(settings.SfxVolume));
                    row.y += rowHeight + rowGap;
                    settings.VoiceVolume = UiWidgets.Slider(nav, row, "Voice volume", settings.VoiceVolume, 0f, 1f, VolumeStep, Percent(settings.VoiceVolume));
                    row.y += rowHeight + rowGap;
                    int mode = UiWidgets.Choice(nav, row, "Voice chat", VoiceModes, (int)settings.VoiceMode);
                    settings.VoiceMode = (VoiceMode)mode;
                    row.y += rowHeight + UiTheme.S(8f);
                    string hint = settings.VoiceMode == VoiceMode.PushToTalk
                        ? "Hold V (gamepad View) to talk in an online marsh."
                        : "Your microphone is open whenever you are in an online marsh.";
                    GUI.Label(new Rect(x, row.y, width, UiTheme.S(24f)), hint, UiTheme.Muted16);
                    break;
                case 1:
                    settings.MouseSensitivity = UiWidgets.Slider(nav, row, "Mouse sensitivity", settings.MouseSensitivity,
                        PlayerSettings.MinLookSensitivity, PlayerSettings.MaxLookSensitivity, SensitivityStep, Multiplier(settings.MouseSensitivity));
                    row.y += rowHeight + rowGap;
                    settings.GamepadSensitivity = UiWidgets.Slider(nav, row, "Gamepad look", settings.GamepadSensitivity,
                        PlayerSettings.MinLookSensitivity, PlayerSettings.MaxLookSensitivity, SensitivityStep, Multiplier(settings.GamepadSensitivity));
                    row.y += rowHeight + UiTheme.S(8f);
                    GUI.Label(new Rect(x, row.y, width, UiTheme.S(24f)), "Key bindings are listed under Controls.", UiTheme.Muted16);
                    break;
                default:
                    settings.FieldOfView = UiWidgets.Slider(nav, row, "Field of view", settings.FieldOfView,
                        PlayerSettings.MinFieldOfView, PlayerSettings.MaxFieldOfView, FovStep, Mathf.RoundToInt(settings.FieldOfView) + "°");
                    row.y += rowHeight + rowGap;
                    settings.ScreenShake = UiWidgets.Slider(nav, row, "Screen shake", settings.ScreenShake,
                        PlayerSettings.MinScreenShake, PlayerSettings.MaxScreenShake, ShakeStep, Percent(settings.ScreenShake));
                    row.y += rowHeight + rowGap;
                    int display = UiWidgets.Choice(nav, row, "Display", DisplayModes, Screen.fullScreen ? 0 : 1);
                    bool wantFull = display == 0;
                    if (wantFull != Screen.fullScreen) SetFullScreen(wantFull);
                    row.y += rowHeight + UiTheme.S(8f);
                    GUI.Label(new Rect(x, row.y, width, UiTheme.S(24f)), "Field of view is the flight camera's resting view.", UiTheme.Muted16);
                    break;
            }

            float buttonHeight = UiTheme.S(46f);
            float footerY = panel.yMax - pad - buttonHeight;
            if (!GameSettings.Repository.LastSaveSucceeded)
                UiTheme.Label(new Rect(x, footerY - UiTheme.S(34f), width, UiTheme.S(24f)),
                    "Settings could not be saved. Changes last until you quit.", UiTheme.Muted16, UiTheme.Danger);
            UiTheme.Divider(x, footerY - UiTheme.S(20f), width);
            if (UiWidgets.Button(nav, new Rect(x, footerY, UiTheme.S(200f), buttonHeight), "Reset to defaults"))
                ResetTab(settings);
            return UiWidgets.Button(nav, new Rect(x + width - UiTheme.S(160f), footerY, UiTheme.S(160f), buttonHeight), "Back", primary: true);
        }

        /// <summary>Resets only the open tab's values.</summary>
        private void ResetTab(PlayerSettings settings)
        {
            settings.Edit(draft =>
            {
                switch (tab)
                {
                    case 0:
                        draft.MasterVolume = PlayerSettings.DefaultMasterVolume;
                        draft.AmbienceVolume = PlayerSettings.DefaultAmbienceVolume;
                        draft.CreatureVolume = PlayerSettings.DefaultCreatureVolume;
                        draft.SfxVolume = PlayerSettings.DefaultSfxVolume;
                        draft.VoiceVolume = PlayerSettings.DefaultVoiceVolume;
                        draft.VoiceMode = VoiceMode.PushToTalk;
                        break;
                    case 1:
                        draft.MouseSensitivity = PlayerSettings.DefaultMouseSensitivity;
                        draft.GamepadSensitivity = PlayerSettings.DefaultGamepadSensitivity;
                        break;
                    default:
                        draft.FieldOfView = PlayerSettings.DefaultFieldOfView;
                        draft.ScreenShake = PlayerSettings.DefaultScreenShake;
                        break;
                }
            });
        }

        private static void SetFullScreen(bool full)
        {
            if (full)
            {
                Resolution native = Screen.currentResolution;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(Mathf.RoundToInt(Screen.currentResolution.width * 0.75f),
                    Mathf.RoundToInt(Screen.currentResolution.height * 0.75f), FullScreenMode.Windowed);
            }
        }

        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        private static string Multiplier(float value) => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "×";
    }
}
