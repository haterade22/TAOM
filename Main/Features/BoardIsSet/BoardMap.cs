namespace TAOM.Features.BoardIsSet;

/// <summary>A field the board can be laid on: the scene, its name, and how far from the middle of the field the level ground may be searched.
/// A turned field has West on the other side, so the camera has the sun behind it and not behind the soldiers.</summary>
internal sealed record BoardMap(string Scene, string Name, float Reach, bool Turned = false);
