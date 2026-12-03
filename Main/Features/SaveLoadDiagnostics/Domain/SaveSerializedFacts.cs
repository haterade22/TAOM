namespace TAOM.Features.SaveLoadDiagnostics.Domain;

/// <summary>
/// What one <c>SaveContext.Save</c> call made (#1713). The byte counts come from the arrays the engine will write;
/// <paramref name="EngineSizes"/> is the engine's own record of them (metadata key SavePredictedSizes), so a log reader can compare the two.
/// </summary>
public sealed record SaveSerializedFacts(
    bool Ok,
    double SerializeMs,
    long HeaderBytes,
    long ObjectBytes,
    long ContainerBytes,
    long StringBytes,
    int Objects,
    int Containers,
    string EngineSizes,
    string Error,
    int NullBlocks = 0);
