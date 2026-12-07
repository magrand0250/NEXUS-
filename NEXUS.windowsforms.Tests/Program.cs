using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using NEXUS.windowsforms.Persistence;

var failures = 0;
Run("blank explorer name uses the default", () => Equal("Explorador", ExplorerName.Normalize("  ")));
Run("explorer name is trimmed", () => Equal("Nova", ExplorerName.Normalize("  Nova  ")));
Run("80-character explorer name is accepted", () => Equal(80, ExplorerName.Normalize(new string('N', 80)).Length));
Run("81-character explorer name is rejected", () => Throws<ArgumentException>(() => ExplorerName.Normalize(new string('N', 81))));
Run("monster special attack state survives snapshot JSON round-trip", () =>
{
    var expected = new MonsterSnapshot
    {
        Name = "Acechador", WalkPhase = 1.25F, LaserCooldown = 2.5F, LaserCharge = 0.4F,
        LaserFlash = 0.18F, LaserOriginX = 220F, LaserOriginY = 180F,
        LaserTargetX = 310F, LaserTargetY = 240F
    };
    var json = JsonSerializer.Serialize(new GameSaveSnapshot { Monsters = [expected] }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var restored = JsonSerializer.Deserialize<GameSaveSnapshot>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new InvalidOperationException("Snapshot JSON could not be restored.");
    var actual = restored.Monsters.Single();
    Equal(expected.WalkPhase, actual.WalkPhase);
    Equal(expected.LaserCooldown, actual.LaserCooldown);
    Equal(expected.LaserCharge, actual.LaserCharge);
    Equal(expected.LaserFlash, actual.LaserFlash);
    Equal(expected.LaserOriginX, actual.LaserOriginX);
    Equal(expected.LaserOriginY, actual.LaserOriginY);
    Equal(expected.LaserTargetX, actual.LaserTargetX);
    Equal(expected.LaserTargetY, actual.LaserTargetY);
});
await RunAsync("oversized account name is rejected before SQL connection", async () =>
{
    var repository = new SqlServerSaveGameRepository("invalid connection string");
    await ThrowsAsync<ArgumentException>(() => repository.GetAccountProgressAsync(new string('N', 81)));
});
await RunAsync("invalid snapshot is rejected before SQL connection", async () =>
{
    var repository = new SqlServerSaveGameRepository("invalid connection string");
    await ThrowsAsync<ArgumentException>(() => repository.SaveAsync(new GameSaveSnapshot { Name = new string('N', 81) }));
});
await RunAsync("SQL connection failures are returned, not reported as successful saves", async () =>
{
    var repository = new SqlServerSaveGameRepository("Server=127.0.0.1,1;Database=NEXUS;Integrated Security=True;Encrypt=False;Connect Timeout=1");
    await ThrowsAsync<SqlException>(() => repository.SaveAsync(new GameSaveSnapshot()));
});

if (Environment.GetEnvironmentVariable("NEXUS_ENABLE_SQL_INTEGRATION") == "1")
    await RunAsync("SQL save/load/delete integration", RunSqlIntegrationAsync);
else
    Console.WriteLine("SKIP SQL save/load/delete integration: set NEXUS_ENABLE_SQL_INTEGRATION=1 and NEXUS_SQLSERVER to an initialized SQL Server.");

Console.WriteLine(failures == 0 ? "All configured checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

void Run(string name, Action test)
{
    try { test(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures++; Console.WriteLine($"FAIL {name}: {ex.GetBaseException().Message}"); }
}

async Task RunAsync(string name, Func<Task> test)
{
    try { await test(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures++; Console.WriteLine($"FAIL {name}: {ex.GetBaseException().Message}"); }
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected '{expected}', received '{actual}'.");
}

static void Throws<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

static async Task ThrowsAsync<TException>(Func<Task> action) where TException : Exception
{
    try { await action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

static async Task RunSqlIntegrationAsync()
{
    var connectionString = Environment.GetEnvironmentVariable("NEXUS_SQLSERVER");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("NEXUS_SQLSERVER is required for the SQL integration check.");

    var name = "NEXUS-QA-" + Guid.NewGuid().ToString("N")[..12];
    var repository = new SqlServerSaveGameRepository(connectionString);
    await using var cleanupConnection = new SqlConnection(connectionString);
    await cleanupConnection.OpenAsync();
    var snapshot = new GameSaveSnapshot
    {
        Name = name,
        Health = 73,
        Energy = 41,
        Coins = 19,
        Kills = 2,
        PlayerX = 287.5F,
        PlayerY = 319.25F,
        LocationName = "Bosque de Cristal",
        HasWeapon = true,
        WeaponName = "Pistolas IRIS",
        Monsters = [new MonsterSnapshot { Name = "Test Drone", X = 10, Y = 20, Health = 35, Alive = true }],
        Drops = [new DropSnapshot { X = 30, Y = 40, Kind = "Coin", Amount = 5, Name = "Test Coin", CreatedAtUtc = DateTime.UtcNow }]
    };

    try
    {
        await repository.SaveAsync(snapshot);
        var loaded = await repository.LoadAsync(snapshot.SaveGameId) ?? throw new InvalidOperationException("Saved snapshot was not found.");
        Equal(snapshot.Health, loaded.Health);
        Equal(snapshot.Energy, loaded.Energy);
        Equal(snapshot.Coins, loaded.Coins);
        Equal(snapshot.PlayerX, loaded.PlayerX);
        Equal(snapshot.LocationName, loaded.LocationName);
        Equal(snapshot.Monsters.Single().Name, loaded.Monsters.Single().Name);
        Equal(snapshot.Drops.Single().Amount, loaded.Drops.Single().Amount);
        await repository.DeleteAsync(snapshot.SaveGameId);
        if (await repository.LoadAsync(snapshot.SaveGameId) is not null)
            throw new InvalidOperationException("Deleted save was still returned by LoadAsync.");
        Console.WriteLine("PASS SQL save/load/delete integration (temporary rows cleaned up)");
    }
    finally
    {
        try { await repository.DeleteAsync(snapshot.SaveGameId); } catch { }
        await using var command = new SqlCommand("DELETE dbo.ExplorerAccount WHERE ExplorerName=@name;", cleanupConnection);
        command.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name;
        await command.ExecuteNonQueryAsync();
    }
}
