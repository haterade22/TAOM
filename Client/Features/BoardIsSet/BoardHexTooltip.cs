using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The popup over a hex. When the pointer rests on one hex for a moment, the engine's own tooltip shows the ground there, which groups gain or lose on it (green or red), and what it does for the
/// chosen squad and for the squad that stands on it. The popup is built once for each hex, chosen squad and squad under the pointer, never in every frame.
/// </summary>
internal sealed class BoardHexTooltip
{
    private const float RestSeconds = 0.35f;

    private static readonly Color Gain = new(0.55f, 0.85f, 0.45f);
    private static readonly Color Loss = new(0.95f, 0.5f, 0.42f);

    private Hex? _hex;
    private float _rested;
    private (Hex Hex, Piece? Chosen, PieceStats? ChosenStats, Piece? Under, PieceStats? UnderStats)? _shown;

    /// <returns>True in the frame it opens a popup.</returns>
    public bool Tick(float dt, BoardMatch match, BoardSelection selection, bool cameraNear)
    {
        var hovered = Shown(match, selection.Hovered, cameraNear);
        if (hovered != _hex)
        {
            _hex = hovered;
            _rested = 0f;
        }
        else if (dt > 0f && FiniteFloatValidator.IsFinite(dt))
        {
            _rested += dt;
        }

        if (_hex is not { } hex || !(_rested >= RestSeconds))
        {
            Hide();
            return false;
        }

        var shown = (hex, selection.Squad, selection.Squad?.Stats, selection.Under, selection.Under?.Stats);
        if (_shown == shown)
            return false;

        _shown = shown;
        InformationManager.ShowTooltip(typeof(List<TooltipProperty>), Rows(match.Grid.KindAt(hex), selection.Squad, selection.Under));
        return true;
    }

    /// <summary>Takes the popup away, only when this class put it there.</summary>
    public void Hide()
    {
        if (_shown == null)
            return;

        _shown = null;
        InformationManager.HideTooltip();
    }

    /// <summary>The hex whose popup may show: none while the strike camera shows a blow, and none once the match is over and its dialog stands over the field.</summary>
    internal static Hex? Shown(BoardMatch match, Hex? hovered, bool cameraNear) => match.IsOver || cameraNear ? null : hovered;

    /// <summary>
    /// The engine gives a wrapped row the width of the other rows. Without group or squad rows that is the width of the title, one word, so the rule stays on one line.
    /// </summary>
    internal static bool RuleWraps(HexKind kind, Piece? chosen, Piece? under) => GroundBook.Guide(kind).Count > 0 || Squads(kind, chosen, under).Count > 0;

    private static List<Piece> Squads(HexKind kind, Piece? chosen, Piece? under) =>
        kind is HexKind.Open or HexKind.Blocked ? new List<Piece>() : new[] { chosen, under }.OfType<Piece>().Distinct().ToList();

    private static List<TooltipProperty> Rows(HexKind kind, Piece? chosen, Piece? under)
    {
        var rows = new List<TooltipProperty>
        {
            new("", BoardGroundText.Name(kind), 0, onlyShowWhenExtended: false, TooltipProperty.TooltipPropertyFlags.Title),
            new("", BoardGroundText.Rule(kind), 0, onlyShowWhenExtended: false,
                RuleWraps(kind, chosen, under) ? TooltipProperty.TooltipPropertyFlags.MultiLine : TooltipProperty.TooltipPropertyFlags.None),
        };

        var notes = GroundBook.Guide(kind);
        if (notes.Count > 0)
            rows.Add(new TooltipProperty("", "", -1));
        foreach (var note in notes)
            rows.Add(Row(BoardGroundText.Groups(note.Groups), BoardGroundText.For(note.Effect), note.Effect == GroundEffect.None ? Gain : Tone(note.Effect, note.Effect.MeleeAttack + note.Effect.MissileAttack)));
        if (notes.Count > 0)
        {
            var (label, rule) = BoardGroundText.Home();
            rows.Add(Row(label, rule, null));
        }

        var squads = Squads(kind, chosen, under);
        if (squads.Count > 0)
            rows.Add(new TooltipProperty("", "", -1));
        foreach (var piece in squads)
        {
            var effect = piece.Stats.On(kind);
            rows.Add(Row(piece.Stats.Name, BoardGroundText.For(piece.Stats, effect), Tone(effect, effect.MeleeAttack + (piece.Stats.Missile != null ? effect.MissileAttack : 0))));
        }

        return rows;
    }

    /// <summary>
    /// Green for a net gain, red for a net loss or a slower step with nothing for it, no colour for an even trade. A group row with no effect is green: it fares better there than the rest.
    /// </summary>
    private static Color? Tone(GroundEffect effect, int attack)
    {
        var worth = attack + effect.MeleeDefence + effect.MissileDefence;
        if (worth > 0)
            return Gain;
        return worth < 0 || effect.Steps > 1 ? Loss : null;
    }

    private static TooltipProperty Row(string definition, string value, Color? tone) =>
        tone is { } colour ? new TooltipProperty(definition, value, 0, colour) : new TooltipProperty(definition, value, 0);
}
