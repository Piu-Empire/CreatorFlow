using CreatorFlow.Api.Repositories.Demo;
using CreatorFlow.Api.Services.Auth;
using CreatorFlow.Api.Services.Demo;
using CreatorFlow.Demo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace CreatorFlow.Api.Tests.Demo;

[TestClass]
public sealed class DevSeedTests
{
#if DEBUG
    [TestMethod]
    [DataRow(true, true, false, "READY")]
    [DataRow(true, false, false, "LEGACY")]
    [DataRow(false, true, true, "SEED")]
    [DataRow(false, true, false, "UNSAFE")]
    [DataRow(false, false, true, "UNSAFE")]
    public void ExistingSchemaRequiresRecognizedSeedOrCleanCatalog(bool seeded, bool platforms, bool clean, string expected)
    {
        Assert.AreEqual(expected, LocalDevSetupCommand.Decide(seeded, platforms, clean));
    }

    [TestMethod]
    [DataRow("CREATE", "CONFIRM CREATE", true)]
    [DataRow("SCHEMA", "CONFIRM SCHEMA", true)]
    [DataRow("SEED", "CONFIRM SEED", true)]
    [DataRow("CREATE", "CONFIRM SEED", false)]
    [DataRow("SEED", "", false)]
    [DataRow("SCHEMA", null, false)]
    [DataRow("READY", "CONFIRM READY", false)]
    [DataRow("UNSAFE", "CONFIRM UNSAFE", false)]
    public void ConfirmationOnlyAppliesToTheDisplayedOperation(string state, string? reply, bool expected)
    {
        Assert.AreEqual(expected, LocalDevSetupCommand.Confirmed(state, reply));
    }

    [TestMethod]
    [DataRow("Development", "127.0.0.1", 5432, "creatorflow_dev", "public", true)]
    [DataRow("Production", "127.0.0.1", 5432, "creatorflow_dev", "public", false)]
    [DataRow("Development", "db.example.test", 5432, "creatorflow_dev", "public", false)]
    [DataRow("Development", "127.0.0.1", 5433, "creatorflow_dev", "public", false)]
    [DataRow("Development", "127.0.0.1", 5432, "creatorflow", "public", false)]
    [DataRow("Development", "127.0.0.1", 5432, "creatorflow_dev", "other", false)]
    public void QuickLoginRequiresDedicatedLocalTarget(string environment, string host, int port, string name, string schema, bool expected)
    {
        var database = new NpgsqlConnectionStringBuilder { Host = host, Port = port, Database = name, SearchPath = schema };
        Assert.AreEqual(expected, LocalDevHost.Allowed(environment, database));
    }
#endif
    [TestMethod]
    [DataRow("Development", "localhost", "creatorflow_dev", true)]
    [DataRow("Development", "127.0.0.1", "creatorflow_dev", true)]
    [DataRow("Development", "::1", "creatorflow_dev", true)]
    [DataRow("Production", "localhost", "creatorflow_dev", false)]
    [DataRow("Development", "localhost", "creatorflow", false)]
    [DataRow("Development", "db.example.test", "creatorflow_dev", false)]
    [DataRow("Development", "localhost,db.example.test", "creatorflow_dev", false)]
    public void TargetRequiresLocalDevelopmentDatabase(string environment, string host, string database, bool allowed)
    {
        var target = new NpgsqlConnectionStringBuilder { Host = host, Database = database };
        Assert.AreEqual(allowed, DevSeedCommand.IsLocalTarget(environment, target));
    }

    [TestMethod]
    public async Task BadPasswordDoesNotWrite()
    {
        var repo = new MemorySeed();
        await Assert.ThrowsExactlyAsync<DevSeedException>(() =>
            new DevSeedService(repo).SeedAsync(() => string.Empty, DateTime.UtcNow.Date));
        Assert.AreEqual(0, repo.Writes);
    }

    [TestMethod]
    public async Task FreshSeedHashesEachAccountAndRepeatDoesNotRequestOrChangePassword()
    {
        var repo = new MemorySeed();
        var service = new DevSeedService(repo);
        var today = DateTime.UtcNow.Date;
        string password = Guid.NewGuid().ToString("N") + "aA1!";
        Assert.IsTrue(await service.SeedAsync(() => password, today));
        Assert.AreEqual(3, repo.Hashes.Values.Distinct().Count());
        foreach (var member in DemoProject.Members)
        {
            Assert.IsTrue(AuthRules.VerifyPassword(password, repo.Hashes[member.Key]));
            Assert.IsFalse(AuthRules.VerifyPassword(password + "x", repo.Hashes[member.Key]));
        }
        Assert.IsFalse(await service.SeedAsync(() => throw new InvalidOperationException(), today.AddDays(1)));
        Assert.AreEqual(1, repo.Writes);
    }

    [TestMethod]
    public void DemoProjectHasValidMembersStagesAndAuthors()
    {
        var members = DemoProject.Members.ToDictionary(m => m.Key);
        Assert.AreEqual("Owner", members[DemoProject.Owner].Role);
        Assert.AreEqual("Manager", members[DemoProject.Manager].Role);
        Assert.AreEqual("Creator", members[DemoProject.Creator].Role);
        Assert.AreEqual(3, members.Values.Select(m => m.Email).Distinct().Count());
        var ideas = DemoProject.Ideas().ToList();
        Assert.AreEqual(25, ideas.Count);
        Assert.IsTrue(ideas.All(i => members.ContainsKey(i.Author)));
        string[] stages = ["Idea", "Script", "Production", "Editing", "Review", "Ready", "Published"];
        var items = DemoProject.Contents(new DateTime(2026, 12, 31)).ToList();
        Assert.AreEqual(35, items.Count);
        Assert.AreEqual(35, items.Select(i => i.Key).Distinct().Count());
        CollectionAssert.AreEquivalent(stages, items.Select(i => i.Status).Distinct().ToArray());
        foreach (var item in items)
        {
            CollectionAssert.AreEqual(stages[..item.History.Length], item.History);
            CollectionAssert.Contains(DemoProject.Platforms, item.Platform);
        }
    }

    private sealed class MemorySeed : IDevSeedRepository
    {
        public int Writes { get; private set; }
        public IReadOnlyDictionary<int, string> Hashes { get; private set; } = new Dictionary<int, string>();
        public Task<bool> AlreadySeededAsync() => Task.FromResult(Writes > 0);
        public Task<bool> InsertAsync(IReadOnlyDictionary<int, string> hashes, DateTime today)
        {
            Writes++;
            Hashes = hashes;
            return Task.FromResult(true);
        }
    }
}
