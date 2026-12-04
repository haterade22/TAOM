using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>One row of the guide to a hex: the groups that the ground treats alike, and what it does to them.</summary>
internal sealed record GroundNote(IReadOnlyList<GroundGroup> Groups, GroundEffect Effect);
