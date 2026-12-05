using TaleWorlds.Library;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One small thing of the panel that never changes once it is made: a mark with its tint and text, a die, or a stone of a score.</summary>
public sealed class BoardMarkVM : ViewModel
{
    internal BoardMarkVM(string text, string textColor, string sprite = "", string color = BoardPalette.None)
    {
        Text = text;
        TextColor = textColor;
        Sprite = sprite;
        Color = color;
    }

    [DataSourceProperty]
    public string Text { get; }

    [DataSourceProperty]
    public string TextColor { get; }

    [DataSourceProperty]
    public string Sprite { get; }

    [DataSourceProperty]
    public string Color { get; }

    [DataSourceProperty]
    public bool HasSprite => Sprite.Length > 0;

    [DataSourceProperty]
    public bool HasText => Text.Length > 0;

    internal static bool Same(BoardMarkVM a, BoardMarkVM b) => a.Text == b.Text && a.Color == b.Color && a.Sprite == b.Sprite && a.TextColor == b.TextColor;
}
