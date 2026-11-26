namespace NEXUS.windowsforms.Persistence;

using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

internal sealed class SqlServerSaveGameRepository
{
    private readonly string connectionString;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public SqlServerSaveGameRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) throw new ArgumentException("Falta la cadena de conexión.", nameof(connectionString));
        this.connectionString = connectionString;
    }

    public async Task<IReadOnlyList<SaveGameListItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT SaveGameId, Name, UpdatedAt, Health, Energy, Coins, Kills FROM dbo.SaveGame ORDER BY UpdatedAt DESC;";
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<SaveGameListItem>();
        while (await reader.ReadAsync(cancellationToken))
            results.Add(new SaveGameListItem(reader.GetGuid(0), reader.GetString(1), reader.GetDateTime(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
        return results;
    }

    public async Task<GameSaveSnapshot?> LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT GameStateJson FROM dbo.SaveGame WHERE SaveGameId=@id;";
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        var json = await command.ExecuteScalarAsync(cancellationToken) as string;
        if (json is null) return null;
        var snapshot = JsonSerializer.Deserialize<GameSaveSnapshot>(json, JsonOptions);
        if (snapshot is null) return null;
        var account = await GetAccountProgressAsync(snapshot.Name, cancellationToken);
        snapshot.ProfileGold = Math.Max(snapshot.ProfileGold, account.Gold);
        snapshot.Stars = Math.Max(snapshot.Stars, account.Stars);
        snapshot.Experience = Math.Max(snapshot.Experience, account.Experience);
        snapshot.ProfileKills = Math.Max(snapshot.ProfileKills, account.TotalKills);
        return snapshot;
    }

    public async Task<string?> GetLatestExplorerNameAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT TOP (1) Name FROM dbo.SaveGame ORDER BY UpdatedAt DESC;";
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    public async Task<ExplorerAccountProgress> GetAccountProgressAsync(string explorerName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(explorerName)) throw new ArgumentException("El nombre del explorador es obligatorio.", nameof(explorerName));
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsureAccountTableAsync(connection, cancellationToken);
        var name = explorerName.Trim();
        var progress = await ReadAccountProgressAsync(connection, name, cancellationToken);
        if (progress is not null) return progress;

        // Import the latest saved snapshot when upgrading an existing database without account data.
        const string legacySql = "SELECT TOP (1) GameStateJson,Coins,Kills FROM dbo.SaveGame WHERE Name=@name ORDER BY UpdatedAt DESC;";
        string? legacyJson = null;
        var legacyCoins = 0;
        var legacyKills = 0;
        await using (var legacyCommand = new SqlCommand(legacySql, connection))
        {
            legacyCommand.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name;
            await using var reader = await legacyCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                legacyJson = reader.GetString(0);
                legacyCoins = reader.GetInt32(1);
                legacyKills = reader.GetInt32(2);
            }
        }

        var legacy = legacyJson is null ? null : JsonSerializer.Deserialize<GameSaveSnapshot>(legacyJson, JsonOptions);
        var imported = new ExplorerAccountProgress(name,
            Math.Max(legacy?.ProfileGold ?? 0, legacyCoins),
            legacy?.Stars ?? 0,
            legacy?.Experience ?? 0,
            Math.Max(legacy?.ProfileKills ?? 0, legacyKills));
        const string insertSql = "IF NOT EXISTS (SELECT 1 FROM dbo.ExplorerAccount WITH (UPDLOCK,HOLDLOCK) WHERE ExplorerName=@name) INSERT dbo.ExplorerAccount(ExplorerName,Gold,Stars,Experience,TotalKills) VALUES(@name,@gold,@stars,@xp,@kills);";
        await using (var insert = new SqlCommand(insertSql, connection))
        {
            insert.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name;
            insert.Parameters.Add("@gold", SqlDbType.Int).Value = imported.Gold;
            insert.Parameters.Add("@stars", SqlDbType.Int).Value = imported.Stars;
            insert.Parameters.Add("@xp", SqlDbType.Int).Value = imported.Experience;
            insert.Parameters.Add("@kills", SqlDbType.Int).Value = imported.TotalKills;
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        return await ReadAccountProgressAsync(connection, name, cancellationToken) ?? imported;
    }

    private static async Task EnsureAccountTableAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        const string sql = """
            IF OBJECT_ID(N'dbo.ExplorerAccount', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.ExplorerAccount (
                    ExplorerName nvarchar(80) NOT NULL CONSTRAINT PK_ExplorerAccount PRIMARY KEY,
                    Gold int NOT NULL CONSTRAINT DF_ExplorerAccount_Gold DEFAULT (0),
                    Stars int NOT NULL CONSTRAINT DF_ExplorerAccount_Stars DEFAULT (0),
                    Experience int NOT NULL CONSTRAINT DF_ExplorerAccount_Experience DEFAULT (0),
                    TotalKills int NOT NULL CONSTRAINT DF_ExplorerAccount_TotalKills DEFAULT (0),
                    UpdatedAt datetime2(0) NOT NULL CONSTRAINT DF_ExplorerAccount_Updated DEFAULT SYSUTCDATETIME(),
                    CONSTRAINT CK_ExplorerAccount_Progress CHECK (Gold >= 0 AND Stars >= 0 AND Experience >= 0 AND TotalKills >= 0)
                );
            END;
            """;
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<ExplorerAccountProgress?> ReadAccountProgressAsync(SqlConnection connection, string name, CancellationToken cancellationToken)
    {
        const string sql = "SELECT Gold,Stars,Experience,TotalKills FROM dbo.ExplorerAccount WHERE ExplorerName=@name;";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return new ExplorerAccountProgress(name, reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3));
    }

    public async Task SaveAsync(GameSaveSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Validate(snapshot);
        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsureAccountTableAsync(connection, cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            const string saveSql = """
                IF EXISTS (SELECT 1 FROM dbo.SaveGame WITH (UPDLOCK,HOLDLOCK) WHERE SaveGameId=@id)
                    UPDATE dbo.SaveGame SET Name=@name, UpdatedAt=SYSUTCDATETIME(), Health=@health, Energy=@energy, Coins=@coins, Kills=@kills, LocationName=@location, GameStateJson=@state WHERE SaveGameId=@id;
                ELSE
                    INSERT dbo.SaveGame(SaveGameId,Name,CreatedAt,UpdatedAt,SchemaVersion,Health,Energy,Coins,Kills,LocationName,GameStateJson)
                    VALUES(@id,@name,SYSUTCDATETIME(),SYSUTCDATETIME(),1,@health,@energy,@coins,@kills,@location,@state);
                """;
            await using (var command = new SqlCommand(saveSql, connection, transaction))
            {
                AddSnapshotParameters(command, snapshot, json);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            const string explorerSql = "MERGE dbo.Explorer AS t USING (SELECT @id SaveGameId) s ON t.SaveGameId=s.SaveGameId WHEN MATCHED THEN UPDATE SET Health=@health,Energy=@energy,Experience=@xp,LastLocation=@location WHEN NOT MATCHED THEN INSERT(SaveGameId,Name,Health,Energy,Experience,LastLocation) VALUES(@id,@name,@health,@energy,@xp,@location);";
            await using (var command = new SqlCommand(explorerSql, connection, transaction))
            {
                AddSnapshotParameters(command, snapshot, json);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            const string missionSql = "MERGE dbo.MissionProgress AS t USING (SELECT @id SaveGameId) s ON t.SaveGameId=s.SaveGameId WHEN MATCHED THEN UPDATE SET Kills=@kills,HasWeapon=@weapon,HasKey=@hasKey,BaseOpen=@base WHEN NOT MATCHED THEN INSERT(SaveGameId,Kills,HasWeapon,HasKey,BaseOpen) VALUES(@id,@kills,@weapon,@hasKey,@base);";
            await using (var command = new SqlCommand(missionSql, connection, transaction))
            {
                AddSnapshotParameters(command, snapshot, json);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            const string zoneSql = "MERGE dbo.ZoneProgress AS t USING (SELECT @id SaveGameId,@zoneId ZoneId) s ON t.SaveGameId=s.SaveGameId AND t.ZoneId=s.ZoneId WHEN MATCHED THEN UPDATE SET LocationName=@location,PlayerX=@x,PlayerY=@y,VisitedAt=SYSUTCDATETIME() WHEN NOT MATCHED THEN INSERT(SaveGameId,ZoneId,LocationName,PlayerX,PlayerY,VisitedAt) VALUES(@id,@zoneId,@location,@x,@y,SYSUTCDATETIME());";
            await using (var command = new SqlCommand(zoneSql, connection, transaction))
            {
                AddSnapshotParameters(command, snapshot, json);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            const string inventorySql = "DELETE dbo.InventoryItem WHERE SaveGameId=@id; INSERT dbo.InventoryItem(SaveGameId,ItemCode,Name,ItemType,Quantity) SELECT @id,v.ItemCode,v.Name,v.ItemType,v.Quantity FROM (VALUES(N'weapon',@weaponName,N'arma',CONVERT(int,@weapon)),(N'key',N'Llave de la base',N'clave',CONVERT(int,@hasKey)),(N'coins',N'Monedas',N'recurso',@coins)) v(ItemCode,Name,ItemType,Quantity) WHERE v.Quantity>0;";
            await using (var command = new SqlCommand(inventorySql, connection, transaction))
            {
                AddSnapshotParameters(command, snapshot, json);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            const string accountSql = "IF EXISTS (SELECT 1 FROM dbo.ExplorerAccount WITH (UPDLOCK,HOLDLOCK) WHERE ExplorerName=@name) UPDATE dbo.ExplorerAccount SET Gold=@profileGold,Stars=@stars,Experience=@xp,TotalKills=@profileKills,UpdatedAt=SYSUTCDATETIME() WHERE ExplorerName=@name; ELSE INSERT dbo.ExplorerAccount(ExplorerName,Gold,Stars,Experience,TotalKills,UpdatedAt) VALUES(@name,@profileGold,@stars,@xp,@profileKills,SYSUTCDATETIME());";
            await using (var command = new SqlCommand(accountSql, connection, transaction))
            {
                AddSnapshotParameters(command, snapshot, json);
                command.Parameters.Add("@profileGold", SqlDbType.Int).Value = snapshot.ProfileGold;
                command.Parameters.Add("@stars", SqlDbType.Int).Value = snapshot.Stars;
                command.Parameters.Add("@profileKills", SqlDbType.Int).Value = snapshot.ProfileKills;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("DELETE dbo.SaveGame WHERE SaveGameId=@id;", connection);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddSnapshotParameters(SqlCommand command, GameSaveSnapshot state, string json)
    {
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = state.SaveGameId;
        command.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = state.Name;
        command.Parameters.Add("@health", SqlDbType.Int).Value = state.Health;
        command.Parameters.Add("@energy", SqlDbType.Int).Value = state.Energy;
        command.Parameters.Add("@xp", SqlDbType.Int).Value = state.Experience;
        command.Parameters.Add("@coins", SqlDbType.Int).Value = state.Coins;
        command.Parameters.Add("@kills", SqlDbType.Int).Value = state.Kills;
        command.Parameters.Add("@location", SqlDbType.NVarChar, 80).Value = state.LocationName;
        command.Parameters.Add("@state", SqlDbType.NVarChar, -1).Value = json;
        command.Parameters.Add("@weapon", SqlDbType.Bit).Value = state.HasWeapon;
        command.Parameters.Add("@weaponName", SqlDbType.NVarChar, 100).Value = state.WeaponName;
        command.Parameters.Add("@hasKey", SqlDbType.Bit).Value = state.HasKey;
        command.Parameters.Add("@base", SqlDbType.Bit).Value = state.BaseOpen;
        command.Parameters.Add("@x", SqlDbType.Real).Value = state.PlayerX;
        command.Parameters.Add("@y", SqlDbType.Real).Value = state.PlayerY;
        command.Parameters.Add("@zoneId", SqlDbType.Int).Value = state.LocationName switch
        {
            "Ruinas de IRIS" or "Sector Abisal" => 2,
            "Zona de Anomalía" or "Zona de Interferencia" => 3,
            "Punto de Extracción" => 4,
            _ => 1
        };
    }

    private static void Validate(GameSaveSnapshot state)
    {
        if (state.SaveGameId == Guid.Empty || string.IsNullOrWhiteSpace(state.Name) || state.Name.Length > 80) throw new ArgumentException("La partida requiere un identificador y un nombre de hasta 80 caracteres.");
        if (state.Health is < 0 or > 100 || state.Energy is < 0 or > 100 || state.Experience < 0 || state.ProfileGold < 0 || state.ProfileKills < 0 || state.Coins < 0 || state.Kills < 0 || state.Stars < 0) throw new ArgumentOutOfRangeException(nameof(state), "El estado de la partida está fuera de los límites permitidos.");
    }
}
