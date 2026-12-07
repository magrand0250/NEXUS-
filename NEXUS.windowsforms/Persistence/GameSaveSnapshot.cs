namespace NEXUS.windowsforms.Persistence;

/// <summary>Portable snapshot of all player-visible state needed to continue a run.</summary>
internal sealed class GameSaveSnapshot
{
    public Guid SaveGameId { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Partida";
    public int Health { get; set; } = 100;
    public int Energy { get; set; } = 100;
    public int Experience { get; set; }
    public int ProfileGold { get; set; }
    public int ProfileKills { get; set; }
    public int Coins { get; set; }
    public int Kills { get; set; }
    public int Stars { get; set; }
    public bool HasWeapon { get; set; }
    public string WeaponName { get; set; } = "Sin arma";
    public bool HasKey { get; set; }
    public bool BaseOpen { get; set; }
    public bool MissionRewardClaimed { get; set; }
    public float PlayerX { get; set; }
    public float PlayerY { get; set; }
    public string LocationName { get; set; } = "Bosque de Cristal";
    public float DistanceSinceEnergy { get; set; }
    public double ElapsedSeconds { get; set; }
    public List<MonsterSnapshot> Monsters { get; set; } = [];
    public List<DropSnapshot> Drops { get; set; } = [];
}

internal sealed class MonsterSnapshot
{
    public string Name { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public bool IsLarge { get; set; }
    public int Health { get; set; }
    public bool Alive { get; set; }
    public float AttackTimer { get; set; }
    public float WalkPhase { get; set; }
    public float LaserCooldown { get; set; }
    public float LaserCharge { get; set; }
    public float LaserFlash { get; set; }
    public float LaserOriginX { get; set; }
    public float LaserOriginY { get; set; }
    public float LaserTargetX { get; set; }
    public float LaserTargetY { get; set; }
}

internal sealed class DropSnapshot
{
    public float X { get; set; }
    public float Y { get; set; }
    public string Kind { get; set; } = "Coin";
    public string Name { get; set; } = "";
    public int Amount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

internal sealed record SaveGameListItem(Guid SaveGameId, string Name, DateTime UpdatedAt, int Health, int Energy, int Coins, int Kills);
internal sealed record ExplorerAccountProgress(string ExplorerName, int Gold, int Stars, int Experience, int TotalKills)
{
    public static ExplorerAccountProgress Empty(string name) => new(name, 0, 0, 0, 0);
}
