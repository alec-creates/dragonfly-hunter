using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The Creature Editor scene's controller: a sandbox where every <see cref="PartCatalog"/> part is unlocked. It turns
    /// mouse and keys into <see cref="CreatureEditorState"/> commands, lets <see cref="CreatureEditorRig"/> draw the
    /// result and draws the IMGUI panels: species switcher, parts palette, the selected part or peg, body colours and
    /// saved builds (<see cref="CreatureBuildStore"/>, under persistentDataPath/Creatures).
    /// Left-click selects, places (with a palette part armed) and drags; right-drag orbits, middle-drag pans, scroll zooms.
    /// Keys: Delete removes the selection, Esc stops placing or deselects, M mirror, H pegs, F reset view.
    /// </summary>
    public sealed class CreatureEditorScreen : MonoBehaviour
    {
        public const string SceneName = "CreatureEditor";

        private static readonly SpeciesId[] SpeciesOrder = { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis };
        private static readonly string[] SpeciesNames = { "Dragonfly", "Moth", "Mantis" };
        private static readonly string[] RightTabs = { "Selected", "Body", "Builds" };
        private const float DragThresholdPixels = 3f;

        [SerializeField] private CreatureEditorRig rig;
        [SerializeField] private CreatureEditorCamera studioCamera;
        [SerializeField] private SpeciesId startSpecies = SpeciesId.Dragonfly;

        private enum Drag { None, Part, Peg }

        private readonly UiNav nav = new UiNav();
        private readonly List<CatalogPart> paletteParts = new List<CatalogPart>();
        private readonly List<Rect> panels = new List<Rect>();
        private readonly List<string> builds = new List<string>();
        private CreatureEditorState state;
        private CreatureBuildStore store;
        private bool showPegs = true;
        private int category;
        private int rightTab;
        private CreatureEditorSelection lastSelection;
        private int lastSelectedIndex = -1;
        private Drag drag;
        private bool dragMoved;
        private bool dragMirrorCopy;
        private Vector2 dragStartMouse;
        private Plane pegPlane;
        private Vector3 pegGrabOffset;
        private Vector2 rightScroll;
        private Vector2 paletteScroll;
        private string buildName = "";
        private string status = "";
        private float statusAt = -10f;
        private CreatureBlueprint framed;

        public CreatureEditorState State => state;

        private void Awake()
        {
            state = new CreatureEditorState(startSpecies);
            store = CreatureBuildStore.AtPersistentData();
            if (rig == null) rig = FindAnyObjectByType<CreatureEditorRig>();
            if (studioCamera == null) studioCamera = FindAnyObjectByType<CreatureEditorCamera>();
            buildName = state.Blueprint.Name;
            CreatureEditorPalette.PartsIn(CreatureEditorPalette.Categories[category], paletteParts);
            RefreshBuilds();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            nav.Reset();
        }

        // ---------- Actions (public for play-mode checks) ----------

        public void SwitchSpecies(SpeciesId species)
        {
            state.SwitchSpecies(species);
            buildName = state.Blueprint.Name;
        }

        public void BackToMenu()
        {
            GameSession.Instance.Screens.ShowMainMenu();
            SceneManager.LoadScene(GameSession.MenuScene);
        }

        public void SaveBuild()
        {
            state.SetName(buildName);
            buildName = state.Blueprint.Name;
            try
            {
                string key = store.Save(state.Blueprint);
                Say("Saved \"" + key + "\"");
            }
            catch (System.Exception e)
            {
                Say("Could not save: " + e.Message);
            }
            RefreshBuilds();
        }

        public bool LoadBuild(string key)
        {
            if (!store.TryLoad(key, out CreatureBlueprint blueprint))
            {
                Say("Could not read \"" + key + "\"");
                RefreshBuilds();
                return false;
            }
            state.Load(blueprint);
            buildName = state.Blueprint.Name;
            Say("Loaded \"" + key + "\"");
            return true;
        }

        private void RefreshBuilds()
        {
            builds.Clear();
            try
            {
                builds.AddRange(store.ListNames());
            }
            catch (System.Exception)
            {
                // An unreadable folder just shows no builds.
            }
        }

        private void Say(string message)
        {
            status = message;
            statusAt = Time.unscaledTime;
        }

        // ---------- Input ----------

        private void Update()
        {
            nav.Poll();
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            Camera cam = studioCamera != null ? studioCamera.Camera : Camera.main;

            if (mouse != null && cam != null)
            {
                Vector2 position = mouse.position.ReadValue();
                Vector2 delta = mouse.delta.ReadValue();
                bool overUi = OverPanel(position) || GUIUtility.hotControl != 0;

                if (studioCamera != null)
                {
                    if (mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame) studioCamera.Orbit(delta);
                    if (mouse.middleButton.isPressed && !mouse.middleButton.wasPressedThisFrame) studioCamera.Pan(delta);
                    float scroll = mouse.scroll.ReadValue().y;
                    if (!overUi && Mathf.Abs(scroll) > 0.01f) studioCamera.Zoom(Mathf.Sign(scroll) * Mathf.Min(3f, Mathf.Abs(scroll) / 120f + 0.5f));
                }

                if (mouse.leftButton.wasPressedThisFrame && !overUi) BeginLeft(cam.ScreenPointToRay(position), position);
                else if (mouse.leftButton.isPressed && drag != Drag.None) ContinueLeft(cam, position);
                if (mouse.leftButton.wasReleasedThisFrame) drag = Drag.None;
            }

            if (keys != null && GUIUtility.keyboardControl == 0) HandleKeys(keys);

            if (rig != null)
            {
                rig.Sync(state, showPegs);
                // A new creature (species switch, load, start over) gets framed once.
                if (state.Blueprint != framed && studioCamera != null)
                {
                    studioCamera.Frame(rig.WorldBounds, framed == null);
                    framed = state.Blueprint;
                }
            }

            // Selecting something shows its controls.
            if (state.Selection != lastSelection || state.SelectedIndex != lastSelectedIndex)
            {
                if (state.Selection != CreatureEditorSelection.None) rightTab = 0;
                lastSelection = state.Selection;
                lastSelectedIndex = state.SelectedIndex;
            }
        }

        private void BeginLeft(Ray ray, Vector2 mouse)
        {
            dragStartMouse = mouse;
            dragMoved = false;
            drag = Drag.None;

            if (state.ArmedPartId != null)
            {
                if (rig.RaycastBody(ray, out Vector3 point, out _) && CreatureSurfaceLocator.TryLocate(state.Blueprint.Spine, point, out float t, out float a))
                {
                    if (state.PlaceArmed(t, a) >= 0)
                    {
                        drag = Drag.Part;
                        dragMirrorCopy = false;
                        dragMoved = true;
                    }
                    else Say("This creature already holds " + CreatureBlueprint.MaxAttachments + " parts");
                }
                return;
            }

            bool hitPeg = rig.RaycastPeg(ray, out int peg, out float pegDistance);
            bool hitPart = rig.RaycastPart(ray, out int part, out bool mirror, out float partDistance);
            bool hitBody = rig.RaycastBody(ray, out _, out float bodyDistance);
            // Peg handles float above the body, so they win; otherwise the nearest thing under the mouse.
            if (hitPeg)
            {
                state.SelectPeg(peg);
                drag = Drag.Peg;
                Vector3 handle = rig.HandleWorld(peg);
                Vector3 side = rig.transform.right;
                Vector3 normal = Mathf.Abs(Vector3.Dot(ray.direction, side)) > 0.25f ? side : -ray.direction;
                pegPlane = new Plane(normal, handle);
                pegGrabOffset = rig.HandleOffset(state.Blueprint.Spine, peg);
            }
            else if (hitPart && (!hitBody || partDistance <= bodyDistance + 0.001f))
            {
                state.SelectPart(part);
                drag = Drag.Part;
                dragMirrorCopy = mirror;
            }
            else state.ClearSelection();
        }

        private void ContinueLeft(Camera cam, Vector2 mouse)
        {
            if (!dragMoved && (mouse - dragStartMouse).sqrMagnitude < DragThresholdPixels * DragThresholdPixels) return;
            dragMoved = true;
            Ray ray = cam.ScreenPointToRay(mouse);
            if (drag == Drag.Part)
            {
                if (rig.RaycastBody(ray, out Vector3 point, out _) && CreatureSurfaceLocator.TryLocate(state.Blueprint.Spine, point, out float t, out float a))
                    state.MoveSelectedPart(t, a, dragMirrorCopy);
            }
            else if (drag == Drag.Peg && pegPlane.Raycast(ray, out float enter))
            {
                Vector3 local = rig.transform.InverseTransformPoint(ray.GetPoint(enter));
                state.MoveSelectedPeg(local - pegGrabOffset);
            }
        }

        private void HandleKeys(Keyboard keys)
        {
            if (keys.deleteKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame) state.DeleteSelected();
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (state.ArmedPartId != null) state.Disarm();
                else state.ClearSelection();
            }
            if (keys.mKey.wasPressedThisFrame) state.MirrorNewParts = !state.MirrorNewParts;
            if (keys.hKey.wasPressedThisFrame) showPegs = !showPegs;
            if (keys.fKey.wasPressedThisFrame && studioCamera != null) studioCamera.ResetView();
        }

        // Panels are recorded in GUI coordinates (y down); the Input System's mouse is y up.
        private bool OverPanel(Vector2 mouse)
        {
            var gui = new Vector2(mouse.x, Screen.height - mouse.y);
            for (int i = 0; i < panels.Count; i++)
                if (panels[i].Contains(gui)) return true;
            return false;
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            UiTheme.Begin();
            if (Event.current.type == EventType.Layout) panels.Clear();
            nav.BeginPass();
            float margin = UiTheme.S(16f);
            float top = DrawTopBar(margin);
            float panelTop = top + margin;
            DrawPalette(new Rect(margin, panelTop, UiTheme.S(300f), Screen.height - panelTop - margin));
            float rightWidth = UiTheme.S(360f);
            DrawRight(new Rect(Screen.width - margin - rightWidth, panelTop, rightWidth, Screen.height - panelTop - margin));
            DrawHint(margin);
            nav.EndPass();
        }

        private Rect Panel(Rect rect)
        {
            UiWidgets.Panel(rect);
            if (Event.current.type == EventType.Layout) panels.Add(rect);
            return rect;
        }

        private float DrawTopBar(float margin)
        {
            float height = UiTheme.S(60f);
            Rect bar = Panel(new Rect(margin, margin, Screen.width - margin * 2f, height));
            float pad = UiTheme.S(10f);
            float buttonHeight = height - pad * 2f;

            if (UiWidgets.Button(nav, new Rect(bar.x + pad, bar.y + pad, UiTheme.S(150f), buttonHeight), "Back to Menu")) BackToMenu();
            UiTheme.Label(new Rect(bar.x + pad + UiTheme.S(166f), bar.y, UiTheme.S(220f), height), "CREATURE EDITOR", Middle(UiTheme.Eyebrow), UiTheme.Accent);

            float speciesWidth = UiTheme.S(130f);
            float speciesX = bar.center.x - speciesWidth * SpeciesNames.Length * 0.5f;
            for (int i = 0; i < SpeciesOrder.Length; i++)
            {
                var cell = new Rect(speciesX + i * speciesWidth, bar.y + pad, speciesWidth - UiTheme.S(6f), buttonHeight);
                bool on = state.Species == SpeciesOrder[i];
                if (UiWidgets.Button(nav, cell, SpeciesNames[i], true, on) && !on) SwitchSpecies(SpeciesOrder[i]);
                if (on) UiTheme.Fill(new Rect(cell.x + UiTheme.S(14f), cell.yMax - UiTheme.S(3f), cell.width - UiTheme.S(28f), UiTheme.S(2f)), UiTheme.Accent);
            }

            float rightX = bar.xMax - pad;
            float w = UiTheme.S(130f);
            rightX -= w;
            if (UiWidgets.Button(nav, new Rect(rightX, bar.y + pad, w, buttonHeight), "Reset View") && studioCamera != null) studioCamera.ResetView();
            rightX -= w + UiTheme.S(8f);
            if (UiWidgets.Button(nav, new Rect(rightX, bar.y + pad, w, buttonHeight), showPegs ? "Pegs: On" : "Pegs: Off")) showPegs = !showPegs;
            return bar.yMax;
        }

        private void DrawPalette(Rect area)
        {
            Panel(area);
            float pad = UiTheme.S(14f);
            float x = area.x + pad;
            float width = area.width - pad * 2f;
            float y = area.y + pad;
            UiTheme.Label(new Rect(x, y, width, UiTheme.S(20f)), "PARTS  ·  ALL UNLOCKED", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(26f);

            float cell = (width - UiTheme.S(6f)) / 2f;
            float cellHeight = UiTheme.S(34f);
            for (int i = 0; i < CreatureEditorPalette.Categories.Length; i++)
            {
                var r = new Rect(x + (i % 2) * (cell + UiTheme.S(6f)), y + (i / 2) * (cellHeight + UiTheme.S(6f)), cell, cellHeight);
                bool on = i == category;
                if (UiWidgets.Button(nav, r, CreatureEditorPalette.CategoryLabel(CreatureEditorPalette.Categories[i]), true, on) && !on)
                {
                    category = i;
                    paletteScroll = Vector2.zero;
                    CreatureEditorPalette.PartsIn(CreatureEditorPalette.Categories[category], paletteParts);
                }
                if (on) UiTheme.Fill(new Rect(r.x + UiTheme.S(12f), r.yMax - UiTheme.S(3f), r.width - UiTheme.S(24f), UiTheme.S(2f)), UiTheme.Accent);
            }
            y += 3 * (cellHeight + UiTheme.S(6f)) + UiTheme.S(6f);

            float footer = UiTheme.S(48f + 40f);
            var listArea = new Rect(x, y, width, area.yMax - pad - footer - y);
            float row = UiTheme.S(52f);
            var content = new Rect(0f, 0f, width - UiTheme.S(14f), paletteParts.Count * row);
            paletteScroll = GUI.BeginScrollView(listArea, paletteScroll, content, false, false);
            for (int i = 0; i < paletteParts.Count; i++)
            {
                CatalogPart part = paletteParts[i];
                var r = new Rect(0f, i * row, content.width, row - UiTheme.S(4f));
                bool armed = state.ArmedPartId == part.Id;
                UiTheme.Fill(r, armed ? UiTheme.Hover : UiTheme.Raised, UiTheme.S(6f), armed ? UiTheme.Accent : UiTheme.Line);
                UiTheme.Label(new Rect(r.x + UiTheme.S(12f), r.y + UiTheme.S(4f), r.width - UiTheme.S(20f), UiTheme.S(22f)), part.Name, UiTheme.Body, UiTheme.Text);
                UiTheme.Label(new Rect(r.x + UiTheme.S(12f), r.y + UiTheme.S(27f), r.width - UiTheme.S(20f), UiTheme.S(18f)),
                    SpeciesNames[(int)part.SourceSpecies] + (armed ? "  ·  click the body to place" : ""), UiTheme.Small, armed ? UiTheme.Accent : UiTheme.Faint);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    state.Arm(part.Id);
                    UiSound.Click();
                }
            }
            GUI.EndScrollView();

            float fy = area.yMax - pad - footer + UiTheme.S(8f);
            if (UiWidgets.Button(nav, new Rect(x, fy, width, UiTheme.S(38f)), state.MirrorNewParts ? "Mirror: On (pairs)" : "Mirror: Off (single)", true, state.MirrorNewParts))
                state.MirrorNewParts = !state.MirrorNewParts;
            UiTheme.Label(new Rect(x, fy + UiTheme.S(44f), width, UiTheme.S(36f)),
                state.ArmedPartId != null ? "Esc or click the part again to stop placing." : "Pick a part, then click the body.", UiTheme.Small, UiTheme.Muted);
        }

        private void DrawRight(Rect area)
        {
            Panel(area);
            float pad = UiTheme.S(14f);
            rightTab = UiWidgets.Tabs(nav, new Rect(area.x + pad, area.y + pad, area.width - pad * 2f, UiTheme.S(38f)), RightTabs, rightTab);
            var view = new Rect(area.x + pad, area.y + pad + UiTheme.S(48f), area.width - pad * 2f, area.height - pad * 2f - UiTheme.S(48f));
            float contentHeight = rightTab == 0 ? SelectedHeight() : rightTab == 1 ? UiTheme.S(2f * 250f) : UiTheme.S(170f) + builds.Count * UiTheme.S(44f);
            var content = new Rect(0f, 0f, view.width - UiTheme.S(14f), Mathf.Max(contentHeight, view.height - 2f));
            rightScroll = GUI.BeginScrollView(view, rightScroll, content, false, false);
            switch (rightTab)
            {
                case 0: DrawSelected(content.width); break;
                case 1: DrawBody(content.width); break;
                default: DrawBuilds(content.width); break;
            }
            GUI.EndScrollView();
        }

        private float SelectedHeight()
        {
            if (state.Selection == CreatureEditorSelection.Part) return UiTheme.S(780f);
            if (state.Selection == CreatureEditorSelection.Peg) return UiTheme.S(330f);
            return UiTheme.S(160f);
        }

        private void DrawSelected(float width)
        {
            float y = 0f;
            float row = UiTheme.S(40f);
            if (state.Selection == CreatureEditorSelection.Part)
            {
                PartAttachment part = state.SelectedPart;
                CatalogPart info = PartCatalog.Get(part.PartId);
                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(30f)), info != null ? info.Name : part.PartId, UiTheme.Subheading, UiTheme.Text);
                y += UiTheme.S(30f);
                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)),
                    (info != null ? CreatureEditorPalette.CategoryLabel(info.Slot) : "Part") + (part.PlacementCount == 2 ? "  ·  mirrored pair" : "") + "  ·  drag it over the body to move",
                    UiTheme.Small, UiTheme.Muted);
                y += UiTheme.S(28f);

                float scale = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Scale", part.Scale, PartAttachment.MinScale, PartAttachment.MaxScale, 0.05f, part.Scale.ToString("0.00"));
                if (!Mathf.Approximately(scale, part.Scale)) state.SetSelectedScale(scale);
                y += row;
                float lift = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Lift", part.SurfaceOffset, -0.1f, 0.3f, 0.005f, part.SurfaceOffset.ToString("0.000"));
                if (!Mathf.Approximately(lift, part.SurfaceOffset)) state.SetSelectedOffset(lift);
                y += row;
                Vector3 e = part.LocalEuler;
                Vector3 turned = e;
                turned.x = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Pitch", e.x, -180f, 180f, 1f, e.x.ToString("0") + "°");
                y += row;
                turned.y = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Yaw", e.y, -180f, 180f, 1f, e.y.ToString("0") + "°");
                y += row;
                turned.z = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Roll", e.z, -180f, 180f, 1f, e.z.ToString("0") + "°");
                y += row;
                if (turned != e) state.SetSelectedRotation(turned);

                float half = (width - UiTheme.S(8f)) * 0.5f;
                y += UiTheme.S(6f);
                if (UiWidgets.Button(nav, new Rect(0f, y, half, UiTheme.S(38f)), part.Mirrored ? "Mirror: On" : "Mirror: Off", true, part.Mirrored)) state.ToggleSelectedMirror();
                if (UiWidgets.Button(nav, new Rect(half + UiTheme.S(8f), y, half, UiTheme.S(38f)), "Delete")) state.DeleteSelected();
                y += UiTheme.S(52f);
                if (state.SelectedPart == null) return;

                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "PART COLOUR", UiTheme.Eyebrow, UiTheme.Muted);
                y += UiTheme.S(26f);
                Color32 current = part.UseCustomColor ? part.Color : PartAttachment.StarterColor;
                if (ColorPicker(ref y, width, current, out Color32 picked)) state.PaintSelected(picked);
                if (UiWidgets.Button(nav, new Rect(0f, y + UiTheme.S(4f), width, UiTheme.S(36f)), "Use the part's own look", part.UseCustomColor)) state.ClearSelectedColor();
                return;
            }

            if (state.Selection == CreatureEditorSelection.Peg)
            {
                BodySpine spine = state.Blueprint.Spine;
                BodyPeg peg = state.SelectedPeg;
                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(30f)), "Peg " + (state.SelectedIndex + 1) + " of " + spine.PegCount, UiTheme.Subheading, UiTheme.Text);
                y += UiTheme.S(30f);
                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "Drag the peg to bend and stretch the body", UiTheme.Small, UiTheme.Muted);
                y += UiTheme.S(28f);
                float rx = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Width", peg.RadiusX, BodySpine.MinRadius, BodySpine.MaxRadius, 0.005f, peg.RadiusX.ToString("0.000"));
                y += row;
                float ry = UiWidgets.Slider(nav, new Rect(0f, y, width, row), "Height", peg.RadiusY, BodySpine.MinRadius, BodySpine.MaxRadius, 0.005f, peg.RadiusY.ToString("0.000"));
                y += row;
                if (!Mathf.Approximately(rx, peg.RadiusX) || !Mathf.Approximately(ry, peg.RadiusY))
                    state.SetSelectedPegShape(rx, ry);
                y += UiTheme.S(8f);
                float half = (width - UiTheme.S(8f)) * 0.5f;
                if (UiWidgets.Button(nav, new Rect(0f, y, half, UiTheme.S(38f)), "Add Peg", spine.PegCount < BodySpine.MaxPegs)) state.AddPeg();
                if (UiWidgets.Button(nav, new Rect(half + UiTheme.S(8f), y, half, UiTheme.S(38f)), "Remove Peg", spine.PegCount > BodySpine.MinPegs)) state.RemoveSelectedPeg();
                y += UiTheme.S(46f);
                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(40f)), spine.PegCount + " pegs (" + BodySpine.MinPegs + " to " + BodySpine.MaxPegs + "). Add puts a peg after this one.",
                    UiTheme.Small, UiTheme.Faint);
                return;
            }

            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(60f)), "Click a part or a skeleton peg to edit it.", UiTheme.Body, UiTheme.Muted);
            y += UiTheme.S(60f);
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), state.Blueprint.PlacementCount + " parts on the body", UiTheme.Small, UiTheme.Faint);
            y += UiTheme.S(30f);
            if (UiWidgets.Button(nav, new Rect(0f, y, width, UiTheme.S(38f)), "Add Peg at the head", state.Blueprint.Spine.PegCount < BodySpine.MaxPegs)) state.AddPeg();
        }

        private void DrawBody(float width)
        {
            float y = 0f;
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "BODY BASE", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(26f);
            if (ColorPicker(ref y, width, state.Blueprint.BodyBaseColor, out Color32 picked)) state.SetBodyBaseColor(picked);
            y += UiTheme.S(14f);
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "BODY ACCENT (BELLY)", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(26f);
            if (ColorPicker(ref y, width, state.Blueprint.BodyAccentColor, out picked)) state.SetBodyAccentColor(picked);
        }

        private void DrawBuilds(float width)
        {
            float y = 0f;
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "NAME", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(24f);
            buildName = GUI.TextField(new Rect(0f, y, width, UiTheme.S(36f)), buildName ?? "", CreatureBlueprint.MaxNameLength);
            y += UiTheme.S(44f);
            float half = (width - UiTheme.S(8f)) * 0.5f;
            if (UiWidgets.Button(nav, new Rect(0f, y, half, UiTheme.S(38f)), "Save", true, true)) SaveBuild();
            if (UiWidgets.Button(nav, new Rect(half + UiTheme.S(8f), y, half, UiTheme.S(38f)), "Start Over")) SwitchSpecies(state.Species);
            y += UiTheme.S(46f);
            bool fresh = Time.unscaledTime - statusAt < 4f;
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), fresh ? status : builds.Count + " saved builds", UiTheme.Small, fresh ? UiTheme.Accent : UiTheme.Faint);
            y += UiTheme.S(30f);

            string remove = null;
            for (int i = 0; i < builds.Count; i++)
            {
                var r = new Rect(0f, y, width - UiTheme.S(48f), UiTheme.S(38f));
                if (UiWidgets.Button(nav, r, builds[i])) LoadBuild(builds[i]);
                if (UiWidgets.Button(nav, new Rect(r.xMax + UiTheme.S(6f), y, UiTheme.S(42f), UiTheme.S(38f)), "X")) remove = builds[i];
                y += UiTheme.S(44f);
            }
            if (remove != null)
            {
                store.Delete(remove);
                Say("Deleted \"" + remove + "\"");
                RefreshBuilds();
            }
        }

        /// <summary>Swatches plus R, G and B sliders. True with the new colour when the player changed it.</summary>
        private bool ColorPicker(ref float y, float width, Color32 current, out Color32 picked)
        {
            picked = current;
            bool changed = false;
            const int perRow = 8;
            float gap = UiTheme.S(5f);
            float size = (width - gap * (perRow - 1)) / perRow;
            Color32[] swatches = CreatureEditorPalette.Swatches;
            for (int i = 0; i < swatches.Length; i++)
            {
                var r = new Rect((i % perRow) * (size + gap), y + (i / perRow) * (size + gap), size, size);
                bool same = swatches[i].r == current.r && swatches[i].g == current.g && swatches[i].b == current.b;
                UiTheme.Fill(r, swatches[i], UiTheme.S(5f), same ? UiTheme.Accent : UiTheme.LineStrong);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    picked = swatches[i];
                    changed = true;
                    UiSound.Click();
                }
            }
            y += ((swatches.Length + perRow - 1) / perRow) * (size + gap) + UiTheme.S(4f);

            float row = UiTheme.S(36f);
            UiTheme.Fill(new Rect(0f, y + UiTheme.S(6f), UiTheme.S(10f), row * 3f - UiTheme.S(12f)), current, UiTheme.S(4f), UiTheme.LineStrong);
            var slider = new Rect(UiTheme.S(12f), y, width - UiTheme.S(12f), row);
            byte r8 = Channel(ref slider, "Red", current.r, row);
            byte g8 = Channel(ref slider, "Green", current.g, row);
            byte b8 = Channel(ref slider, "Blue", current.b, row);
            y = slider.y;
            if (!changed && (r8 != current.r || g8 != current.g || b8 != current.b))
            {
                picked = new Color32(r8, g8, b8, 255);
                changed = true;
            }
            return changed;
        }

        private byte Channel(ref Rect row, string label, byte value, float height)
        {
            float v = UiWidgets.Slider(nav, row, label, value, 0f, 255f, 1f, value.ToString());
            row.y += height;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
        }

        private void DrawHint(float margin)
        {
            string text = state.ArmedPartId != null
                ? "Placing " + (PartCatalog.Get(state.ArmedPartId)?.Name ?? "") + (state.MirrorNewParts ? " (mirrored)" : "") + "  ·  click the body  ·  Esc to stop"
                : "Left-click select / drag  ·  Right-drag orbit  ·  Middle-drag pan  ·  Scroll zoom  ·  Del delete  ·  M mirror  ·  H pegs  ·  F reset";
            float width = Mathf.Min(UiTheme.S(900f), Screen.width - UiTheme.S(720f));
            if (width < UiTheme.S(200f)) return;
            var r = new Rect((Screen.width - width) * 0.5f, Screen.height - margin - UiTheme.S(34f), width, UiTheme.S(34f));
            UiTheme.Fill(r, UiTheme.Panel, UiTheme.S(8f), UiTheme.Line);
            if (Event.current.type == EventType.Layout) panels.Add(r);
            UiTheme.Label(r, text, Center(UiTheme.Small), state.ArmedPartId != null ? UiTheme.Accent : UiTheme.Muted);
        }

        private static GUIStyle middleCache;
        private static GUIStyle centerCache;

        private static GUIStyle Middle(GUIStyle style)
        {
            if (middleCache == null || middleCache.font != style.font) middleCache = new GUIStyle(style) { alignment = TextAnchor.MiddleLeft };
            return middleCache;
        }

        private static GUIStyle Center(GUIStyle style)
        {
            if (centerCache == null || centerCache.font != style.font) centerCache = new GUIStyle(style) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            return centerCache;
        }
    }
}
