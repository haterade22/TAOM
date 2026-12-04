using TaleWorlds.InputSystem;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>The keys of the board's orders. The field reads them and the buttons print them from here, so a button never names a key that does something else.</summary>
internal static class BoardKeys
{
    internal const InputKey Next = InputKey.Tab;
    internal const InputKey Guard = InputKey.G;
    internal const InputKey Call = InputKey.C;
    internal const InputKey Faster = InputKey.Space;
    internal const InputKey EndTurn = InputKey.Enter;

    // The static test is cheap; the view's own context test allocates a click key array on each call (InputContext.cs:310-312) and is the
    // one that goes quiet behind a menu. Both must agree, so the context is asked only on a real press.
    internal static bool Pressed(InputKey key, IInputContext input) => TaleWorlds.InputSystem.Input.IsKeyPressed(key) && input.IsKeyPressed(key);

    internal static bool Down(InputKey key, IInputContext input) => TaleWorlds.InputSystem.Input.IsKeyDown(key) && input.IsKeyDown(key);
}
