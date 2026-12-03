using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The cache keys engine objects by reference: a key type whose own Equals says two keys are one must not merge
// them, which is the trap ReferenceIdentity exists for.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleCacheTests
{
    private sealed class Key
    {
        public Key(string name) => Name = name;

        public string Name { get; }

        public override bool Equals(object? obj) => obj is Key other && other.Name == Name;

        public override int GetHashCode() => Name.GetHashCode();
    }

    private int _resolves;

    private TroopRoleCache<Key> NewCache() =>
        new TroopRoleCache<Key>(key =>
        {
            _resolves++;
            return new TroopRoleProfile(true, TroopRoleWeight.Medium, TroopRoleFunction.Line, TroopTraits.None);
        });

    [TestMethod]
    public void Cache_KeysByReference()
    {
        var cache = NewCache();
        var first = new Key("same");
        var second = new Key("same");

        var a = cache.Get(first);
        var b = cache.Get(second);

        Assert.AreNotSame(a, b, "two keys that compare equal are still two keys");
        Assert.AreEqual(2, _resolves);
        Assert.AreSame(a, cache.Get(first));
        Assert.AreSame(b, cache.Get(second));
        Assert.AreEqual(2, _resolves, "a second read of a key resolves nothing");
    }

    [TestMethod]
    public void Get_NullKey_ReturnsNoneAndResolvesNothing()
    {
        var cache = NewCache();

        Assert.AreSame(TroopRoleProfile.None, cache.Get(null));
        Assert.AreEqual(0, _resolves);
    }

    [TestMethod]
    public void Invalidate_ForgetsOneKeyOnly()
    {
        var cache = NewCache();
        var kept = new Key("kept");
        var dropped = new Key("dropped");
        var keptBefore = cache.Get(kept);
        var droppedBefore = cache.Get(dropped);

        cache.Invalidate(dropped);

        Assert.AreSame(keptBefore, cache.Get(kept));
        Assert.AreNotSame(droppedBefore, cache.Get(dropped));
        Assert.AreEqual(3, _resolves);
    }

    [TestMethod]
    public void Invalidate_NullOrUnknownKey_ChangesNothing()
    {
        var cache = NewCache();
        var key = new Key("k");
        var before = cache.Get(key);

        cache.Invalidate(null);
        cache.Invalidate(new Key("k"));

        Assert.AreSame(before, cache.Get(key));
        Assert.AreEqual(1, _resolves);
    }

    [TestMethod]
    public void Clear_ForgetsEveryKey()
    {
        var cache = NewCache();
        var key = new Key("k");
        var before = cache.Get(key);

        cache.Clear();
        var after = cache.Get(key);

        Assert.AreNotSame(before, after);
        Assert.AreEqual(2, _resolves);
    }

    private static TroopRoleProfile Profile(TroopRoleFunction function) =>
        new TroopRoleProfile(true, TroopRoleWeight.Medium, function, TroopTraits.None);

    [TestMethod]
    public void Get_InvalidatedWhileResolving_DoesNotStoreTheStaleProfile()
    {
        var stale = Profile(TroopRoleFunction.Captain);
        var fresh = Profile(TroopRoleFunction.Commander);
        var resolves = 0;
        TroopRoleCache<Key>? cache = null;
        // The first resolve is overtaken by an invalidate, as a read on another thread is by NameGeneral.
        cache = new TroopRoleCache<Key>(k =>
        {
            resolves++;
            if (resolves != 1)
                return fresh;
            cache!.Invalidate(k);
            return stale;
        });
        var key = new Key("general");

        cache.Get(key);

        Assert.AreSame(fresh, cache.Get(key), "the stale profile was not kept");
        Assert.AreEqual(2, resolves);
        Assert.AreSame(fresh, cache.Get(key));
        Assert.AreEqual(2, resolves, "the fresh one is kept");
    }

    [TestMethod]
    public void Get_ClearedWhileResolving_DoesNotStoreThePreviousMissionsProfile()
    {
        var stale = Profile(TroopRoleFunction.Captain);
        var fresh = Profile(TroopRoleFunction.Shieldbearer);
        var resolves = 0;
        TroopRoleCache<Key>? cache = null;
        cache = new TroopRoleCache<Key>(k =>
        {
            resolves++;
            if (resolves != 1)
                return fresh;
            cache!.Clear();
            return stale;
        });
        var key = new Key("k");

        cache.Get(key);

        Assert.AreSame(fresh, cache.Get(key));
    }

    [TestMethod]
    public void Get_InvalidatedBeforeItResolves_StoresTheResult()
    {
        var cache = NewCache();
        var key = new Key("k");

        cache.Invalidate(key);
        var first = cache.Get(key);

        Assert.AreSame(first, cache.Get(key));
        Assert.AreEqual(1, _resolves);
    }
}
