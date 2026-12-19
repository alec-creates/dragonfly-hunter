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
    /// result and draws the IMGUI panels: species switcher, parts palette, the selected part or peg, body pattern and
    /// colours, and saved builds (<see cref="CreatureBuildStore"/>, under persistentDataPath/Creatures).
    /// Drag a part from the palette onto the body to place it (it slides live over the surface; release off the body to
    /// cancel). Left-drag a placed part to slide it, a coloured ring round the selected part to turn it, a peg to bend the
    /// body. Scroll over a peg grows or shrinks it; scroll elsewhere zooms. Right-drag orbits, middle-drag pans.
    /// The wheel goes to exactly one thing per frame (<see cref="CreatureScrollRouter"/>): a panel, else the peg under the
    /// pointer, else the camera. The Animate tab hides every handle and plays procedural test-drive clips
    /// (<see cref="CreatureAnimationPose"/>); returning to Build restores the exact blueprint pose. The palette shows a 3D
    /// thumbnail tile per part (<see cref="CreaturePartThumbnails"/>, rendered once on start).
    /// Legs reach down to the studio floor at any body height (<see cref="CreatureEditorRig.UpdateLegs"/>). Every completed
    /// action is one undo step (<see cref="CreatureUndoHistory"/>): a left-button gesture (peg, part or ring drag, a
    /// slider, a button) is captured on press and committed after release if the creature changed; a scroll-wheel peg
    /// resize burst is committed once the wheel rests for <see cref="ScrollSettleSeconds"/> or leaves the peg; keyboard
    /// actions are recorded on the spot.
    /// Keys: Ctrl+Z undo, Ctrl+Y / Ctrl+Shift+Z redo, Delete removes the selection, Esc cancels a drag or deselects,
    /// M Symmetry (paired / single), H pegs, F reset view.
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

        private enum Drag { None, Part, Peg, Ring }

        /// <summary>The editor's top-level tabs.</summary>
        public enum Mode { Build, Animate }

        private static readonly string[] ModeNames = { "Build", "Animate" };
        private static readonly CreatureAnimationClip[] Clips =
            { CreatureAnimationClip.Idle, CreatureAnimationClip.Walk, CreatureAnimationClip.Fly, CreatureAnimationClip.Bite };
        private const float PegScrollHoldSeconds = 0.6f;
        /// <summary>A scroll-wheel peg resize burst becomes one undo step once the wheel has rested this long.</summary>
        public const float ScrollSettleSeconds = 0.4f;

        private readonly UiNav nav = new UiNav();
        private readonly List<CatalogPart> paletteParts = new List<CatalogPart>();
        private readonly List<Rect> panels = new List<Rect>();
        private readonly List<string> builds = new List<string>();
        private readonly List<string> patterns = new List<string>();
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
        // The saved build the current species wears in the marsh (CreatureBuildStore.SetWorn), or empty for its default model.
        private string wornKey = "";
        private SpeciesId wornSpecies;
        private bool wornRead;
        private string status = "";
        private float statusAt = -10f;
        private CreatureBlueprint framed;
        // Palette drag-and-drop.
        private string paletteDragId;
        private bool paletteDragActive;
        private Vector2 paletteDragStart;
        private bool dropValid;
        private float dropT;
        private float dropAngle;
        // Rotation ring drag.
        private CreatureRotationAxis ringAxis;
        private bool ringOnMirror;
        private bool ringPlaneValid;
        private Vector3 ringLastPoint;
        private Vector2 ringLastMouse;
        private Vector2 ringScreenTangent;
        private int hoverRing = -1;
        // Scroll stickiness: the peg last resized keeps the wheel briefly while it shrinks under the cursor.
        private int scrollPeg = -1;
        private float scrollPegAt = -10f;
        private Vector2 scrollPegMouse;
        // Undo: one step per completed gesture or instant action.
        private readonly CreatureUndoHistory undo = new CreatureUndoHistory();
        private bool mouseGesture;
        private int mouseReleaseFrame = -1;
        private bool scrollGesture;
        // Animate tab.
        private Mode mode = Mode.Build;
        private CreatureAnimationClip clip = CreatureAnimationClip.None;
        private float clipTime;
        private float clipSpeed = 1f;
        // Palette tiles.
        private CreaturePartThumbnails thumbnails;
        private string hoveredTile;

        public CreatureEditorState State => state;

        public Mode CurrentMode => mode;

        public CreatureAnimationClip CurrentClip => clip;

        /// <summary>How the last frame's mouse wheel was routed (for play-mode checks).</summary>
        public CreatureScrollTarget LastScrollTarget { get; private set; }

        public CreaturePartThumbnails Thumbnails => thumbnails;

        public CreatureUndoHistory Undo => undo;

        private void Awake()
        {
            state = new CreatureEditorState(startSpecies);
            store = CreatureBuildStore.AtPersistentData();
            if (rig == null) rig = FindAnyObjectByType<CreatureEditorRig>();
            if (studioCamera == null) studioCamera = FindAnyObjectByType<CreatureEditorCamera>();
            buildName = state.Blueprint.Name;
            CreatureEditorPalette.PartsIn(CreatureEditorPalette.Categories[category], paletteParts);
            CreatureEditorPalette.Patterns(patterns);
            RefreshBuilds();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            nav.Reset();
            if (rig != null)
            {
                Color tile = UiTheme.Raised;
                tile.a = 1f;
                thumbnails = CreaturePartThumbnails.Render(rig.PartMaterial, tile);
            }
        }

        private void OnDestroy()
        {
            thumbnails?.Dispose();
            thumbnails = null;
        }

        // ---------- Actions (public for play-mode checks) ----------

        public void SwitchSpecies(SpeciesId species)
        {
            undo.Do(state, () =>
            {
                state.SwitchSpecies(species);
                return true;
            });
            buildName = state.Blueprint.Name;
        }

        /// <summary>Steps back one action (Ctrl+Z). False when there is nothing to undo.</summary>
        public bool UndoStep()
        {
            CloseGestures();
            if (!undo.Undo(state)) return false;
            AfterHistoryJump("Undo");
            return true;
        }

        /// <summary>Re-applies the last undone action (Ctrl+Y). False when there is nothing to redo.</summary>
        public bool RedoStep()
        {
            CloseGestures();
            if (!undo.Redo(state)) return false;
            AfterHistoryJump("Redo");
            return true;
        }

        /// <summary>Flips Symmetry: new parts go on as a mirrored pair (Paired) or one at a time (Single). One undo step.</summary>
        public void ToggleSymmetry()
        {
            undo.Do(state, () =>
            {
                state.MirrorNewParts = !state.MirrorNewParts;
                return true;
            });
            Say(state.MirrorNewParts ? "Symmetry ON: new parts go on as pairs" : "Symmetry OFF: new parts go on singly");
        }

        private void AfterHistoryJump(string what)
        {
            CancelPaletteDrag();
            drag = Drag.None;
            // Same creature, earlier version: keep the camera where it is.
            framed = state.Blueprint;
            buildName = state.Blueprint.Name;
            Say(what + "  ·  " + undo.UndoCount + " back, " + undo.RedoCount + " forward");
        }

        // Commits whatever gesture is in flight (an instant action or a history jump must not split or lose it).
        private void CloseGestures()
        {
            if (undo.GestureOpen) undo.CommitGesture(state);
            mouseGesture = false;
            scrollGesture = false;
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
                // Re-saving the worn build changes the parts the next life plays with.
                if (GameSession.Exists) GameSession.Instance.RefreshLocalBuild();
            }
            catch (System.Exception e)
            {
                Say("Could not save: " + e.Message);
            }
            RefreshBuilds();
        }

        /// <summary>Saves the creature and makes it what this species wears in the marsh, offline and online.</summary>
        public void WearBuild()
        {
            SaveBuild();
            if (!store.Exists(state.Blueprint.Name)) return;
            try
            {
                wornKey = store.SetWorn(state.Species, state.Blueprint.Name);
                wornSpecies = state.Species;
                wornRead = true;
                // Stats follow the worn build too.
                if (GameSession.Exists) GameSession.Instance.RefreshLocalBuild();
                Say(BlueprintPayload.TryEncode(state.Blueprint, out _, out string problem)
                    ? "Your " + SpeciesName() + " wears \"" + wornKey + "\" in the marsh"
                    : "Worn, but " + problem + ": online shows the default look");
            }
            catch (System.Exception e)
            {
                Say("Could not wear: " + e.Message);
            }
        }

        /// <summary>Puts this species back in its default model in the marsh.</summary>
        public void WearDefault()
        {
            try
            {
                store.ClearWorn(state.Species);
                wornKey = "";
                if (GameSession.Exists) GameSession.Instance.RefreshLocalBuild();
                Say("Your " + SpeciesName() + " wears its default look");
            }
            catch (System.Exception e)
            {
                Say("Could not change: " + e.Message);
            }
        }

        // Read from disk only when the species changes or the builds are refreshed, never every frame.
        private string WornKey()
        {
            if (!wornRead || wornSpecies != state.Species)
            {
                wornSpecies = state.Species;
                wornKey = store.WornKey(state.Species);
                wornRead = true;
            }
            return wornKey;
        }

        private string SpeciesName() => SpeciesCatalog.Get(state.Species)?.Name ?? state.Species.ToString();

        public bool LoadBuild(string key)
        {
            if (!store.TryLoad(key, out CreatureBlueprint blueprint))
            {
                Say("Could not read \"" + key + "\"");
                RefreshBuilds();
                return false;
            }
            undo.Do(state, () => state.Load(blueprint));
            buildName = state.Blueprint.Name;
            Say("Loaded \"" + key + "\"");
            return true;
        }

        /// <summary>Paints a body pattern (a Coloration part id, or empty for plain) across the body.</summary>
        public bool SetBodyPattern(string patternId) => undo.Do(state, () => state.SetBodyPattern(patternId));

        /// <summary>
        /// Drops <paramref name="partId"/> at (<paramref name="spineT"/>, <paramref name="angleDeg"/>) as a palette drag
        /// would, mirrored by the current setting. Returns its index, or -1.
        /// </summary>
        public int DropPart(string partId, float spineT, float angleDeg)
        {
            int index = -1;
            undo.Do(state, () => (index = state.PlacePart(partId, spineT, angleDeg)) >= 0);
            if (index >= 0)
            {
                if (rig != null) rig.SetRingTarget(false);
                UiSound.Click();
            }
            else if (CreatureEditorState.IsPlaceable(partId)) Say("This creature already holds " + CreatureBlueprint.MaxAttachments + " parts");
            return index;
        }

        private void RefreshBuilds()
        {
            builds.Clear();
            wornRead = false;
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

                // Undo: a left-button gesture is captured on press (before IMGUI or a drag changes anything) and
                // committed a frame after release, once IMGUI has handled the matching MouseUp.
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (scrollGesture) CommitScrollGesture();
                    mouseGesture = undo.BeginGesture(state) || mouseGesture;
                }
                if (mouse.leftButton.wasReleasedThisFrame) mouseReleaseFrame = Time.frameCount;
                if (mouseGesture && !mouse.leftButton.isPressed && Time.frameCount > mouseReleaseFrame)
                {
                    undo.CommitGesture(state);
                    mouseGesture = false;
                }

                Ray ray = cam.ScreenPointToRay(position);
                bool paletteDragging = paletteDragId != null;
                bool building = mode == Mode.Build;
                bool pegsEditable = building && showPegs && !paletteDragging;

                // Hover feedback: the peg or rotation ring under the mouse lights up. Peg picking is forgiving, and the
                // peg just scrolled keeps the wheel for a moment so it cannot slip off the cursor as it shrinks.
                // The sticky peg-wheel lock holds while the cursor stays near the peg's handle (which moves as the peg
                // grows) or near where it last scrolled, so a peg at its size limit keeps the wheel instead of letting it
                // fall through to the camera.
                int pegUnder = -1;
                bool pegLocked = false;
                if (!overUi && pegsEditable && (drag == Drag.None || drag == Drag.Peg) && rig != null)
                {
                    float since = Time.unscaledTime - scrollPegAt;
                    float hold = UiTheme.S(48f);
                    if (scrollPeg >= 0 && scrollPeg < state.Blueprint.Spine.PegCount
                        && (CreatureScrollRouter.KeepsPeg(since, rig.PegScreenDistance(cam, scrollPeg, position), PegScrollHoldSeconds, hold)
                            || CreatureScrollRouter.KeepsPeg(since, Vector2.Distance(scrollPegMouse, position), PegScrollHoldSeconds, hold)))
                    {
                        pegUnder = scrollPeg;
                        pegLocked = true;
                    }
                    else if (rig.FindPeg(cam, ray, position, UiTheme.S(14f), out int peg)) pegUnder = peg;
                }
                if (rig != null) rig.SetHoveredPeg(drag == Drag.Peg ? state.SelectedIndex : pegUnder, state);
                hoverRing = -1;
                if (!overUi && building && !paletteDragging && drag == Drag.None && rig != null && rig.HitRing(cam, position, RingPickPixels, out CreatureRotationAxis under, out _))
                    hoverRing = (int)under;
                if (rig != null) rig.SetRingHighlight(hoverRing, drag == Drag.Ring ? (int)ringAxis : -1);

                if (studioCamera != null)
                {
                    if (mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame) studioCamera.Orbit(delta);
                    if (mouse.middleButton.isPressed && !mouse.middleButton.wasPressedThisFrame) studioCamera.Pan(delta);
                }
                // One decision per frame: a panel, else the peg, else the camera. Never two.
                float scroll = mouse.scroll.ReadValue().y;
                LastScrollTarget = CreatureScrollRouter.Route(scroll, overUi, pegUnder >= 0, pegsEditable, pegLocked);
                switch (LastScrollTarget)
                {
                    case CreatureScrollTarget.Peg:
                        // A new burst (or another peg) starts one undo step; the wheel is spent on the peg even at
                        // its smallest or largest size.
                        if (scrollGesture && pegUnder != scrollPeg) CommitScrollGesture();
                        if (!undo.GestureOpen) scrollGesture = undo.BeginGesture(state);
                        state.ScrollPeg(pegUnder, Mathf.Sign(scroll) * Mathf.Clamp(Mathf.Abs(scroll) / 120f, 0.25f, 3f));
                        scrollPeg = pegUnder;
                        scrollPegAt = Time.unscaledTime;
                        scrollPegMouse = position;
                        break;
                    case CreatureScrollTarget.Camera:
                        if (studioCamera != null) studioCamera.Zoom(Mathf.Sign(scroll) * Mathf.Min(3f, Mathf.Abs(scroll) / 120f + 0.5f));
                        break;
                }

                // The burst ends when the wheel settles or the pointer leaves the peg.
                if (scrollGesture && (Time.unscaledTime - scrollPegAt >= ScrollSettleSeconds || pegUnder != scrollPeg)) CommitScrollGesture();

                if (paletteDragging) UpdatePaletteDrag(mouse, ray, position);
                else if (building)
                {
                    if (mouse.leftButton.wasPressedThisFrame && !overUi) BeginLeft(cam, ray, position);
                    else if (mouse.leftButton.isPressed && drag != Drag.None) ContinueLeft(cam, position);
                    if (mouse.leftButton.wasReleasedThisFrame) drag = Drag.None;
                }
            }

            if (keys != null && GUIUtility.keyboardControl == 0) HandleKeys(keys);

            if (rig != null)
            {
                rig.Sync(state, showPegs && mode == Mode.Build);
                if (mode == Mode.Animate && clip != CreatureAnimationClip.None)
                {
                    clipTime += Time.unscaledDeltaTime * clipSpeed;
                    rig.Animate(clip, clipTime);
                }
                // Feet reach the floor (and walk, tuck or reach) after the body and parts are posed.
                rig.UpdateLegs(mode == Mode.Animate ? clip : CreatureAnimationClip.None, clipTime);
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

        private void CommitScrollGesture()
        {
            if (scrollGesture) undo.CommitGesture(state);
            scrollGesture = false;
        }

        // ---------- Animate tab ----------

        /// <summary>
        /// Switches between Build and Animate. Animate drops the selection and any drag and hides handles; Build stops
        /// the clip and puts the creature back on its exact blueprint pose.
        /// </summary>
        public void SetMode(Mode next)
        {
            if (next == mode) return;
            mode = next;
            CancelPaletteDrag();
            drag = Drag.None;
            if (mode == Mode.Animate)
            {
                state.ClearSelection();
                if (clip == CreatureAnimationClip.None) PlayClip(CreatureAnimationClip.Idle);
            }
            else
            {
                clip = CreatureAnimationClip.None;
                clipTime = 0f;
                if (rig != null) rig.ResetAnimation();
            }
        }

        /// <summary>Plays <paramref name="next"/> from its start (None stops and restores the rest pose).</summary>
        public void PlayClip(CreatureAnimationClip next)
        {
            clip = next;
            clipTime = 0f;
            if (next == CreatureAnimationClip.None && rig != null) rig.ResetAnimation();
        }

        // ---------- Palette drag-and-drop ----------

        private void BeginPaletteDrag(string partId)
        {
            Mouse mouse = Mouse.current;
            paletteDragId = partId;
            paletteDragActive = false;
            paletteDragStart = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            dropValid = false;
            drag = Drag.None;
            state.ClearSelection();
        }

        private void UpdatePaletteDrag(Mouse mouse, Ray ray, Vector2 position)
        {
            if (!paletteDragActive && (position - paletteDragStart).sqrMagnitude >= DragThresholdPixels * DragThresholdPixels) paletteDragActive = true;

            dropValid = false;
            if (paletteDragActive && !OverPanel(position) && rig.RaycastBody(ray, out Vector3 point, out _)
                && CreatureSurfaceLocator.TryLocate(state.Blueprint.Spine, point, out dropT, out dropAngle))
                dropValid = true;
            if (dropValid) rig.ShowPreview(state.Blueprint.Spine, paletteDragId, dropT, dropAngle, state.MirrorNewParts);
            else rig.HidePreview();

            if (mouse.leftButton.isPressed) return;
            string id = paletteDragId;
            bool dropped = paletteDragActive && dropValid;
            bool moved = paletteDragActive;
            CancelPaletteDrag();
            if (dropped) DropPart(id, dropT, dropAngle);
            else if (moved) Say("Dropped off the body: nothing placed");
            else Say("Drag a part onto the body to place it");
        }

        private void CancelPaletteDrag()
        {
            paletteDragId = null;
            paletteDragActive = false;
            dropValid = false;
            if (rig != null) rig.HidePreview();
        }

        // ---------- Body clicks ----------

        private float RingPickPixels => UiTheme.S(9f);

        private void BeginLeft(Camera cam, Ray ray, Vector2 mouse)
        {
            dragStartMouse = mouse;
            dragMoved = false;
            drag = Drag.None;

            // The selected part's rotation rings sit in front of everything.
            if (rig.HitRing(cam, mouse, RingPickPixels, out CreatureRotationAxis axis, out Vector3 grab))
            {
                drag = Drag.Ring;
                dragMoved = true;
                ringAxis = axis;
                ringOnMirror = rig.RingOnMirrorCopy;
                ringLastMouse = mouse;
                Vector3 center = rig.RingCenterWorld;
                Vector3 normal = rig.RingAxisWorld(axis);
                ringPlaneValid = TryRingPlane(ray, center, normal, out ringLastPoint);
                // Edge-on fallback: drag along the ring's tangent on screen, one ring radius of pixels per radian.
                Vector3 tangent = Vector3.Cross(normal, grab - center).normalized;
                const float eps = 0.01f;
                Vector2 a = cam.WorldToScreenPoint(grab), b = cam.WorldToScreenPoint(grab + tangent * eps);
                ringScreenTangent = (b - a) / eps * rig.RingRadiusWorld;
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
                rig.SetRingTarget(mirror);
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
            if (drag == Drag.Ring)
            {
                Vector3 center = rig.RingCenterWorld;
                Vector3 normal = rig.RingAxisWorld(ringAxis);
                float degrees;
                if (TryRingPlane(ray, center, normal, out Vector3 point))
                {
                    degrees = ringPlaneValid ? CreatureRotationRing.PlaneDragAngle(center, normal, ringLastPoint, point) : 0f;
                    ringLastPoint = point;
                    ringPlaneValid = true;
                }
                else
                {
                    degrees = CreatureRotationRing.ScreenDragAngle(ringScreenTangent, mouse - ringLastMouse);
                    ringPlaneValid = false;
                }
                ringLastMouse = mouse;
                if (Mathf.Abs(degrees) > 1e-4f) state.RotateSelected(ringAxis, degrees, ringOnMirror);
                return;
            }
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

        // The ring's plane, unless it is seen nearly edge-on (then the screen-tangent fallback takes over).
        private static bool TryRingPlane(Ray ray, Vector3 center, Vector3 normal, out Vector3 point)
        {
            point = default;
            if (Mathf.Abs(Vector3.Dot(ray.direction.normalized, normal)) < CreatureRotationRing.EdgeOnCos) return false;
            var plane = new Plane(normal, center);
            if (!plane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        private void HandleKeys(Keyboard keys)
        {
            if (mode == Mode.Animate)
            {
                if (keys.escapeKey.wasPressedThisFrame) SetMode(Mode.Build);
                if (keys.fKey.wasPressedThisFrame && studioCamera != null) studioCamera.ResetView();
                return;
            }
            bool ctrl = keys.ctrlKey.isPressed || keys.leftCommandKey.isPressed || keys.rightCommandKey.isPressed;
            bool held = Mouse.current != null && Mouse.current.leftButton.isPressed;
            if (ctrl && !held)
            {
                if (keys.zKey.wasPressedThisFrame)
                {
                    if (keys.shiftKey.isPressed) RedoStep();
                    else UndoStep();
                }
                else if (keys.yKey.wasPressedThisFrame) RedoStep();
                return;
            }
            if (keys.deleteKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame) undo.Do(state, state.DeleteSelected);
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (paletteDragId != null) CancelPaletteDrag();
                else state.ClearSelection();
            }
            if (keys.mKey.wasPressedThisFrame) ToggleSymmetry();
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
            var left = new Rect(margin, panelTop, UiTheme.S(300f), Screen.height - panelTop - margin);
            if (mode == Mode.Animate) DrawAnimate(left);
            else
            {
                DrawPalette(left);
                float rightWidth = UiTheme.S(360f);
                DrawRight(new Rect(Screen.width - margin - rightWidth, panelTop, rightWidth, Screen.height - panelTop - margin));
            }
            DrawHint(margin);
            DrawDragLabel();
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
            UiTheme.Label(new Rect(bar.x + pad + UiTheme.S(166f), bar.y, UiTheme.S(170f), height), "CREATURE EDITOR", Middle(UiTheme.Eyebrow), UiTheme.Accent);
            float modeX = bar.x + pad + UiTheme.S(340f);
            for (int i = 0; i < ModeNames.Length; i++)
            {
                var cell = new Rect(modeX + i * UiTheme.S(112f), bar.y + pad, UiTheme.S(106f), buttonHeight);
                bool on = (int)mode == i;
                if (UiWidgets.Button(nav, cell, ModeNames[i], true, on) && !on) SetMode((Mode)i);
                if (on) UiTheme.Fill(new Rect(cell.x + UiTheme.S(14f), cell.yMax - UiTheme.S(3f), cell.width - UiTheme.S(28f), UiTheme.S(2f)), UiTheme.Accent);
            }

            float speciesWidth = UiTheme.S(130f);
            float speciesX = bar.center.x - speciesWidth * SpeciesNames.Length * 0.5f;
            for (int i = 0; i < SpeciesOrder.Length; i++)
            {
                var cell = new Rect(speciesX + i * speciesWidth, bar.y + pad, speciesWidth - UiTheme.S(6f), buttonHeight);
                bool on = state.Species == SpeciesOrder[i];
                if (UiWidgets.Button(nav, cell, SpeciesNames[i], mode == Mode.Build, on) && !on) SwitchSpecies(SpeciesOrder[i]);
                if (on) UiTheme.Fill(new Rect(cell.x + UiTheme.S(14f), cell.yMax - UiTheme.S(3f), cell.width - UiTheme.S(28f), UiTheme.S(2f)), UiTheme.Accent);
            }

            float rightX = bar.xMax - pad;
            float w = UiTheme.S(112f);
            rightX -= w;
            if (UiWidgets.Button(nav, new Rect(rightX, bar.y + pad, w, buttonHeight), "Reset View") && studioCamera != null) studioCamera.ResetView();
            rightX -= w + UiTheme.S(8f);
            if (UiWidgets.Button(nav, new Rect(rightX, bar.y + pad, w, buttonHeight), showPegs ? "Pegs: On" : "Pegs: Off", mode == Mode.Build)) showPegs = !showPegs;
            float pillWidth = UiTheme.S(250f);
            rightX -= pillWidth + UiTheme.S(12f);
            DrawSymmetryPill(new Rect(rightX, bar.y + pad, pillWidth, buttonHeight));
            float small = UiTheme.S(76f);
            rightX -= small + UiTheme.S(12f);
            if (UiWidgets.Button(nav, new Rect(rightX, bar.y + pad, small, buttonHeight), "Redo", mode == Mode.Build && undo.CanRedo)) RedoStep();
            rightX -= small + UiTheme.S(6f);
            if (UiWidgets.Button(nav, new Rect(rightX, bar.y + pad, small, buttonHeight), "Undo", mode == Mode.Build && undo.CanUndo)) UndoStep();
            return bar.yMax;
        }

        // The Symmetry toggle as a pill whose state reads at a glance: a bright accent pill with two linked dots when
        // pairing is on, a muted outline with one dot when off. M toggles it too.
        private void DrawSymmetryPill(Rect r)
        {
            bool on = state.MirrorNewParts;
            bool enabled = mode == Mode.Build;
            bool pressed = UiWidgets.Button(nav, r, "", enabled, on);
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            float radius = r.height * 0.5f;
            Color fill = on ? UiTheme.Accent : hover ? UiTheme.Hover : UiTheme.Raised;
            if (!enabled) fill.a *= 0.45f;
            UiTheme.Fill(r, fill, radius, on ? Color.Lerp(UiTheme.Accent, Color.white, hover ? 0.5f : 0.25f) : hover ? UiTheme.Accent : UiTheme.LineStrong);

            Color ink = on ? UiTheme.Ink : enabled ? UiTheme.Muted : UiTheme.Faint;
            float dot = r.height * 0.26f;
            float cy = r.center.y;
            float x = r.x + radius * 0.75f;
            if (on)
            {
                // Two mirrored dots joined across the midline: a pair.
                UiTheme.Fill(new Rect(x, cy - dot * 0.5f, dot, dot), ink, dot * 0.5f);
                UiTheme.Fill(new Rect(x + dot * 0.9f, cy - UiTheme.S(1f), dot * 0.6f, UiTheme.S(2f)), ink);
                UiTheme.Fill(new Rect(x + dot * 1.4f, cy - dot * 0.5f, dot, dot), ink, dot * 0.5f);
            }
            else UiTheme.Fill(new Rect(x + dot * 0.7f, cy - dot * 0.5f, dot, dot), UiTheme.Line, dot * 0.5f, ink);

            float textX = x + dot * 2.8f;
            float keyWidth = UiTheme.S(24f);
            var text = new Rect(textX, r.y, r.xMax - textX - keyWidth - radius * 0.6f, r.height);
            UiTheme.Label(text, on ? "Paired (Symmetry ON)" : "Single (Symmetry OFF)", PillText(), ink);
            var key = new Rect(r.xMax - radius * 0.6f - keyWidth, cy - UiTheme.S(11f), keyWidth, UiTheme.S(22f));
            UiTheme.Fill(key, on ? new Color(0f, 0f, 0f, 0.16f) : UiTheme.Line, UiTheme.S(4f), on ? new Color(0f, 0f, 0f, 0.3f) : UiTheme.LineStrong);
            UiTheme.Label(key, "M", Center(UiTheme.Small), ink);
            if (pressed) ToggleSymmetry();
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
            // A grid of 3D thumbnail tiles; press a tile and drag it onto the body.
            const int columns = 2;
            float gap = UiTheme.S(8f);
            float contentWidth = width - UiTheme.S(14f);
            float tileWidth = (contentWidth - gap * (columns - 1)) / columns;
            float labelHeight = UiTheme.S(24f);
            float tileHeight = tileWidth * 0.78f + labelHeight;
            int rows = (paletteParts.Count + columns - 1) / columns;
            var content = new Rect(0f, 0f, contentWidth, rows * (tileHeight + gap));
            if (Event.current.type == EventType.Repaint) hoveredTile = null;
            Vector2 tooltipAt = Vector2.zero;
            paletteScroll = GUI.BeginScrollView(listArea, paletteScroll, content, false, false);
            for (int i = 0; i < paletteParts.Count; i++)
            {
                CatalogPart part = paletteParts[i];
                var r = new Rect((i % columns) * (tileWidth + gap), (i / columns) * (tileHeight + gap), tileWidth, tileHeight);
                bool held = paletteDragId == part.Id;
                bool hover = paletteDragId == null && r.Contains(Event.current.mousePosition) && new Rect(paletteScroll, listArea.size).Contains(Event.current.mousePosition);
                UiTheme.Fill(r, held || hover ? UiTheme.Hover : UiTheme.Raised, UiTheme.S(6f), held || hover ? UiTheme.Accent : UiTheme.Line);
                var iconRect = new Rect(r.x + UiTheme.S(4f), r.y + UiTheme.S(4f), r.width - UiTheme.S(8f), r.height - labelHeight - UiTheme.S(6f));
                Texture2D icon = thumbnails?.Get(part.Id);
                if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleAndCrop, false);
                else UiTheme.Label(iconRect, CreatureEditorPalette.CategoryLabel(part.Slot), Center(UiTheme.Small), UiTheme.Faint);
                UiTheme.Label(new Rect(r.x + UiTheme.S(4f), r.yMax - labelHeight, r.width - UiTheme.S(8f), labelHeight - UiTheme.S(2f)), part.Name,
                    Center(UiTheme.Small), held ? UiTheme.Accent : UiTheme.Text);
                if (hover && Event.current.type == EventType.Repaint)
                {
                    hoveredTile = part.Id;
                    tooltipAt = r.position + new Vector2(r.width, 0f) - paletteScroll + listArea.position;
                }
                Event e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
                {
                    BeginPaletteDrag(part.Id);
                    UiSound.Click();
                    e.Use();
                }
            }
            GUI.EndScrollView();
            if (hoveredTile != null && Event.current.type == EventType.Repaint) DrawTileTooltip(hoveredTile, tooltipAt);

            float fy = area.yMax - pad - footer + UiTheme.S(8f);
            var mirrorNote = new Rect(x, fy, width, UiTheme.S(38f));
            UiTheme.Fill(mirrorNote, state.MirrorNewParts ? new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.14f) : UiTheme.Raised, UiTheme.S(6f),
                state.MirrorNewParts ? UiTheme.Accent : UiTheme.Line);
            UiTheme.Label(mirrorNote, state.MirrorNewParts ? "New parts go on as mirrored pairs" : "New parts go on one at a time", Center(UiTheme.Small),
                state.MirrorNewParts ? UiTheme.Accent : UiTheme.Muted);
            UiTheme.Label(new Rect(x, fy + UiTheme.S(44f), width, UiTheme.S(36f)),
                paletteDragId != null ? "Release on the body to place, off it to cancel." : "Drag a part onto the body to place it.", UiTheme.Small, UiTheme.Muted);
        }

        private void DrawTileTooltip(string partId, Vector2 at)
        {
            CatalogPart part = PartCatalog.Get(partId);
            if (part == null) return;
            var r = new Rect(at.x + UiTheme.S(8f), at.y, UiTheme.S(240f), UiTheme.S(58f));
            UiTheme.Fill(r, UiTheme.PanelSolid, UiTheme.S(6f), UiTheme.LineStrong);
            UiTheme.Label(new Rect(r.x + UiTheme.S(10f), r.y + UiTheme.S(6f), r.width - UiTheme.S(20f), UiTheme.S(22f)), part.Name, UiTheme.Body, UiTheme.Text);
            UiTheme.Label(new Rect(r.x + UiTheme.S(10f), r.y + UiTheme.S(30f), r.width - UiTheme.S(20f), UiTheme.S(20f)),
                SpeciesNames[(int)part.SourceSpecies] + " " + CreatureEditorPalette.CategoryLabel(part.Slot).ToLowerInvariant() + "  ·  drag onto the body", UiTheme.Small, UiTheme.Faint);
        }

        private void DrawAnimate(Rect area)
        {
            Panel(area);
            float pad = UiTheme.S(14f);
            float x = area.x + pad;
            float width = area.width - pad * 2f;
            float y = area.y + pad;
            UiTheme.Label(new Rect(x, y, width, UiTheme.S(20f)), "TEST DRIVE", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(28f);
            for (int i = 0; i < Clips.Length; i++)
            {
                var r = new Rect(x, y, width, UiTheme.S(42f));
                bool on = clip == Clips[i];
                if (UiWidgets.Button(nav, r, Clips[i].ToString(), true, on)) PlayClip(Clips[i]);
                if (on) UiTheme.Fill(new Rect(r.x + UiTheme.S(14f), r.yMax - UiTheme.S(3f), r.width - UiTheme.S(28f), UiTheme.S(2f)), UiTheme.Accent);
                y += UiTheme.S(48f);
            }
            y += UiTheme.S(8f);
            clipSpeed = UiWidgets.Slider(nav, new Rect(x, y, width, UiTheme.S(40f)), "Speed", clipSpeed, 0.25f, 2f, 0.05f, clipSpeed.ToString("0.00") + "x");
            y += UiTheme.S(48f);
            if (UiWidgets.Button(nav, new Rect(x, y, width, UiTheme.S(38f)), "Reset Pose", clip != CreatureAnimationClip.None)) PlayClip(CreatureAnimationClip.None);
            y += UiTheme.S(48f);
            UiTheme.Label(new Rect(x, y, width, UiTheme.S(60f)), "Wings flap, legs stride and mouths snap from wherever you placed them. Back to Build restores the pose.",
                UiTheme.Small, UiTheme.Faint);
        }

        private void DrawRight(Rect area)
        {
            Panel(area);
            float pad = UiTheme.S(14f);
            rightTab = UiWidgets.Tabs(nav, new Rect(area.x + pad, area.y + pad, area.width - pad * 2f, UiTheme.S(38f)), RightTabs, rightTab);
            var view = new Rect(area.x + pad, area.y + pad + UiTheme.S(48f), area.width - pad * 2f, area.height - pad * 2f - UiTheme.S(48f));
            float contentHeight = rightTab == 0 ? SelectedHeight() : rightTab == 1 ? BodyHeight() : UiTheme.S(170f) + builds.Count * UiTheme.S(44f);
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
                    (info != null ? CreatureEditorPalette.CategoryLabel(info.Slot) : "Part") + (part.PlacementCount == 2 ? "  ·  mirrored pair" : "") + "  ·  drag to slide, rings to turn",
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
                UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "Drag to bend the body, scroll on it to grow or shrink", UiTheme.Small, UiTheme.Muted);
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

        private float BodyHeight() => UiTheme.S(2f * 250f + 70f) + ((patterns.Count + 1) / 2) * UiTheme.S(44f);

        private void DrawBody(float width)
        {
            float y = 0f;
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "PATTERN / CAMO", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(26f);
            float half = (width - UiTheme.S(8f)) * 0.5f;
            string current = state.Blueprint.BodyPatternId;
            for (int i = 0; i < patterns.Count; i++)
            {
                var cell = new Rect((i % 2) * (half + UiTheme.S(8f)), y + (i / 2) * UiTheme.S(44f), half, UiTheme.S(38f));
                bool on = patterns[i] == current;
                if (UiWidgets.Button(nav, cell, CreatureBodyPattern.NameFor(patterns[i]), true, on) && !on) SetBodyPattern(patterns[i]);
            }
            y += ((patterns.Count + 1) / 2) * UiTheme.S(44f);
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "Painted on the body in the base and accent colours", UiTheme.Small, UiTheme.Faint);
            y += UiTheme.S(30f);
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "BODY BASE", UiTheme.Eyebrow, UiTheme.Muted);
            y += UiTheme.S(26f);
            if (ColorPicker(ref y, width, state.Blueprint.BodyBaseColor, out Color32 picked)) state.SetBodyBaseColor(picked);
            y += UiTheme.S(14f);
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), "BODY ACCENT (PATTERN)", UiTheme.Eyebrow, UiTheme.Muted);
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
            string worn = WornKey();
            if (UiWidgets.Button(nav, new Rect(0f, y, half, UiTheme.S(38f)), "Wear in Marsh")) WearBuild();
            if (UiWidgets.Button(nav, new Rect(half + UiTheme.S(8f), y, half, UiTheme.S(38f)), "Default Look", worn.Length > 0)) WearDefault();
            y += UiTheme.S(42f);
            UiTheme.Label(new Rect(0f, y, width, UiTheme.S(20f)), worn.Length > 0 ? "Worn: " + worn : "Worn: default look", UiTheme.Small, UiTheme.Faint);
            y += UiTheme.S(26f);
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
            bool placing = paletteDragId != null;
            string text = mode == Mode.Animate
                ? "Animate  ·  pick a clip  ·  Right-drag orbit  ·  Middle-drag pan  ·  Scroll zoom  ·  Esc back to Build"
                : placing
                ? "Placing " + (PartCatalog.Get(paletteDragId)?.Name ?? "") + (state.MirrorNewParts ? " (mirrored)" : "") + "  ·  release on the body  ·  off the body or Esc cancels"
                : "Drag parts onto the body  ·  Drag to slide  ·  Rings turn  ·  Scroll peg: size  ·  Scroll: zoom  ·  Right orbit  ·  Middle pan  ·  Ctrl+Z undo  ·  Del  ·  M  ·  H  ·  F";
            float width = Mathf.Min(UiTheme.S(900f), Screen.width - UiTheme.S(mode == Mode.Animate ? 360f : 720f));
            if (width < UiTheme.S(200f)) return;
            var r = new Rect((Screen.width - width) * 0.5f, Screen.height - margin - UiTheme.S(34f), width, UiTheme.S(34f));
            UiTheme.Fill(r, UiTheme.Panel, UiTheme.S(8f), UiTheme.Line);
            if (Event.current.type == EventType.Layout) panels.Add(r);
            UiTheme.Label(r, text, Center(UiTheme.Small), placing ? UiTheme.Accent : UiTheme.Muted);
        }

        // The part riding under the cursor during a palette drag.
        private void DrawDragLabel()
        {
            if (paletteDragId == null || !paletteDragActive || Mouse.current == null) return;
            Vector2 m = Mouse.current.position.ReadValue();
            var at = new Vector2(m.x, Screen.height - m.y);
            string text = (PartCatalog.Get(paletteDragId)?.Name ?? paletteDragId) + (dropValid ? "  ·  release to place" : "  ·  over the body");
            var r = new Rect(at.x + UiTheme.S(16f), at.y + UiTheme.S(10f), UiTheme.S(260f), UiTheme.S(28f));
            UiTheme.Fill(r, UiTheme.Panel, UiTheme.S(6f), dropValid ? UiTheme.Accent : UiTheme.Line);
            UiTheme.Label(r, text, Center(UiTheme.Small), dropValid ? UiTheme.Accent : UiTheme.Muted);
        }

        private static GUIStyle middleCache;
        private static GUIStyle centerCache;

        private static GUIStyle pillCache;

        private static GUIStyle PillText()
        {
            GUIStyle source = UiTheme.ButtonText;
            if (pillCache == null || pillCache.font != source.font || pillCache.fontSize != source.fontSize)
                pillCache = new GUIStyle(source) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            return pillCache;
        }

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
