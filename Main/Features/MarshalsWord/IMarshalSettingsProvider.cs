namespace TAOM.Features.MarshalsWord;

/// <summary>The MCM values behind Marshal's Word (build-spec section 4).</summary>
internal interface IMarshalSettingsProvider
{
    /// <summary>Marshal's Word acts in a battle. Read when the session decides whether to go live.</summary>
    bool Enabled { get; }

    /// <summary>A click or drag on the ground moves the selected companies as one body (stage M2).</summary>
    bool KeepArray { get; }

    /// <summary>A company in a column, circle, square or skein keeps its size when a drag gives it a new line; the drag moves and turns it. One company alone is laid out too.</summary>
    bool KeepShape { get; }

    /// <summary>Companies ordered together walk at paces that bring them in at the same time (stage M2).</summary>
    bool ArriveTogether { get; }

    /// <summary>The selected companies and the companies they mark wear an outline while the order panel is open (stage M4).</summary>
    bool Outlines { get; }

    /// <summary>The enemy company under the cursor wears an ember outline while a company of the player's is selected.</summary>
    bool HoverOutline { get; }

    /// <summary>A Square order on a player company builds the plain engine square, which keeps a chosen side (stage M5).</summary>
    bool HollowSquare { get; }

    /// <summary>A company with one rider among its foot soldiers keeps the foot soldiers' spacing limits. Read at patch time, so a change needs a restart (stage M5).</summary>
    bool SpacingRepair { get; }

    /// <summary>A company of throwers on an Advance stops short of the enemy and throws before it goes in (stage M5, 9.4).</summary>
    bool ThrowersFirst { get; }

    /// <summary>While the order panel is open, arrows on the ground show the road of each selected company (docs/features/order-arrows.md).</summary>
    bool OrderArrows { get; }

    /// <summary>Hold the Ride to Ruin or the Keep Watch key while giving a Move or a line, and the company fights on its way or on its ground (docs/features/marshal-stances.md).</summary>
    bool Stances { get; }

    /// <summary>Metres from its point at which a guarding company charges an enemy company; always a finite value from 15 to 100.</summary>
    float GuardRadius { get; }

    /// <summary>While the order panel is open, a dashed gold arc shows how far each selected ranged company can shoot (docs/features/range-arc.md).</summary>
    bool RangeArcs { get; }
}
