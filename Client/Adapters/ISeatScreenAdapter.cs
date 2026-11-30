using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// Every read and write the Seat makes on the mission screen and the mission's camera (build-spec 5.4), so the state machine runs
/// in a test. A client type: <c>MissionScreen</c> and <c>MissionMainAgentController</c> sit in the client-only
/// <c>TaleWorlds.MountAndBlade.View</c> assembly (ADR-013), and no core code calls it. All members run on the main thread, from the
/// mission screen tick, from <c>UpdateOverridenCamera</c> and from <c>OnMissionTick</c>.
/// </summary>
internal interface ISeatScreenAdapter
{
    /// <summary>The mission's mode, photo mode, custom camera and ended state right now, whether a warg rage holds the hero, and whether the radial menu is active.</summary>
    SeatEngineFacts ReadFacts();

    /// <summary>The camera the player has now, and the view angle in degrees it renders with; false when it cannot be read.</summary>
    bool TryReadCamera(out SeatPose pose, out float viewAngle);

    /// <summary>The ground height under a point: the larger of the terrain and the water level, measured from <paramref name="fromZ"/> down.</summary>
    float GroundHeight(float x, float y, float fromZ);

    /// <summary>The point itself while inside the mission boundaries, else the closest boundary position.</summary>
    (float X, float Y) ClampToBoundary(float x, float y);

    /// <summary>This frame's flight input from the engine's own game keys, the mouse and the wheel.</summary>
    SeatInput ReadInput(float dt);

    /// <summary>
    /// The Z of the scene's <c>camera_height_limiter</c> entity, which the engine's free camera stops at (MissionScreen.cs:1894-1897). Read
    /// once at entry. No tag reads as 0, and a Z at or below 0 means no limit.
    /// </summary>
    float ReadHeightLimit();

    /// <summary>Hands the engine the frame: camera frame, vertical field of view, scene camera and audio listener.</summary>
    void ApplyFrame(SeatPose pose, float viewAngle, float listenerZ);

    /// <summary>Shuts the hero's controller gate (<c>false</c>) or opens it again (<c>true</c>).</summary>
    void SetHeroController(bool enabled);

    /// <summary>
    /// Writes the look the Seat ended on, so the engine's camera continues from it: the bearing, and the elevation (the vanilla sign of the
    /// pitch) through a private setter. False when that setter is missing, which leaves a visible jump in the glide's vertical angle.
    /// </summary>
    bool WriteLook(float yaw, float pitch);

    /// <summary>
    /// Arms the engine's own return glide to the hero. False when the camera has no agent to follow, and then the engine's listener is not
    /// called, because its branch would zero the bearing and elevation that <see cref="WriteLook"/> just wrote.
    /// </summary>
    bool BeginGlide();

    /// <summary>Shows one of the Seat's messages to the player. <paramref name="argument"/> fills the message's variable (the mission time level).</summary>
    void Say(SeatMessage message, string? argument = null);

    /// <summary>The order panel is open: the engine's plain <c>Mission.IsOrderMenuOpen</c> (build-spec 6.1).</summary>
    bool IsPanelOpen();

    /// <summary>The middle mouse button is down, read from the raw input: the click shield can take the buttons from the scene layer, which looks with the cursor hidden.</summary>
    bool LookHeld();

    /// <summary>
    /// The push the pointer's place in the window gives the flight (camera feel): right and forward, each from -1 to 1. Zero while another
    /// layer than the scene's or the Seat's own holds the focus (a menu or a popup), while the mouse is not the active device, and with the
    /// pointer outside the window, and while it is over an order panel button (the shield holds it). The caller asks only with the cursor shown, no middle look held and the setting on.
    /// </summary>
    (float Right, float Forward) ReadEdgeScroll();

    /// <summary>
    /// The mouse's buttons, pointer and the Shift and Control keys as this screen tick sees them, read from the click shield's own input (the scene
    /// layer has no mouse buttons while the shield holds them).
    /// </summary>
    SeatPointerFrame ReadPointer();

    /// <summary>Tells the click shield that the command mouse is live (<c>true</c>: it covers the whole screen) or not.</summary>
    void SetCommandMouse(bool live);

    /// <summary>
    /// Hands this frame's clicks on the order panel to the panel's own view model methods (Marshal's Word stage M7, build-spec 6.1), once a
    /// screen tick while the panel is open and the cursor is shown. Acted when a click reached a view model method, SiteMissing when the
    /// view model of a widget cannot be read (the relay is off for the mission), else Idle.
    /// </summary>
    SeatRelayResult RelayPanelClicks();

    /// <summary>
    /// Shows or hides the cursor. The adapter builds one small layer on the first show (it asks the screen manager for a visible cursor and
    /// takes no input) and after that only toggles that layer's mouse visibility, as the banner editor and the face generator do; the
    /// screen finalizes the layer at teardown. Hiding with no layer built is a no-op, and it is safe at every teardown path.
    /// </summary>
    void SetCursor(bool show);

    /// <summary>Asks the engine not to move the cursor when it hides, so it comes back where it was (<c>MBWindowManager.DontChangeCursorPos</c>).</summary>
    void HoldCursorPosition();

    /// <summary>The player's own ways to close the panel that this frame shows (build-spec 6.2).</summary>
    SeatCloseSignals ReadCloseSignals();

    /// <summary>
    /// Opens the order panel again; false when the view model cannot be reached. True means the site was reached: the engine can still refuse
    /// without a word (<c>MissionOrderVM.OpenToggleOrder</c> returns when the hero or the last troop is gone), so the caller reads
    /// <see cref="IsPanelOpen"/> to know that the panel opened.
    /// </summary>
    bool OpenPanel();

    /// <summary>Closes the order panel the way the engine's own close does (<c>MissionOrderVM.TryCloseToggleOrder</c>); a no-op when it cannot be reached.</summary>
    void ClosePanel();

    /// <summary>
    /// Ends the order panel's slow-down of mission time (the engine's request 864, added when the panel opens with the game option on) and tells the
    /// order handler it is gone, so the handler's own close and option paths never remove an id that is absent (<c>Mission.RemoveTimeSpeedRequest</c>
    /// throws on one). A no-op when the handler holds no such request. The Seat's own time request is another id and is not touched.
    /// </summary>
    void ReleaseOrderSlowdown();

    /// <summary>The troop transfer menu is open (<c>Mission.IsTransferMenuOpen</c>). The Transfer order closes the panel on purpose.</summary>
    bool TransferMenuOpen();

    /// <summary>The engine's flag that stops every Gauntlet draw (<c>MBDebug.DisableAllUI</c>), which no other TAOM code writes.</summary>
    bool ReadUiHidden();

    void WriteUiHidden(bool hidden);

    /// <summary>A dialog shows over the mission.</summary>
    bool DialogShown();

    /// <summary>A layer other than the mission's scene layer holds the focus.</summary>
    bool OtherLayerFocused();

    /// <summary>
    /// Keeps to something (build-spec section 7): with the panel open and one company selected, that company; else the soldier under the
    /// pointer (the cursor when shown, else the screen centre). The adapter holds the target. None when nothing is there.
    /// </summary>
    SeatKeepKind TryKeep();

    /// <summary>The kept target's position, or gone: the soldier is not in the mission or the company has no units.</summary>
    SeatTargetRead ReadKept();

    /// <summary>Drops the kept target.</summary>
    void Unkeep();

    /// <summary>Real seconds since the application started (<c>Time.ApplicationTime</c>): it runs under a pause and does not stretch with mission time.</summary>
    float RealSeconds();

    /// <summary>Takes the nearest eligible soldier of the kept company, else the one at the pointer, for the player (build-spec section 9), from the mission tick only.</summary>
    SeatTakeResult TryTake();

    /// <summary>The engine's fast forward flag, its fixed step, the pause, and whether the Seat's request is held (build-spec section 10).</summary>
    SeatTimeState ReadTime();

    /// <summary>Applies a level of 2, 4 or 10 through <c>FordsMissionSpeed</c> (null logger): 2 and 4 write the fixed step of this frame, 10 raises the engine's fast forward flag.</summary>
    void ApplyFastTime(int level, float realDt);

    /// <summary>Fast forward off and the fixed step off.</summary>
    void StopFastTime();

    /// <summary>Adds the Seat's time speed request. Adding does not replace, so the caller removes a held one first.</summary>
    void AddSlowRequest(float factor);

    /// <summary>Removes the Seat's request. Removing an absent id throws (<c>Mission.RemoveTimeSpeedRequest</c>), so the caller reads <see cref="ReadTime"/> first.</summary>
    void RemoveSlowRequest();

    /// <summary>Writes <c>MissionState.Paused</c>.</summary>
    void SetPaused(bool paused);

    /// <summary>Another view runs the mission's clock every frame (the Long Defeat HUD), so fast time would be written back at once.</summary>
    bool ClockOwnedElsewhere();

    /// <summary>The order panel is open, the view is first person, and the mission is in Battle mode: three field reads, once a screen tick.</summary>
    SeatRiseRead ReadRise();

    /// <summary>How high the panel lifts the view in this mission: the field height, the siege height, or none.</summary>
    float LiftHeight();

    /// <summary>Writes the camera target's offset: <c>(0, 0, metres)</c>, and exactly <c>Vec3.Zero</c> for zero.</summary>
    void SetPanelLift(float metres);
}
