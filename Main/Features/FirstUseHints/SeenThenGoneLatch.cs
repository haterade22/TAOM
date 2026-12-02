namespace TAOM.Features.FirstUseHints;

/// <summary>True on the first update where a page is gone after an update saw it open (#882).</summary>
public sealed class SeenThenGoneLatch
{
    private bool _seen;

    public bool Update(bool isOpen)
    {
        if (isOpen)
        {
            _seen = true;
            return false;
        }

        return _seen;
    }

    public void Reset() => _seen = false;
}
