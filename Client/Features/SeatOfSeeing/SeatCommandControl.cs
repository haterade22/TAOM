using System;
using System.Globalization;
using TAOM.Client.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing;

/// <summary>The Seat's command mouse (Seat build-spec 6.4): a left click selects, a right click orders, a right drag draws a line.</summary>
internal sealed class SeatCommandControl
{
    private readonly ISeatCommandAdapter _adapter;
    private readonly IOutcomeLog _outcomes;
    private readonly string _key;
    private readonly Action<SeatMessage> _say;
    private readonly SeatPointerBuffer _buffer = new();
    private bool _leftArmed;
    private bool _rightDown;
    private bool _lineStarted;
    private bool _refusalNoted;
    private bool _panelOpen;
    private bool _boxArmed;
    private bool _refused;
    private float _boxX;
    private float _boxY;

    internal SeatCommandControl(ISeatCommandAdapter adapter, IOutcomeLog outcomes, string missionKey, Action<SeatMessage>? say = null)
    {
        _adapter = adapter;
        _outcomes = outcomes;
        _key = missionKey;
        _say = say ?? (_ => { });
    }

    /// <summary>
    /// Called by the screen tick with what it read of the mouse; a frame with nothing to act on is not kept. The rectangle is drawn here, from the
    /// frame the screen shows, so it follows the pointer with no frame of delay and no wait for the mission tick; it only displays, and the
    /// selection is still written by <see cref="OnMissionTick"/>.
    /// </summary>
    internal void Capture(in SeatPointerFrame frame)
    {
        ShowBox(in frame);
        if (frame.HasEdge || frame.RightDown || _rightDown || _leftArmed)
            _buffer.Capture(in frame);
    }

    /// <summary>The command mouse stopped being live (or the Seat ended): forgets a waiting frame, a held button and a previewed line.</summary>
    internal void Reset()
    {
        _buffer.Clear();
        _boxArmed = false;
        _refused = false;
        _leftArmed = false;
        _rightDown = false;
        _lineStarted = false;
        _refusalNoted = false;
        _adapter.LineCancel();
        _adapter.BoxHide();
    }

    /// <summary>The middle button is looking: hides the rectangle and drops the drag, so the release that follows selects nothing.</summary>
    internal void LookStarted()
    {
        _buffer.Clear();
        _leftArmed = false;
        _boxArmed = false;
        _rightDown = false;
        _lineStarted = false;
        _adapter.LineCancel();
        _adapter.BoxHide();
    }

    /// <summary>The Seat is finishing: forgets everything with no native call (the scene may be gone), unlike <see cref="Reset"/>, which hides the preview.</summary>
    internal void Finish()
    {
        _buffer.Clear();
        _leftArmed = _rightDown = _lineStarted = _refusalNoted = _boxArmed = _refused = false;
        _adapter.Drop();
    }

    /// <summary>
    /// From the mission tick, while live and seated: acts on the captured frame once, and on the transfer to company
    /// <paramref name="transferTo"/> (0 to 7; -1 for none).
    /// </summary>
    internal void OnMissionTick(int transferTo = -1)
    {
        var hasFrame = _buffer.TryTake(out var frame);
        if (!hasFrame && transferTo < 0)
            return;

        var facts = _adapter.ReadFacts();
        _panelOpen = facts.OrderMenuOpen;
        var refusal = SeatCommandRule.Refusal(facts);
        if (refusal != SeatCommandRefusal.None)
        {
            Refuse(frame, refusal, hasFrame, transferTo >= 0);
            return;
        }

        _refusalNoted = false;
        _refused = false;
        if (transferTo >= 0)
            Transfer(transferTo);
        if (!hasFrame)
            return;

        if (frame.LeftPressed)
            _leftArmed = true;
        if (_leftArmed)
            Left(frame);

        Right(frame);
    }

    private void Refuse(in SeatPointerFrame frame, SeatCommandRefusal refusal, bool hasFrame, bool transferAsked)
    {
        _refused = true;
        _boxArmed = false;
        var edge = (hasFrame && frame.HasEdge) || transferAsked;
        if (_rightDown || _lineStarted)
        {
            _rightDown = false;
            _lineStarted = false;
            _adapter.LineCancel();
        }

        _leftArmed = false;
        _adapter.BoxHide();
        if (transferAsked)
            _say(SeatMessage.TransferUnavailable);
        if (!edge || _refusalNoted)
            return;

        _refusalNoted = true;
        var reason = SeatCommandRule.Reason(refusal);
        _outcomes.Skip(SeatChecks.CommandId, _key + ":" + reason, "mission=" + _key + " reason=" + reason);
    }

    private void Left(in SeatPointerFrame frame)
    {
        var drag = SeatClickRule.IsBoxDrag(frame.LeftPressPixelX, frame.LeftPressPixelY, frame.PixelX, frame.PixelY);
        if (frame.LeftReleased)
        {
            _leftArmed = false;
            _adapter.BoxHide();
            if (drag)
                BoxSelect(frame);
            else
                Click(frame);
            return;
        }

        if (!frame.LeftDown)
        {
            _leftArmed = false;
            _adapter.BoxHide();
        }
    }

    /// <summary>
    /// The screen tick's view of the left button: the press arms the rectangle, a move of 4 pixels shows it, and a release, a button that went up
    /// or a refusal hides it. A refused frame shows nothing (the mission tick hides it too).
    /// </summary>
    private void ShowBox(in SeatPointerFrame frame)
    {
        if (frame.LeftPressed)
        {
            _boxArmed = true;
            _refused = false;
            _boxX = frame.PixelX;
            _boxY = frame.PixelY;
        }

        if (!_boxArmed)
            return;
        if (_refused || frame.LeftReleased || !frame.LeftDown)
        {
            _boxArmed = false;
            _adapter.BoxHide();
            return;
        }

        if (SeatClickRule.IsBoxDrag(_boxX, _boxY, frame.PixelX, frame.PixelY))
            _adapter.BoxShow(SeatBox.Normalise(_boxX, _boxY, frame.PixelX, frame.PixelY));
        else
            _adapter.BoxHide();
    }

    private static SeatRect Box(in SeatPointerFrame frame) =>
        SeatBox.Normalise(frame.LeftPressPixelX, frame.LeftPressPixelY, frame.PixelX, frame.PixelY);

    private void BoxSelect(in SeatPointerFrame frame)
    {
        var found = _adapter.PickBox(Box(frame));
        var action = SeatBox.Decide(frame.Shift, found, _adapter.SelectedCount, _panelOpen);
        if (action == SeatSelectAction.None)
            return;

        _adapter.SelectBox(action);
        _outcomes.Pass(SeatChecks.CommandId, _key + ":select-box", "mission=" + _key + " command=select-box companies=" + found.ToString(CultureInfo.InvariantCulture));
    }

    private void Transfer(int formationIndex)
    {
        var plan = SeatTransferRule.Plan(_adapter.ReadTransfer(formationIndex));
        if (plan.Refusal != SeatTransferRefusal.None)
        {
            _say(plan.Refusal == SeatTransferRefusal.Deployment ? SeatMessage.TransferUnavailable : SeatMessage.TransferRefused);
            Skip(SeatTransferRule.Reason(plan.Refusal));
            return;
        }

        _adapter.Transfer(formationIndex, plan.Number);
        _outcomes.Pass(SeatChecks.CommandId, _key + ":transfer",
            "mission=" + _key + " command=transfer company=" + (formationIndex + 1).ToString(CultureInfo.InvariantCulture) + " soldiers=" + plan.Number.ToString(CultureInfo.InvariantCulture));
    }

    private void Click(in SeatPointerFrame frame)
    {
        var picked = _adapter.PickOwn(frame.PixelX, frame.PixelY);
        var action = SeatSelectRule.Decide(frame.Shift, picked.Found, picked.Selected, _adapter.SelectedCount, _panelOpen);
        if (action == SeatSelectAction.None)
            return;

        _adapter.Select(action);
        _outcomes.Pass(SeatChecks.CommandId, _key + ":select", "mission=" + _key + " command=select");
    }

    private void Right(in SeatPointerFrame frame)
    {
        if (frame.RightPressed)
        {
            _rightDown = true;
            _lineStarted = _adapter.LineBegin(frame.PressRangedX, frame.PressRangedY);
        }

        if (!_rightDown)
            return;

        var held = frame.Seconds - frame.PressSeconds;
        var drag = SeatClickRule.IsDrag(frame.PressPixelX, frame.PressPixelY, frame.PixelX, frame.PixelY, held);
        if (frame.RightReleased)
        {
            _rightDown = false;
            var line = _lineStarted && drag;
            _lineStarted = false;
            if (line)
                CommitLine(frame);
            else
                RightClick(frame);
            return;
        }

        if (!frame.RightDown)
        {
            _rightDown = false;
            _lineStarted = false;
            _adapter.LineCancel();
            return;
        }

        if (_lineStarted && drag)
            _adapter.LinePreview(frame.RangedX, frame.RangedY, frame.Ctrl);
    }

    private void CommitLine(in SeatPointerFrame frame)
    {
        if (_adapter.SelectedCount == 0)
        {
            _adapter.LineCancel();
            Skip("nothing-selected");
            return;
        }

        _adapter.LineCommit(frame.RangedX, frame.RangedY, frame.Ctrl);
        _outcomes.Pass(SeatChecks.CommandId, _key + ":line", "mission=" + _key + " command=line");
    }

    private void RightClick(in SeatPointerFrame frame)
    {
        _adapter.LineCancel();
        var anySelected = _adapter.SelectedCount > 0;
        var probe = _adapter.ProbeRight(frame.PressPixelX, frame.PressPixelY, frame.PressRangedX, frame.PressRangedY);
        var kind = SeatOrderRule.Decide(anySelected, probe.Enemy, probe.Orderable, probe.ValidGround);
        switch (kind)
        {
            case SeatOrderKind.Charge:
                _adapter.Charge();
                break;
            case SeatOrderKind.Orderable:
                _adapter.UseOrderable();
                break;
            case SeatOrderKind.Move:
                _adapter.MoveToProbed(frame.Ctrl);
                break;
            default:
                Skip(SeatOrderRule.Reason(anySelected));
                return;
        }

        var word = kind.ToString().ToLower(CultureInfo.InvariantCulture);
        _outcomes.Pass(SeatChecks.CommandId, _key + ":" + word, "mission=" + _key + " command=" + word);
    }

    private void Skip(string reason) =>
        _outcomes.Skip(SeatChecks.CommandId, _key + ":" + reason, "mission=" + _key + " reason=" + reason);
}
