using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.GarrisonStrength;

public sealed class GarrisonWeightTable
{
    private readonly Dictionary<string, Dictionary<string, float>> _realms = new(StringComparer.Ordinal);
    private string? _lastRealmId;
    private Dictionary<string, float>? _lastRealm;

    public bool TryWeight(string realmId, string fortId, out float weight)
    {
        weight = 1f;
        if (!ReferenceEquals(realmId, _lastRealmId))
        {
            if (!_realms.TryGetValue(realmId, out var realm))
                return false;
            _lastRealmId = realmId;
            _lastRealm = realm;
        }

        if (_lastRealm!.TryGetValue(fortId, out var stored))
            weight = stored;
        return true;
    }

    public void Store(string realmId, Dictionary<string, float> rawWeights)
    {
        float mean = rawWeights.Count > 0 ? rawWeights.Values.Average() : 1f;
        _realms[realmId] = rawWeights.ToDictionary(p => p.Key, p => p.Value / mean, StringComparer.Ordinal);
        _lastRealmId = null;
    }

    public void Clear()
    {
        _realms.Clear();
        _lastRealmId = null;
    }
}
