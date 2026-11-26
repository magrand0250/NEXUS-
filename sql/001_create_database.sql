/* Run once in SQL Server Management Studio as a database administrator. */
IF DB_ID(N'NEXUS') IS NULL CREATE DATABASE NEXUS;
GO
USE NEXUS;
GO
IF OBJECT_ID(N'dbo.Zone', N'U') IS NULL
CREATE TABLE dbo.Zone (
    ZoneId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Zone PRIMARY KEY,
    Code nvarchar(40) NOT NULL CONSTRAINT UQ_Zone_Code UNIQUE,
    Name nvarchar(80) NOT NULL,
    Description nvarchar(300) NOT NULL,
    SortOrder int NOT NULL
);
IF OBJECT_ID(N'dbo.Mission', N'U') IS NULL
CREATE TABLE dbo.Mission (
    MissionId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Mission PRIMARY KEY,
    Code nvarchar(40) NOT NULL CONSTRAINT UQ_Mission_Code UNIQUE,
    Name nvarchar(100) NOT NULL,
    Description nvarchar(300) NOT NULL
);
IF OBJECT_ID(N'dbo.SaveGame', N'U') IS NULL
CREATE TABLE dbo.SaveGame (
    SaveGameId uniqueidentifier NOT NULL CONSTRAINT PK_SaveGame PRIMARY KEY,
    Name nvarchar(80) NOT NULL,
    CreatedAt datetime2(0) NOT NULL,
    UpdatedAt datetime2(0) NOT NULL,
    SchemaVersion int NOT NULL CONSTRAINT DF_SaveGame_SchemaVersion DEFAULT (1),
    Health int NOT NULL,
    Energy int NOT NULL,
    Coins int NOT NULL CONSTRAINT DF_SaveGame_Coins DEFAULT (0),
    Kills int NOT NULL CONSTRAINT DF_SaveGame_Kills DEFAULT (0),
    LocationName nvarchar(80) NOT NULL,
    GameStateJson nvarchar(max) NOT NULL,
    CONSTRAINT CK_SaveGame_Health CHECK (Health BETWEEN 0 AND 100),
    CONSTRAINT CK_SaveGame_Energy CHECK (Energy BETWEEN 0 AND 100),
    CONSTRAINT CK_SaveGame_Counters CHECK (Coins >= 0 AND Kills >= 0),
    CONSTRAINT CK_SaveGame_Json CHECK (ISJSON(GameStateJson) = 1)
);
IF OBJECT_ID(N'dbo.ExplorerAccount', N'U') IS NULL
CREATE TABLE dbo.ExplorerAccount (
    ExplorerName nvarchar(80) NOT NULL CONSTRAINT PK_ExplorerAccount PRIMARY KEY,
    Gold int NOT NULL CONSTRAINT DF_ExplorerAccount_Gold DEFAULT (0),
    Stars int NOT NULL CONSTRAINT DF_ExplorerAccount_Stars DEFAULT (0),
    Experience int NOT NULL CONSTRAINT DF_ExplorerAccount_Experience DEFAULT (0),
    TotalKills int NOT NULL CONSTRAINT DF_ExplorerAccount_TotalKills DEFAULT (0),
    UpdatedAt datetime2(0) NOT NULL CONSTRAINT DF_ExplorerAccount_Updated DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_ExplorerAccount_Progress CHECK (Gold >= 0 AND Stars >= 0 AND Experience >= 0 AND TotalKills >= 0)
);
IF OBJECT_ID(N'dbo.Explorer', N'U') IS NULL
CREATE TABLE dbo.Explorer (
    ExplorerId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Explorer PRIMARY KEY,
    SaveGameId uniqueidentifier NOT NULL CONSTRAINT UQ_Explorer_Save UNIQUE,
    Name nvarchar(80) NOT NULL,
    Health int NOT NULL,
    Energy int NOT NULL,
    Experience int NOT NULL CONSTRAINT DF_Explorer_Experience DEFAULT (0),
    LastLocation nvarchar(80) NOT NULL,
    CONSTRAINT FK_Explorer_SaveGame FOREIGN KEY (SaveGameId) REFERENCES dbo.SaveGame(SaveGameId) ON DELETE CASCADE,
    CONSTRAINT CK_Explorer_Health CHECK (Health BETWEEN 0 AND 100),
    CONSTRAINT CK_Explorer_Energy CHECK (Energy BETWEEN 0 AND 100),
    CONSTRAINT CK_Explorer_Experience CHECK (Experience >= 0)
);
IF OBJECT_ID(N'dbo.MissionProgress', N'U') IS NULL
CREATE TABLE dbo.MissionProgress (
    SaveGameId uniqueidentifier NOT NULL CONSTRAINT PK_MissionProgress PRIMARY KEY,
    MissionId int NOT NULL CONSTRAINT DF_MissionProgress_Mission DEFAULT (1),
    Kills int NOT NULL CONSTRAINT DF_MissionProgress_Kills DEFAULT (0),
    HasWeapon bit NOT NULL CONSTRAINT DF_MissionProgress_Weapon DEFAULT (0),
    HasKey bit NOT NULL CONSTRAINT DF_MissionProgress_Key DEFAULT (0),
    BaseOpen bit NOT NULL CONSTRAINT DF_MissionProgress_Base DEFAULT (0),
    StartedAt datetime2(0) NOT NULL CONSTRAINT DF_MissionProgress_Started DEFAULT SYSUTCDATETIME(),
    UpdatedAt datetime2(0) NOT NULL CONSTRAINT DF_MissionProgress_Updated DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_MissionProgress_Save FOREIGN KEY (SaveGameId) REFERENCES dbo.SaveGame(SaveGameId) ON DELETE CASCADE,
    CONSTRAINT FK_MissionProgress_Mission FOREIGN KEY (MissionId) REFERENCES dbo.Mission(MissionId),
    CONSTRAINT CK_MissionProgress_Kills CHECK (Kills >= 0)
);
IF OBJECT_ID(N'dbo.InventoryItem', N'U') IS NULL
CREATE TABLE dbo.InventoryItem (
    InventoryItemId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_InventoryItem PRIMARY KEY,
    SaveGameId uniqueidentifier NOT NULL,
    ItemCode nvarchar(40) NOT NULL,
    Name nvarchar(100) NOT NULL,
    ItemType nvarchar(30) NOT NULL,
    Quantity int NOT NULL,
    CONSTRAINT FK_InventoryItem_Save FOREIGN KEY (SaveGameId) REFERENCES dbo.SaveGame(SaveGameId) ON DELETE CASCADE,
    CONSTRAINT UQ_InventoryItem_Save_Code UNIQUE (SaveGameId, ItemCode),
    CONSTRAINT CK_InventoryItem_Quantity CHECK (Quantity > 0)
);
IF OBJECT_ID(N'dbo.ZoneProgress', N'U') IS NULL
CREATE TABLE dbo.ZoneProgress (
    SaveGameId uniqueidentifier NOT NULL,
    ZoneId int NOT NULL,
    LocationName nvarchar(80) NOT NULL,
    PlayerX real NOT NULL,
    PlayerY real NOT NULL,
    VisitedAt datetime2(0) NOT NULL,
    CONSTRAINT PK_ZoneProgress PRIMARY KEY (SaveGameId, ZoneId),
    CONSTRAINT FK_ZoneProgress_Save FOREIGN KEY (SaveGameId) REFERENCES dbo.SaveGame(SaveGameId) ON DELETE CASCADE,
    CONSTRAINT FK_ZoneProgress_Zone FOREIGN KEY (ZoneId) REFERENCES dbo.Zone(ZoneId)
);
GO
IF NOT EXISTS (SELECT 1 FROM dbo.Zone)
INSERT dbo.Zone(Code,Name,Description,SortOrder) VALUES
 (N'bosque',N'Bosque de Cristal',N'Zona inicial del videojuego.',1),
 (N'ruinas',N'Ruinas de IRIS',N'Sector de ruinas.',2),
 (N'anomalia',N'Zona de Anomalía',N'Zona de interferencia.',3),
 (N'extraccion',N'Punto de Extracción',N'Zona segura.',4);
IF NOT EXISTS (SELECT 1 FROM dbo.Mission WHERE Code=N'mision-iris')
INSERT dbo.Mission(Code,Name,Description) VALUES(N'mision-iris',N'Operación IRIS',N'Sobrevive, recupera recursos y abre la base de extracción.');
GO
