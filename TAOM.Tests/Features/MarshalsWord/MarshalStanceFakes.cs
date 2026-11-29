using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The field as a stance test sets it: where each player company stands, which enemy companies exist, and the orders given.</summary>
internal sealed class FakeStanceAdapter : IMarshalStanceAdapter
{
    internal readonly Dictionary<int, StanceCompanyRead> Companies = new();
    internal readonly List<(string Act, int Company, int Target, float X, float Y)> Given = new();
    internal readonly List<float> Heights = new();
    internal List<EnemyRead> Enemies { get; set; } = new();

    internal int EnemyReads;

    internal bool Accepts { get; set; } = true;

    public StanceCompanyRead? ReadCompany(int company) => Companies.TryGetValue(company, out var read) ? read : null;

    public IReadOnlyList<EnemyRead> ReadEnemies()
    {
        EnemyReads++;
        return Enemies;
    }

    public bool Charge(int company, int enemyKey)
    {
        Given.Add(("charge", company, enemyKey, 0f, 0f));
        return Accepts;
    }

    public bool MoveTo(int company, float x, float y, float z)
    {
        Given.Add(("move", company, -1, x, y));
        Heights.Add(z);
        return Accepts;
    }
}
