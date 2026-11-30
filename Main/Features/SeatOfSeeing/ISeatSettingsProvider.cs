namespace TAOM.Features.SeatOfSeeing;

/// <summary>The MCM values behind the Seat of Seeing.</summary>
internal interface ISeatSettingsProvider
{
    /// <summary>The Seat key acts. Off, the key does nothing and a Seat that is up comes down.</summary>
    bool Enabled { get; }

    /// <summary>When a battle's deployment ends, the player's view goes into the Seat with no blend instead of back to the hero.</summary>
    bool BeginBattlesInSeat { get; }

    /// <summary>While seated, the cursor shows when the order panel is open.</summary>
    bool CursorWithPanel { get; }

    /// <summary>While seated, the order panel reopens after an order.</summary>
    bool KeepPanelOpen { get; }

    /// <summary>While seated, in a mission that allows it, the hero is handed to the AI and fights on inside his formation.</summary>
    bool HeroFightsOn { get; }

    /// <summary>After the hero falls, a key in the Seat takes the soldier at the pointer.</summary>
    bool TakeSoldierAfterFall { get; }

    /// <summary>With the hero's view in third person and the order panel open, the view lifts so the player can see over the ranks.</summary>
    bool RiseWithPanel { get; }

    /// <summary>While seated with the cursor shown, a pointer at the window's edge flies the view that way.</summary>
    bool EdgeScroll { get; }

    /// <summary>The factor on the speed of key and edge panning, from 0.25 to 4; always a real number in that range.</summary>
    float PanSpeed { get; }

    /// <summary>
    /// While seated the mouse commands the player's companies: left click selects, right click orders, a left drag box selects, and Ctrl and
    /// a number moves troops.
    /// </summary>
    bool CommandMouse { get; }

    /// <summary>
    /// While seated in a battle, a row of company cards along the bottom of the screen shows each of the player's companies, and the order
    /// panel hides its own side cards.
    /// </summary>
    bool CompanyCards { get; }

    /// <summary>While seated in a battle, three buttons at the top of the screen slow, pause and quicken time, as the time keys do.</summary>
    bool TimeButtons { get; }
}
