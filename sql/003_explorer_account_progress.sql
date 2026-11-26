/* Run once in an existing NEXUS database. Safe to rerun. */
USE NEXUS;
GO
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
GO
INSERT dbo.ExplorerAccount (ExplorerName, Gold, Stars, Experience, TotalKills)
SELECT sg.Name,
       MAX(sg.Coins),
       MAX(COALESCE(TRY_CONVERT(int, JSON_VALUE(sg.GameStateJson, '$.stars')), 0)),
       MAX(COALESCE(TRY_CONVERT(int, JSON_VALUE(sg.GameStateJson, '$.experience')), 0)),
       MAX(sg.Kills)
FROM dbo.SaveGame AS sg
WHERE NOT EXISTS (SELECT 1 FROM dbo.ExplorerAccount AS ea WHERE ea.ExplorerName = sg.Name)
GROUP BY sg.Name;
GO
