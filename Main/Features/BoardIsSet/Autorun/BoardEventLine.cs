using System.Linq;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Autorun;

/// <summary>One line of a watched run's event file for something the field shows: what a cutter of a film or a reader of a fault looks for. Null for what needs none.</summary>
internal static class BoardEventLine
{
    public static string? Of(BoardMatch match, BoardEvent shown)
    {
        string Squad(int id) => match.Find(id) is { } p ? $"{p.Side}#{id} {p.Stats.Name}" : $"#{id}";
        return shown switch
        {
            TurnBegan t => $"TURN round={t.Round} side={t.Side}",
            CallSpent c => $"CALL {c.Call} by {Squad(c.PieceId)}",
            SquadMoved m => $"WALK {Squad(m.PieceId)} hexes={m.Path.Count - 1}",
            StrikeRolled s => $"STRIKE {(s.Missile ? "volley" : "melee")} {s.Kind}{(s.Charged ? " charge" : "")}{(s.Flank ? " from-behind" : "")} {Squad(s.AttackerId)} -> {Squad(s.TargetId)} "
                + $"dice=[{string.Join(" ", s.Dice.Select(d => d.Roll))}]{(s.Dice.Any(d => d.Outcome == BlowOutcome.Critical) ? " CRITICAL" : "")} hits={s.Hits} damage={s.Damage} fallen={s.FiguresBefore - s.FiguresAfter}",
            SquadPushed p => $"PUSHED {Squad(p.PieceId)}",
            SquadPinned p => $"PINNED {Squad(p.PieceId)}",
            SquadStaggered s => $"THROWN-DOWN {Squad(s.PieceId)}",
            SquadFell f => $"DESTROYED {Squad(f.PieceId)}",
            SquadBroke b => $"FLED {Squad(b.PieceId)}",
            StonesScored s => $"STONES west={s.WestHeld} east={s.EastHeld} points={s.WestPoints}:{s.EastPoints}",
            MatchEnded e => $"END winner={e.Result.Winner?.ToString() ?? "nobody"} reason={e.Result.Reason}",
            _ => null,
        };
    }
}
