namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>
/// Follows a mouse press across frames for the Company Cards layer and decides, once a frame, whether the strip claims the mouse. The engine asks
/// a layer for its hit test more than once a frame (the screen manager, then the click shield), so the answer is kept per frame key: a second ask
/// in the same frame returns the first answer and leaves the press state alone.
/// </summary>
internal sealed class CompanyCardPressTracker
{
    private bool _buttonWasDown;
    private bool _pressBeganOnStrip;
    private bool _hasFrame;
    private float _frameKey;
    private bool _claim;

    /// <summary>The claim for the frame named by <paramref name="frameKey"/>; the press state moves only on the first ask of a frame.</summary>
    internal bool Claims(float frameKey, bool overCard, bool buttonDown)
    {
        if (_hasFrame && frameKey == _frameKey)
            return _claim;

        if (buttonDown && !_buttonWasDown)
            _pressBeganOnStrip = overCard;
        var released = CompanyCardRules.FieldPressReleased(_buttonWasDown, buttonDown, _pressBeganOnStrip);
        if (!buttonDown)
            _pressBeganOnStrip = false;
        _buttonWasDown = buttonDown;

        _hasFrame = true;
        _frameKey = frameKey;
        _claim = CompanyCardRules.Claims(overCard, buttonDown, _pressBeganOnStrip, released);
        return _claim;
    }

    /// <summary>Forgets the press and the kept answer.</summary>
    internal void Reset()
    {
        _buttonWasDown = false;
        _pressBeganOnStrip = false;
        _hasFrame = false;
    }
}
