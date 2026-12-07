namespace NEXUS.windowsforms;

using System.Diagnostics;
using System.Drawing.Drawing2D;
using NEXUS.windowsforms.Persistence;

/// <summary>Real-time, single-screen battlefield controlled with WASD and mouse clicks.</summary>
internal sealed class GameForm : Form
{
    private const float WorldWidth = 1376;
    private const float WorldHeight = 768;
    private const float CameraZoom = 1.85F;
    private const float VisionRadius = 145;
    private const float PlayerRadius = 10;
    private const float PlayerSpeedWithEnergy = 105F;
    private const float PlayerSpeedExhausted = 62F;
    private const int MaxActiveMonsters = 12;
    private static readonly Color Neon = Color.FromArgb(61, 219, 255);
    private const string PistolsName = "Pistolas IRIS";
    private const string RifleName = "Fusil IRIS";
    private const string RifleTwoName = "Fusil de pulso";
    private const string HeavyWeaponName = "Cañón de energía";
    private const string SwordName = "Espada de energía";
    private static readonly string[] TimedWeaponSequence = [PistolsName, RifleName, RifleTwoName, HeavyWeaponName, SwordName];
    // Cristales grandes dibujados dentro del tablero, como obstáculos sólidos.
    private static readonly (float X, float Y, float Radius)[] CrystalWalls =
    [
        (345, 350, 25), (422, 331, 23), (482, 270, 21), (557, 270, 24),
        (770, 243, 22), (833, 292, 22), (1080, 301, 25),
        (1002, 609, 25), (1090, 578, 27)
    ];

    private readonly Action openSettings;
    private readonly SqlServerSaveGameRepository? saveRepository;
    private readonly GameSaveSnapshot saveState;
    private readonly Image mapArtwork;
    private readonly Image playerArtwork;
    private readonly Image smallMonsterArtwork;
    private readonly Image largeMonsterArtwork;
    private readonly Image coinArtwork;
    private readonly Image keyArtwork;
    private readonly Image hudArtwork;
    private readonly Image gameOverArtwork;
    private readonly Image missionCompleteArtwork;
    private readonly Image pistolArtwork;
    private readonly Image rifleArtwork;
    private readonly Image rifleTwoArtwork;
    private readonly Image heavyWeaponArtwork;
    private readonly Image swordArtwork;
    private readonly BattlefieldSurface battlefield;
    // 16 ms targets approximately 60 simulation and redraw updates per second.
    private readonly System.Windows.Forms.Timer gameTimer = new() { Interval = 16 };
    private readonly Stopwatch missionClock = Stopwatch.StartNew();
    private readonly List<Monster> monsters = new();
    private readonly List<Drop> drops = new();
    private readonly Random random = new();
    private long previousTick;
    private double missionElapsedOffset;
    private int nextWeaponSpawnIndex = 1;
    private AttackStyle lastAttackStyle;
    private bool moveUp, moveDown, moveLeft, moveRight;
    private bool paused, gameOver, hasWeapon, hasKey, baseOpen;
    private bool missionRewardClaimed;
    private bool facingRight = true;
    private bool aimFacingRight = true;
    private long aimFacingUntil;
    private float playerWalkPhase;
    private float playerWalkBlend;
    private bool customCursorHidden;
    private bool closingAfterSave;
    private int health = 100;
    private int energy = 100;
    private int coins;
    private int kills;
    private int stars;
    private int profileGold;
    private int profileKills;
    private int experience;
    private float playerX = 164;
    private float playerY = 688;
    private float initialPlayerX = 164;
    private float initialPlayerY = 688;
    private float distanceSinceEnergy = 0;
    private string weaponName = "Sin arma";
    private string locationName = "Bosque de Cristal";
    private string statusMessage = "Empiezas en 1A. Muévete con WASD y recoge un arma.";
    private string baseMessage = "";
    private PointF shotTarget;
    private PointF shotOrigin;
    private Point pointerPosition;
    private bool pointerInside;
    private long shotUntil;

    public event EventHandler? NextLevelRequested;

    public GameForm(Action openSettings, string? initialMap = null, GameSaveSnapshot? savedState = null, SqlServerSaveGameRepository? saveRepository = null, string? newSaveName = null, ExplorerAccountProgress? accountProgress = null)
    {
        this.openSettings = openSettings;
        this.saveRepository = saveRepository;
        saveState = savedState ?? new GameSaveSnapshot
        {
            Name = string.IsNullOrWhiteSpace(newSaveName) ? "Partida " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") : newSaveName,
            LocationName = initialMap ?? "Bosque de Cristal",
            ProfileGold = accountProgress?.Gold ?? 0,
            Stars = accountProgress?.Stars ?? 0,
            Experience = accountProgress?.Experience ?? 0,
            ProfileKills = accountProgress?.TotalKills ?? 0
        };
        profileGold = saveState.ProfileGold;
        profileKills = saveState.ProfileKills;
        stars = saveState.Stars;
        experience = saveState.Experience;
        mapArtwork = LoadAsset("nexus-battlefield.png");
        playerArtwork = LoadAsset("nexus-player.png");
        smallMonsterArtwork = LoadAsset("nexus-monster-small.png");
        largeMonsterArtwork = LoadAsset("nexus-monster-large.png");
        coinArtwork = LoadAsset("nexus-coin-stack.png");
        keyArtwork = LoadAsset("nexus-key-staff.png");
        hudArtwork = LoadAsset("nexus-hud-frame.png");
        gameOverArtwork = LoadAsset("nexus-game-over-panel.png");
        missionCompleteArtwork = LoadAsset("nexus-mission-complete.png");
        pistolArtwork = LoadAsset("nexus-weapon-pistol.png");
        rifleArtwork = LoadAsset("nexus-weapon-rifle-iris.png");
        rifleTwoArtwork = LoadAsset("nexus-weapon-rifle-2.png");
        heavyWeaponArtwork = LoadAsset("nexus-weapon-heavy.png");
        swordArtwork = LoadAsset("nexus-weapon-sword.png");

        if (!string.IsNullOrWhiteSpace(initialMap))
            SetMapStart(initialMap);

        Text = "NEXUS | Bosque de Cristal";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(720, 420);
        BackColor = Color.Black;
        ForeColor = Color.White;
        KeyPreview = true;
        DoubleBuffered = true;

        battlefield = new BattlefieldSurface(this) { Dock = DockStyle.Fill };
        Controls.Add(battlefield);
        CreateStartingEnemies();
        SpawnWeaponDrop(PistolsName, 0);
        if (savedState is not null) RestoreSnapshot(savedState);

        KeyDown += HandleKeyDown;
        KeyUp += HandleKeyUp;
        Deactivate += (_, _) => { ClearMovement(); SetCustomCursorHidden(false); };
        gameTimer.Tick += UpdateGame;
        FormClosing += SaveOnClose;
        Shown += (_, _) =>
        {
            previousTick = Stopwatch.GetTimestamp();
            battlefield.Focus();
            gameTimer.Start();
        };
    }

    private async void SaveOnClose(object? sender, FormClosingEventArgs e)
    {
        SetCustomCursorHidden(false);
        gameTimer.Stop();
        if (closingAfterSave || saveRepository is null) return;
        e.Cancel = true;
        try
        {
            await saveRepository.SaveAsync(CreateSnapshot());
            closingAfterSave = true;
            Close();
        }
        catch (Exception ex)
        {
            var result = MessageBox.Show(this, $"No se pudo guardar el progreso en SQL Server.\n{ex.Message}\n\n¿Quieres cerrar sin guardar los últimos cambios?", "Error de guardado", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes) { closingAfterSave = true; Close(); }
            else gameTimer.Start();
        }
    }

    private GameSaveSnapshot CreateSnapshot() => new()
    {
        SaveGameId = saveState.SaveGameId, Name = saveState.Name, Health = health, Energy = energy, Coins = coins, Kills = kills,
        ProfileGold = profileGold, ProfileKills = profileKills, Stars = stars, Experience = experience,
        HasWeapon = hasWeapon, WeaponName = weaponName, HasKey = hasKey, BaseOpen = baseOpen, MissionRewardClaimed = missionRewardClaimed, PlayerX = playerX, PlayerY = playerY,
        LocationName = locationName, DistanceSinceEnergy = distanceSinceEnergy, ElapsedSeconds = MissionElapsedSeconds,
        Monsters = monsters.Select(m => new MonsterSnapshot
        {
            Name = m.Name, X = m.X, Y = m.Y, IsLarge = m.IsLarge, Health = m.Health,
            Alive = m.Alive, AttackTimer = m.AttackTimer, WalkPhase = m.WalkPhase,
            LaserCooldown = m.LaserCooldown, LaserCharge = m.LaserCharge, LaserFlash = m.LaserFlash,
            LaserOriginX = m.LaserOrigin.X, LaserOriginY = m.LaserOrigin.Y,
            LaserTargetX = m.LaserTarget.X, LaserTargetY = m.LaserTarget.Y
        }).ToList(),
        Drops = drops.Select(d => new DropSnapshot { X = d.X, Y = d.Y, Kind = d.Kind.ToString(), Name = d.Name, Amount = d.Amount, CreatedAtUtc = d.CreatedAtUtc }).ToList()
    };

    public async Task<GameSaveSnapshot> PrepareNextLevelAsync()
    {
        var snapshot = CreateSnapshot();
        snapshot.LocationName = "Ruinas de IRIS";
        snapshot.PlayerX = 500;
        snapshot.PlayerY = 414;
        snapshot.BaseOpen = false;
        snapshot.MissionRewardClaimed = false;
        if (saveRepository is not null) await saveRepository.SaveAsync(snapshot);
        return snapshot;
    }

    public void CloseAfterTransition()
    {
        closingAfterSave = true;
        Close();
    }

    private void RestoreSnapshot(GameSaveSnapshot state)
    {
        health = Math.Clamp(state.Health, 0, 100); energy = Math.Clamp(state.Energy, 0, 100); coins = Math.Max(0, state.Coins); kills = Math.Max(0, state.Kills);
        profileGold = Math.Max(0, state.ProfileGold); profileKills = Math.Max(0, state.ProfileKills); stars = Math.Max(0, state.Stars); experience = Math.Max(0, state.Experience);
        hasWeapon = state.HasWeapon; weaponName = state.WeaponName; hasKey = state.HasKey; baseOpen = state.BaseOpen; missionRewardClaimed = state.MissionRewardClaimed; playerX = state.PlayerX; playerY = state.PlayerY;
        if (baseOpen && !missionRewardClaimed) GrantMissionRewards();
        gameOver = baseOpen || health == 0;
        locationName = state.LocationName; distanceSinceEnergy = Math.Max(0, state.DistanceSinceEnergy);
        monsters.Clear();
        foreach (var m in state.Monsters)
        {
            var item = new Monster(m.Name, m.X, m.Y, m.IsLarge)
            {
                Health = Math.Clamp(m.Health, 0, m.IsLarge ? 200 : 100),
                Alive = m.Alive,
                AttackTimer = Math.Max(0, m.AttackTimer),
                WalkPhase = m.WalkPhase,
                LaserCooldown = Math.Max(0, m.LaserCooldown),
                LaserCharge = Math.Max(0, m.LaserCharge),
                LaserFlash = Math.Max(0, m.LaserFlash),
                LaserOrigin = new PointF(m.LaserOriginX, m.LaserOriginY),
                LaserTarget = new PointF(m.LaserTargetX, m.LaserTargetY)
            };
            monsters.Add(item);
        }
        drops.Clear();
        foreach (var d in state.Drops)
            if (Enum.TryParse<DropKind>(d.Kind, out var kind))
                drops.Add(new Drop(d.X, d.Y, kind, d.Name, d.Amount) { CreatedAtUtc = d.CreatedAtUtc == default ? DateTime.UtcNow : d.CreatedAtUtc });
        missionElapsedOffset = Math.Max(0, state.ElapsedSeconds);
        missionClock.Restart();
        nextWeaponSpawnIndex = Math.Clamp((int)Math.Floor(missionElapsedOffset / 30D) + 1, 1, TimedWeaponSequence.Length);
        statusMessage = gameOver
            ? (baseOpen ? "Partida recuperada: base abierta. El sector está completado." : "Partida recuperada: el explorador cayó en combate.")
            : $"Partida recuperada: {state.Name}. Progreso restaurado desde SQL Server.";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            gameTimer.Stop();
            gameTimer.Dispose();
            mapArtwork.Dispose();
            playerArtwork.Dispose();
            smallMonsterArtwork.Dispose();
            largeMonsterArtwork.Dispose();
            coinArtwork.Dispose();
            keyArtwork.Dispose();
            hudArtwork.Dispose();
            gameOverArtwork.Dispose();
            missionCompleteArtwork.Dispose();
            pistolArtwork.Dispose();
            rifleArtwork.Dispose();
            rifleTwoArtwork.Dispose();
            heavyWeaponArtwork.Dispose();
            swordArtwork.Dispose();
        }
        base.Dispose(disposing);
    }

    private void SetMapStart(string selectedMap)
    {
        switch (selectedMap)
        {
            case "Ruinas de IRIS":
                playerX = 500; playerY = 414; locationName = "Sector Abisal"; break;
            case "Zona de Anomalía":
                playerX = 1030; playerY = 410; locationName = "Zona de Interferencia"; break;
            case "Punto de Extracción":
                playerX = 730; playerY = 680; locationName = "Punto de Extracción"; break;
            default:
                playerX = 164; playerY = 688; locationName = "Bosque de Cristal"; break;
        }
        initialPlayerX = playerX;
        initialPlayerY = playerY;
    }

    private void CreateStartingEnemies()
    {
        monsters.Add(new Monster("Gelatín de cristal", 505, 390, false));
        monsters.Add(new Monster("Acechador", 900, 325, false));
        monsters.Add(new Monster("Acechador", 1080, 488, false));
        monsters.Add(new Monster("Gelatín de cristal", 480, 565, false));
        monsters.Add(new Monster("Coloso de IRIS", 748, 490, true));
        monsters.Add(new Monster("Acechador", 325, 325, false));
        monsters.Add(new Monster("Gelatín de cristal", 635, 585, false));
        monsters.Add(new Monster("Acechador", 950, 650, false));
        monsters.Add(new Monster("Gelatín de cristal", 1135, 398, false));
    }

    private static Image LoadAsset(string name)
    {
        using var image = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", name));
        return new Bitmap(image);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.W: moveUp = true; break;
            case Keys.S: moveDown = true; break;
            case Keys.A: moveLeft = true; break;
            case Keys.D: moveRight = true; break;
            case Keys.Escape:
                if (gameOver) Close(); else TogglePause();
                break;
            case Keys.Enter when gameOver && baseOpen: NextLevelRequested?.Invoke(this, EventArgs.Empty); break;
            case Keys.R when gameOver: Restart(); break;
            default: return;
        }
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    private void HandleKeyUp(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.W: moveUp = false; break;
            case Keys.S: moveDown = false; break;
            case Keys.A: moveLeft = false; break;
            case Keys.D: moveRight = false; break;
        }
    }

    private void ClearMovement() => moveUp = moveDown = moveLeft = moveRight = false;

    private void UpdateGame(object? sender, EventArgs e)
    {
        if (paused || gameOver) return;
        var now = Stopwatch.GetTimestamp();
        var elapsed = Math.Clamp((now - previousTick) / (float)Stopwatch.Frequency, 0, 0.08F);
        previousTick = now;

        MovePlayer(elapsed);
        UpdateMonsters(elapsed);
        SpawnTimedWeapons();
        CollectDrops();
        battlefield.Invalidate();
    }

    private void MovePlayer(float elapsed)
    {
        var dx = (moveRight ? 1 : 0) - (moveLeft ? 1 : 0);
        var dy = (moveDown ? 1 : 0) - (moveUp ? 1 : 0);
        if (dx == 0 && dy == 0)
        {
            UpdateWalkAnimation(elapsed, false);
            return;
        }
        var length = MathF.Sqrt(dx * dx + dy * dy);
        if (dx != 0) facingRight = dx > 0;
        var speed = energy > 0 ? PlayerSpeedWithEnergy : PlayerSpeedExhausted;
        var stepX = dx / length * speed * elapsed;
        var stepY = dy / length * speed * elapsed;
        var oldX = playerX;
        var oldY = playerY;

        // Resolver cada eje por separado permite deslizarse junto a las paredes.
        if (IsWalkable(playerX + stepX, playerY)) playerX += stepX;
        if (IsWalkable(playerX, playerY + stepY)) playerY += stepY;

        var distance = MathF.Sqrt(MathF.Pow(playerX - oldX, 2) + MathF.Pow(playerY - oldY, 2));
        UpdateWalkAnimation(elapsed, distance > 0.05F);
        distanceSinceEnergy += distance;
        if (distanceSinceEnergy >= 230 && energy > 0)
        {
            distanceSinceEnergy -= 230;
            energy--;
            statusMessage = "Recorrido largo: energía −1.";
        }
    }

    private void UpdateWalkAnimation(float elapsed, bool moving)
    {
        if (moving)
        {
            playerWalkBlend = Math.Min(1F, playerWalkBlend + elapsed * 8F);
            playerWalkPhase = (playerWalkPhase + elapsed * MathF.Tau * 2.35F) % MathF.Tau;
        }
        else
        {
            playerWalkBlend = Math.Max(0F, playerWalkBlend - elapsed * 9F);
            if (playerWalkBlend == 0) playerWalkPhase = 0;
        }
    }

    private static bool IsWalkable(float x, float y)
    {
        // El tablero es trapezoidal: sus laterales se estrechan hacia la parte superior.
        if (y < 260 + PlayerRadius || y > 720 - PlayerRadius) return false;
        var t = (y - 260) / (720 - 260);
        var leftEdge = 252 + (130 - 252) * t;
        var rightEdge = 1124 + (1235 - 1124) * t;
        if (x < leftEdge + PlayerRadius || x > rightEdge - PlayerRadius) return false;

        foreach (var (crystalX, crystalY, radius) in CrystalWalls)
        {
            var minDistance = radius + PlayerRadius;
            if (Distance(x, y, crystalX, crystalY) < minDistance) return false;
        }
        return true;
    }

    private void UpdateMonsters(float elapsed)
    {
        foreach (var monster in monsters.Where(m => m.Alive))
        {
            monster.LaserFlash = Math.Max(0, monster.LaserFlash - elapsed);
            var dx = playerX - monster.X;
            var dy = playerY - monster.Y;
            var distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance > 48 && distance <= VisionRadius + 54)
                monster.WalkPhase = (monster.WalkPhase + elapsed * 8.5F) % MathF.Tau;
            if (distance <= VisionRadius && !monster.AnnouncedToPlayer)
            {
                monster.AnnouncedToPlayer = true;
                GameAudio.PlayMonsterNotice(monster.IsLarge, 1 - distance / VisionRadius);
            }
            if (distance < 0.1F) continue;

            if (monster.IsMedium)
            {
                if (monster.LaserCharge > 0)
                {
                    monster.LaserCharge = Math.Max(0, monster.LaserCharge - elapsed);
                    if (monster.LaserCharge == 0)
                    {
                        monster.LaserFlash = 0.24F;
                        var targetDistance = Distance(playerX, playerY, monster.LaserTarget.X, monster.LaserTarget.Y);
                        if (targetDistance <= 22)
                        {
                            health = Math.Max(0, health - 30);
                            GameAudio.PlayDamage();
                            statusMessage = "¡Rayo ocular del Acechador! Vida −30.";
                            if (health <= 0) EndGame();
                        }
                        monster.LaserCooldown = 3.2F;
                    }
                }
                else
                {
                    monster.LaserCooldown = Math.Max(0, monster.LaserCooldown - elapsed);
                    if (distance <= VisionRadius * 0.92F && monster.LaserCooldown <= 0)
                    {
                        monster.LaserCharge = 0.72F;
                        var facingLeft = playerX < monster.X;
                        var monsterArtWidth = 90F;
                        var monsterArtHeight = 74F;
                        monster.LaserOrigin = new PointF(
                            monster.X + (facingLeft ? -1 : 1) * monsterArtWidth * 0.22F,
                            monster.Y - monsterArtHeight * 0.26F);
                        monster.LaserTarget = new PointF(playerX, playerY);
                    }
                }
            }

            if (distance > VisionRadius + 54) continue;

            if (distance > 48)
            {
                var playerSpeed = energy > 0 ? PlayerSpeedWithEnergy : PlayerSpeedExhausted;
                var speed = playerSpeed * 1.15F;
                monster.X += dx / distance * speed * elapsed;
                monster.Y += dy / distance * speed * elapsed;
            }
            else
            {
                monster.AttackTimer += elapsed;
                if (monster.AttackTimer >= 1F)
                {
                    monster.AttackTimer -= 1F;
                    health = Math.Max(0, health - 7);
                    GameAudio.PlayDamage();
                    statusMessage = $"{monster.Name} te golpeó: vida −7.";
                    if (health <= 0) EndGame();
                }
            }
        }
    }

    private void CollectDrops()
    {
        var pickedCoins = false;
        for (var i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            if (drop.Kind is DropKind.Coin or DropKind.Experience && DateTime.UtcNow - drop.CreatedAtUtc >= TimeSpan.FromSeconds(5))
            {
                drops.RemoveAt(i);
                continue;
            }
            var dx = playerX - drop.X;
            var dy = playerY - drop.Y;
            var pickupRadius = drop.Kind is DropKind.Coin or DropKind.Experience ? 36F : 20F;
            if (dx * dx + dy * dy > pickupRadius * pickupRadius) continue;

            switch (drop.Kind)
            {
                case DropKind.Weapon:
                    hasWeapon = true;
                    weaponName = drop.Name;
                    statusMessage = $"Arma recogida automáticamente: {weaponName}. Clic izquierdo para disparar.";
                    break;
                case DropKind.Coin:
                    coins++;
                    profileGold++;
                    pickedCoins = true;
                    statusMessage = $"Moneda recogida: {coins} en la misión · {profileGold} en la cuenta.";
                    break;
                case DropKind.Key:
                    hasKey = true;
                    statusMessage = "Llave de la base recogida. ¡Ya puedes entrar!";
                    break;
                case DropKind.Experience:
                    experience += drop.Amount;
                    statusMessage = $"Experiencia recogida: +{drop.Amount} EXP · total {experience} EXP.";
                    break;
            }
            drops.RemoveAt(i);
        }
        if (pickedCoins) GameAudio.PlayCoinPickup();
    }

    private double MissionElapsedSeconds => missionElapsedOffset + missionClock.Elapsed.TotalSeconds;

    private void SpawnTimedWeapons()
    {
        while (nextWeaponSpawnIndex < TimedWeaponSequence.Length &&
               MissionElapsedSeconds >= nextWeaponSpawnIndex * 30D)
        {
            var weapon = TimedWeaponSequence[nextWeaponSpawnIndex];
            if (!drops.Any(d => d.Kind == DropKind.Weapon && d.Name == weapon))
                SpawnWeaponDrop(weapon, nextWeaponSpawnIndex);
            nextWeaponSpawnIndex++;
        }
    }

    private void SpawnWeaponDrop(string name, int sequenceIndex)
    {
        if (sequenceIndex == 0)
        {
            drops.Add(new Drop(playerX + 68, playerY - 6, DropKind.Weapon, name));
            return;
        }

        ReadOnlySpan<(float X, float Y)> offsets =
        [
            (42, 0), (0, 42), (-42, 0), (0, -42),
            (32, 32), (-32, 32), (-32, -32), (32, -32)
        ];
        var start = sequenceIndex * 3 % offsets.Length;
        for (var i = 0; i < offsets.Length; i++)
        {
            var offset = offsets[(start + i) % offsets.Length];
            var x = playerX + offset.X;
            var y = playerY + offset.Y;
            if (!IsWalkable(x, y)) continue;
            drops.Add(new Drop(x, y, DropKind.Weapon, name));
            return;
        }

        drops.Add(new Drop(playerX, playerY, DropKind.Weapon, name));
    }

    private void FireAt(Point screenPoint)
    {
        if (gameOver || paused) return;
        var world = ScreenToWorld(screenPoint);
        var target = monsters
            .Where(m => m.Alive && Distance(m.X, m.Y, world.X, world.Y) <= (m.IsLarge ? 64 : 42))
            .OrderBy(m => Distance(m.X, m.Y, world.X, world.Y))
            .FirstOrDefault();

        if (target is null)
        {
            if (!hasWeapon) statusMessage = "Recoge un arma del suelo antes de disparar.";
            else statusMessage = "No hay ningún monstruo bajo la mira.";
            battlefield.Invalidate();
            return;
        }
        if (!hasWeapon)
        {
            statusMessage = "Recoge un arma del suelo antes de disparar.";
            battlefield.Invalidate();
            return;
        }
        var attackStyle = GetAttackStyle(weaponName);
        if (attackStyle == AttackStyle.Sword && Distance(playerX, playerY, target.X, target.Y) > 72F)
        {
            statusMessage = "Acércate al objetivo para alcanzarlo con la espada.";
            battlefield.Invalidate();
            return;
        }
        GameAudio.PlayWeaponShot();
        if (Distance(playerX, playerY, target.X, target.Y) > VisionRadius)
        {
            statusMessage = "El objetivo está fuera de tu campo de visión.";
            battlefield.Invalidate();
            return;
        }

        var horizontalAim = target.X - playerX;
        aimFacingRight = MathF.Abs(horizontalAim) < 2F ? facingRight : horizontalAim > 0;
        aimFacingUntil = Environment.TickCount64 + 430;
        lastAttackStyle = attackStyle;
        target.Health = Math.Max(0, target.Health - 10);
        shotTarget = new PointF(target.X, target.Y);
        shotOrigin = GetWeaponMuzzleWorld();
        shotUntil = Environment.TickCount64 + 250;
        statusMessage = $"Impacto: {target.Name} −10 ({target.Health}/{target.MaxHealth}).";
        if (target.Health == 0) DefeatMonster(target);
        battlefield.Invalidate();
    }

    private void DefeatMonster(Monster monster)
    {
        monster.Alive = false;
        kills++;
        profileKills++;
        health = Math.Min(100, health + 10);
        var coinCount = monster.IsLarge ? 3 : 2;
        for (var i = 0; i < coinCount; i++)
            drops.Add(new Drop(monster.X + (i - (coinCount - 1) / 2F) * 35, monster.Y + 16, DropKind.Coin, "Moneda"));

        var experienceAmount = monster.IsLarge ? 15 : 10;
        drops.Add(new Drop(monster.X, monster.Y - 20, DropKind.Experience, $"{experienceAmount} EXP", experienceAmount));
        statusMessage = $"{monster.Name} derrotado. Vida +10 · dejó {coinCount} monedas y {experienceAmount} EXP. Monstruos: {kills}/20.";
        if (kills % 20 == 0)
        {
            drops.Add(new Drop(monster.X + 30, monster.Y, DropKind.Key, "Llave de la base"));
            statusMessage += " Apareció la llave de la base.";
        }
        if (profileKills % 50 == 0)
        {
            stars++;
            statusMessage += $" ¡Recompensa: ganaste una estrella! Total: {stars}.";
            GameAudio.PlayStarReward();
        }
        SpawnReplacement();
    }

    private void SpawnReplacement()
    {
        var activeCount = monsters.Count(m => m.Alive);
        var desiredCount = Math.Min(MaxActiveMonsters, activeCount + 2);
        while (monsters.Count(m => m.Alive) < desiredCount)
        {
            var isLarge = kills % 5 == 4;
            var placed = false;
            for (var attempt = 0; attempt < 30; attempt++)
            {
                var x = random.Next(200, 1210);
                var y = random.Next(275, 700);
                if (Distance(playerX, playerY, x, y) < 250) continue;
                if (monsters.Any(m => m.Alive && Distance(m.X, m.Y, x, y) < 95)) continue;
                monsters.Add(new Monster(isLarge ? "Coloso dimensional" : "Monstruo de IRIS", x, y, isLarge));
                placed = true;
                break;
            }
            if (!placed) break;
        }
    }

    private void InteractBase()
    {
        if (Distance(playerX, playerY, 730, 414) > 48) return;
        if (!hasKey)
        {
            baseMessage = "BASE BLOQUEADA · derrota 20 monstruos para obtener la llave";
            statusMessage = baseMessage;
            return;
        }
        if (hasKey)
        {
            hasKey = false;
            baseOpen = true;
            GrantMissionRewards();
            gameOver = true;
            SetCustomCursorHidden(false);
            gameTimer.Stop();
            statusMessage = "Llave usada. Puerta abierta; la llave se consumió. ¡Siguiente nivel desbloqueado!";
            battlefield.Invalidate();
            return;
        }
    }

    private void GrantMissionRewards()
    {
        if (missionRewardClaimed) return;
        profileGold += 150;
        experience += 50;
        stars++;
        missionRewardClaimed = true;
    }

    private void EndGame()
    {
        health = 0;
        gameOver = true;
        SetCustomCursorHidden(false);
        gameTimer.Stop();
        missionClock.Stop();
        statusMessage = "El explorador cayó en combate.";
    }

    private void Restart()
    {
        health = energy = 100;
        coins = kills = 0;
        hasWeapon = hasKey = gameOver = baseOpen = false;
        paused = false;
        weaponName = "Sin arma";
        missionElapsedOffset = 0;
        nextWeaponSpawnIndex = 1;
        missionClock.Restart();
        playerX = initialPlayerX; playerY = initialPlayerY;
        distanceSinceEnergy = 0;
        monsters.Clear();
        drops.Clear();
        CreateStartingEnemies();
        SpawnWeaponDrop(PistolsName, 0);
        statusMessage = "Empiezas en 1A. Muévete con WASD y recoge un arma.";
        previousTick = Stopwatch.GetTimestamp();
        gameTimer.Start();
        battlefield.Invalidate();
    }

    private void TogglePause()
    {
        if (gameOver) return;
        if (paused)
        {
            var existingPause = Controls.OfType<PauseMenuForm>().FirstOrDefault();
            if (existingPause is not null) RemovePause(existingPause);
            else
            {
                paused = false;
                SetCustomCursorHidden(true);
                missionClock.Start();
                gameTimer.Start();
            }
            return;
        }

        paused = true;
        SetCustomCursorHidden(false);
        ClearMovement();
        gameTimer.Stop();
        missionClock.Stop();
        Image snapshot = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
        DrawToBitmap((Bitmap)snapshot, ClientRectangle);
        var pause = new PauseMenuForm(openSettings, snapshot);
        pause.ContinueRequested += (_, _) => RemovePause(pause);
        pause.ReturnToMenuRequested += (_, _) => Close();
        pause.ExitRequested += (_, _) => Application.Exit();
        Controls.Add(pause);
        pause.BringToFront();
        pause.Focus();
    }

    public void TogglePauseFromShell()
    {
        if (gameOver) Close();
        else TogglePause();
    }

    private void RemovePause(PauseMenuForm pause)
    {
        Controls.Remove(pause);
        pause.Dispose();
        paused = false;
        SetCustomCursorHidden(true);
        previousTick = Stopwatch.GetTimestamp();
        missionClock.Start();
        gameTimer.Start();
        battlefield.Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && !gameOver)
        {
            TogglePause();
            return true;
        }
        if (keyData == Keys.Escape && gameOver)
        {
            Close();
            return true;
        }
        if (keyData == Keys.R && gameOver)
        {
            Restart();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void DrawBattlefield(Graphics graphics, Rectangle bounds)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        var sx = bounds.Width / WorldWidth;
        var sy = bounds.Height / WorldHeight;
        var camera = GetCameraOrigin();
        var sceneState = graphics.Save();
        using (var cameraTransform = new Matrix(CameraZoom, 0, 0, CameraZoom,
            bounds.Left - bounds.Left * CameraZoom - camera.X * sx * CameraZoom,
            bounds.Top - bounds.Top * CameraZoom - camera.Y * sy * CameraZoom))
            graphics.Transform = cameraTransform;
        graphics.DrawImage(mapArtwork, bounds);
        var player = ToScreen(playerX, playerY, bounds, sx, sy);

        using (var visible = new GraphicsPath())
        {
            visible.AddEllipse(player.X - VisionRadius * sx, player.Y - VisionRadius * sy,
                VisionRadius * 2 * sx, VisionRadius * 2 * sy);
            using var fogRegion = new Region(bounds);
            fogRegion.Exclude(visible);
            using var fog = new SolidBrush(Color.FromArgb(220, 0, 4, 16));
            graphics.FillRegion(fog, fogRegion);
        }

        DrawBase(graphics, bounds, sx, sy);
        foreach (var drop in drops) DrawDrop(graphics, drop, bounds, sx, sy);
        foreach (var monster in monsters.Where(m => m.Alive && Distance(playerX, playerY, m.X, m.Y) <= VisionRadius))
        {
            if (monster.IsMedium && (monster.LaserCharge > 0 || monster.LaserFlash > 0))
                DrawMonsterLaser(graphics, monster, bounds, sx, sy);
            DrawMonster(graphics, monster, bounds, sx, sy);
        }
        if (Environment.TickCount64 < shotUntil)
            DrawLaserShot(graphics, bounds, sx, sy);
        DrawPlayer(graphics, player, sx, sy);
        if (hasWeapon) DrawHeldWeapon(graphics, player, sx, sy);
        graphics.Restore(sceneState);

        if (!paused && !gameOver && pointerInside && pointerPosition.Y >= 150 * sy)
            DrawFireReticle(graphics, pointerPosition, bounds);
        DrawHud(graphics, bounds, sx, sy);

        if (paused) DrawPauseShade(graphics, bounds);
        if (gameOver) DrawEndState(graphics, bounds);
    }

    private void DrawMonster(Graphics g, Monster monster, Rectangle bounds, float sx, float sy)
    {
        var p = ToScreen(monster.X, monster.Y, bounds, sx, sy);
        var sprite = monster.IsLarge || monster.IsMedium ? largeMonsterArtwork : smallMonsterArtwork;
        var spriteWidth = (monster.IsLarge ? 90 : monster.IsMedium ? 90 : 55) * sx;
        var spriteHeight = (monster.IsLarge ? 74 : monster.IsMedium ? 74 : 48) * sy;
        var spriteBounds = new RectangleF(p.X - spriteWidth / 2, p.Y - spriteHeight / 2, spriteWidth, spriteHeight);
        using (var glow = new SolidBrush(Color.FromArgb(monster.IsLarge ? 56 : 38, 47, 194, 255)))
            g.FillEllipse(glow, p.X - spriteWidth * 0.38F, p.Y - spriteHeight * 0.35F, spriteWidth * 0.76F, spriteHeight * 0.72F);
        var facingPlayerFromLeft = playerX < monster.X;
        var imageState = g.Save();
        if (facingPlayerFromLeft)
        {
            g.TranslateTransform(p.X * 2, 0);
            g.ScaleTransform(-1, 1);
        }
        g.DrawImage(sprite, spriteBounds);
        g.Restore(imageState);

        // The supplied six-eyed stalker artwork is the medium monster. Add
        // articulated, alternating legs over its lower silhouette so the walk
        // cycle remains visible instead of being hidden behind its sprite.
        if (monster.IsMedium)
            DrawStalkerLegs(g, spriteBounds, sx, sy, monster.WalkPhase, facingPlayerFromLeft);

        var barWidth = (monster.IsLarge ? 78 : monster.IsMedium ? 68 : 55) * sx;
        var barHeight = Math.Max(3, 5 * sy);
        var barX = p.X - barWidth / 2;
        var barY = p.Y - spriteHeight / 2 - barHeight - 5 * sy;
        using var back = new SolidBrush(Color.FromArgb(220, 28, 8, 20));
        using var fill = new SolidBrush(Color.FromArgb(255, 49, 83));
        using var barEdge = new Pen(Color.FromArgb(215, 233, 255), Math.Max(1, sx));
        g.FillRectangle(back, barX, barY, barWidth, barHeight);
        g.FillRectangle(fill, barX, barY, barWidth * monster.Health / monster.MaxHealth, barHeight);
        g.DrawRectangle(barEdge, Rectangle.Round(new RectangleF(barX, barY, barWidth, barHeight)));
    }

    private void DrawPlayer(Graphics g, PointF p, float sx, float sy)
    {
        var width = 20 * sx;
        var height = 40 * sy;
        using var glow = new SolidBrush(Color.FromArgb(78, 0, 190, 255));
        g.FillEllipse(glow, p.X - 8 * sx, p.Y - 5 * sy, 16 * sx, 10 * sy);
        var left = p.X - width / 2;
        var top = p.Y - height;
        var imageState = g.Save();
        if (!DisplayedFacingRight)
        {
            g.TranslateTransform(p.X * 2, 0);
            g.ScaleTransform(-1, 1);
        }

        // The upper body stays untouched. Each leg is a source-image cutout
        // rotated around its hip so the original armor remains crisp.
        const int hipLine = 438;
        var sourceHeight = playerArtwork.Height;
        var sourceWidth = playerArtwork.Width;
        var scaleX = width / sourceWidth;
        var scaleY = height / sourceHeight;
        var upperBody = new Rectangle(0, 0, sourceWidth, hipLine + 8);
        var upperDestination = new RectangleF(left, top, width, upperBody.Height * scaleY);
        g.DrawImage(playerArtwork, upperDestination, upperBody, GraphicsUnit.Pixel);

        var swing = MathF.Sin(playerWalkPhase) * playerWalkBlend;
        var legAngle = swing * 12F;
        var leftLeg = new Rectangle(62, hipLine, 152, sourceHeight - hipLine);
        var rightLeg = new Rectangle(183, hipLine, 170, sourceHeight - hipLine);
        var leftHip = new PointF(left + 145 * scaleX, top + (hipLine + 3) * scaleY);
        var rightHip = new PointF(left + 245 * scaleX, top + (hipLine + 3) * scaleY);

        if (swing >= 0)
        {
            DrawPlayerLeg(g, left, top, scaleX, scaleY, leftLeg, leftHip, -legAngle);
            DrawPlayerLeg(g, left, top, scaleX, scaleY, rightLeg, rightHip, legAngle);
        }
        else
        {
            DrawPlayerLeg(g, left, top, scaleX, scaleY, rightLeg, rightHip, legAngle);
            DrawPlayerLeg(g, left, top, scaleX, scaleY, leftLeg, leftHip, -legAngle);
        }
        g.Restore(imageState);
    }

    private void DrawPlayerLeg(Graphics g, float spriteLeft, float spriteTop, float scaleX, float scaleY,
        Rectangle source, PointF hip, float angle)
    {
        var destination = new RectangleF(spriteLeft + source.X * scaleX,
            spriteTop + source.Y * scaleY,
            source.Width * scaleX, source.Height * scaleY);
        var state = g.Save();
        g.TranslateTransform(hip.X, hip.Y);
        g.RotateTransform(angle);
        g.TranslateTransform(-hip.X, -hip.Y);
        g.DrawImage(playerArtwork, destination, source, GraphicsUnit.Pixel);
        g.Restore(state);
    }

    private static void DrawStalkerLegs(Graphics g, RectangleF body, float sx, float sy, float phase, bool facingLeft)
    {
        var direction = facingLeft ? -1F : 1F;
        var center = new PointF(body.Left + body.Width * 0.51F, body.Top + body.Height * 0.22F);
        using var shadow = new Pen(Color.FromArgb(245, 12, 24, 42), Math.Max(3, 7 * sx)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var armor = new Pen(Color.FromArgb(250, 71, 119, 155), Math.Max(2, 4.5F * sx)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var edge = new Pen(Color.FromArgb(225, 38, 202, 237), Math.Max(1, 1.4F * sx)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var joints = new SolidBrush(Color.FromArgb(255, 66, 171, 207));
        for (var i = 0; i < 2; i++)
        {
            var swing = MathF.Sin(phase + i * MathF.PI) * 8F;
            foreach (var side in new[] { -1F, 1F })
            {
                var hip = new PointF(center.X + side * (7 + i * 9) * sx, center.Y + (i * 4) * sy);
                var knee = new PointF(center.X + side * (17 + i * 10) * sx + swing * sx * direction,
                    body.Top + body.Height * (0.30F + i * 0.06F));
                var foot = new PointF(center.X + side * (22 + i * 12) * sx - swing * 0.60F * sx * direction,
                    body.Top + body.Height * 0.46F + Math.Max(0, swing) * sy * 0.18F);
                g.DrawLine(shadow, hip, knee);
                g.DrawLine(armor, hip, knee);
                g.DrawLine(edge, hip, knee);
                g.DrawLine(shadow, knee, foot);
                g.DrawLine(armor, knee, foot);
                g.DrawLine(edge, knee, foot);
                g.FillEllipse(joints, knee.X - 2.2F * sx, knee.Y - 2.2F * sy, 4.4F * sx, 4.4F * sy);
            }
        }
    }

    private static void DrawMonsterLaser(Graphics g, Monster monster, Rectangle bounds, float sx, float sy)
    {
        var from = ToScreen(monster.LaserOrigin.X, monster.LaserOrigin.Y, bounds, sx, sy);
        var to = ToScreen(monster.LaserTarget.X, monster.LaserTarget.Y, bounds, sx, sy);
        if (monster.LaserCharge > 0)
        {
            var pulse = 0.45F + 0.35F * MathF.Sin(Environment.TickCount64 / 75F);
            using var aim = new Pen(Color.FromArgb((int)(155 * pulse), 255, 70, 130), Math.Max(1, 1.4F * sx)) { DashPattern = [4, 4] };
            using var lockRing = new Pen(Color.FromArgb(220, 255, 88, 145), Math.Max(1, sx));
            using var eyeGlow = new SolidBrush(Color.FromArgb((int)(150 + 100 * pulse), 255, 40, 130));
            g.FillEllipse(eyeGlow, from.X - 5 * sx, from.Y - 5 * sy, 10 * sx, 10 * sy);
            g.DrawLine(aim, from, to);
            var size = (11 + 3 * MathF.Sin(Environment.TickCount64 / 55F)) * sx;
            g.DrawEllipse(lockRing, to.X - size, to.Y - size, size * 2, size * 2);
            g.DrawLine(lockRing, to.X - size * 1.5F, to.Y, to.X - size * 0.65F, to.Y);
            g.DrawLine(lockRing, to.X + size * 0.65F, to.Y, to.X + size * 1.5F, to.Y);
        }
        else
        {
            var alpha = (int)(255 * Math.Clamp(monster.LaserFlash / 0.24F, 0F, 1F));
            using var aura = new Pen(Color.FromArgb(alpha / 4, 255, 48, 112), Math.Max(8, 13 * sx));
            using var core = new Pen(Color.FromArgb(alpha, 255, 65, 118), Math.Max(2, 4 * sx));
            using var hot = new Pen(Color.FromArgb(alpha, 255, 235, 248), Math.Max(1, 1.4F * sx));
            var beamDx = to.X - from.X;
            var beamDy = to.Y - from.Y;
            var beamLength = Math.Max(1, MathF.Sqrt(beamDx * beamDx + beamDy * beamDy));
            var normalX = -beamDy / beamLength;
            var normalY = beamDx / beamLength;
            foreach (var eyeOffset in new[] { -3F, 0F, 3F })
            {
                var eyeStart = new PointF(from.X + normalX * eyeOffset * sx, from.Y + normalY * eyeOffset * sy);
                g.DrawLine(aura, eyeStart, to);
                g.DrawLine(core, eyeStart, to);
                if (eyeOffset == 0) g.DrawLine(hot, eyeStart, to);
            }
            var impact = 10 * sx * (1.1F - monster.LaserFlash / 0.24F);
            using var impactPen = new Pen(Color.FromArgb(alpha, 93, 239, 255), Math.Max(1, 2 * sx));
            g.DrawEllipse(impactPen, to.X - impact, to.Y - impact, impact * 2, impact * 2);
        }
    }

    private bool DisplayedFacingRight => Environment.TickCount64 < aimFacingUntil ? aimFacingRight : facingRight;

    private float GetAimAngleDegrees() => DisplayedFacingRight ? 0 : 180;

    private PointF GetWeaponMuzzleWorld()
    {
        return new PointF(playerX + (DisplayedFacingRight ? 18 : -18), playerY - 21);
    }

    private void DrawHeldWeapon(Graphics g, PointF player, float sx, float sy)
    {
        var (artwork, length, thickness, vertical) = GetWeaponVisual(weaponName);
        var scale = Math.Min(sx, sy);
        var direction = DisplayedFacingRight ? 1F : -1F;
        var grip = new PointF(player.X + direction * 2 * sx, player.Y - 21 * sy);
        var firing = Environment.TickCount64 < shotUntil;

        if (GetAttackStyle(weaponName) == AttackStyle.DualPistols)
        {
            var center = new PointF(grip.X + direction * length * scale * 0.48F, grip.Y);
            DrawWeaponSprite(g, artwork, new PointF(center.X, center.Y - 3 * scale), length, thickness, false, DisplayedFacingRight, scale, firing);
            DrawWeaponSprite(g, artwork, new PointF(center.X, center.Y + 3 * scale), length, thickness, false, DisplayedFacingRight, scale, firing);
            return;
        }

        var weaponCenter = new PointF(grip.X + direction * length * scale * 0.48F, grip.Y);
        DrawWeaponSprite(g, artwork, weaponCenter, length, thickness, vertical, DisplayedFacingRight, scale, firing && GetAttackStyle(weaponName) != AttackStyle.Sword);
    }

    private (Image Artwork, float Length, float Thickness, bool Vertical) GetWeaponVisual(string name) => name switch
    {
        PistolsName => (pistolArtwork, 16F, 10F, false),
        RifleName or "Rifle IRIS" => (rifleArtwork, 23F, 10F, true),
        RifleTwoName => (rifleTwoArtwork, 24F, 11F, true),
        HeavyWeaponName => (heavyWeaponArtwork, 27F, 13F, true),
        SwordName => (swordArtwork, 22F, 8F, true),
        _ => (rifleArtwork, 23F, 10F, true)
    };

    private static AttackStyle GetAttackStyle(string name) => name switch
    {
        PistolsName => AttackStyle.DualPistols,
        RifleTwoName => AttackStyle.PulseBurst,
        HeavyWeaponName => AttackStyle.HeavyBlast,
        SwordName => AttackStyle.Sword,
        _ => AttackStyle.RifleBeam
    };

    private static void DrawWeaponSprite(Graphics g, Image artwork, PointF center, float length, float thickness,
        bool vertical, bool facingRight, float scale, bool muzzleFlash)
    {
        var width = length * scale;
        var height = thickness * scale;
        var state = g.Save();
        g.TranslateTransform(center.X, center.Y);
        g.RotateTransform(vertical ? (facingRight ? 90F : -90F) : (facingRight ? 0F : 180F));
        var destination = vertical
            ? new RectangleF(-height / 2, -width / 2, height, width)
            : new RectangleF(-width / 2, -height / 2, width, height);
        g.DrawImage(artwork, destination);
        if (muzzleFlash)
        {
            using var glow = new SolidBrush(Color.FromArgb(165, 31, 226, 255));
            using var core = new SolidBrush(Color.FromArgb(245, 224, 255, 255));
            var flashPoint = vertical ? new PointF(0, -width / 2) : new PointF(width / 2, 0);
            var radius = Math.Max(2, height * 0.52F);
            g.FillEllipse(glow, flashPoint.X - radius, flashPoint.Y - radius, radius * 2, radius * 2);
            g.FillEllipse(core, flashPoint.X - radius * 0.45F, flashPoint.Y - radius * 0.45F, radius * 0.9F, radius * 0.9F);
        }
        g.Restore(state);
    }

    private void DrawFireReticle(Graphics g, Point position, Rectangle bounds)
    {
        var world = ScreenToWorld(position);
        var targetable = hasWeapon && monsters.Any(m => m.Alive && Distance(m.X, m.Y, world.X, world.Y) <= (m.IsLarge ? 64 : 42)
            && Distance(playerX, playerY, m.X, m.Y) <= VisionRadius);
        var color = targetable ? Color.FromArgb(91, 255, 178) : Color.FromArgb(73, 226, 255);
        var x = bounds.Left + position.X;
        var y = bounds.Top + position.Y;
        var scale = Math.Max(0.75F, Math.Min(bounds.Width / WorldWidth, bounds.Height / WorldHeight));
        using var glow = new Pen(Color.FromArgb(72, color), 6 * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var ring = new Pen(Color.FromArgb(225, color), 1.4F * scale);
        using var fine = new Pen(Color.FromArgb(235, 214, 250, 255), 1 * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var dot = new SolidBrush(color);
        var radius = 14 * scale;
        g.DrawEllipse(glow, x - radius, y - radius, radius * 2, radius * 2);
        g.DrawEllipse(ring, x - radius, y - radius, radius * 2, radius * 2);
        foreach (var angle in new[] { 0F, 90F, 180F, 270F })
        {
            var radians = angle * MathF.PI / 180F;
            var inner = radius + 3 * scale;
            var outer = radius + 8 * scale;
            g.DrawLine(ring, x + MathF.Cos(radians) * inner, y + MathF.Sin(radians) * inner,
                x + MathF.Cos(radians) * outer, y + MathF.Sin(radians) * outer);
        }
        g.DrawLine(fine, x - 4 * scale, y, x + 4 * scale, y);
        g.DrawLine(fine, x, y - 4 * scale, x, y + 4 * scale);
        g.FillEllipse(dot, x - 1.3F * scale, y - 1.3F * scale, 2.6F * scale, 2.6F * scale);
        if (targetable) g.DrawEllipse(ring, x - radius - 4 * scale, y - radius - 4 * scale, (radius + 4 * scale) * 2, (radius + 4 * scale) * 2);
    }

    private void DrawLaserShot(Graphics g, Rectangle bounds, float sx, float sy)
    {
        var from = ToScreen(shotOrigin.X, shotOrigin.Y, bounds, sx, sy);
        var to = ToScreen(shotTarget.X, shotTarget.Y, bounds, sx, sy);
        var fade = Math.Clamp((shotUntil - Environment.TickCount64) / 250F, 0.2F, 1F);
        var width = Math.Max(1, Math.Min(sx, sy));
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var distance = Math.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        var nx = -dy / distance;
        var ny = dx / distance;

        switch (lastAttackStyle)
        {
            case AttackStyle.DualPistols:
                DrawEnergyBeam(g, new PointF(from.X + nx * 4 * width, from.Y + ny * 4 * width),
                    new PointF(to.X + nx * 2 * width, to.Y + ny * 2 * width), fade, width * 0.7F);
                DrawEnergyBeam(g, new PointF(from.X - nx * 4 * width, from.Y - ny * 4 * width),
                    new PointF(to.X - nx * 2 * width, to.Y - ny * 2 * width), fade, width * 0.7F);
                DrawEnergyImpact(g, to, fade, width, 15);
                break;
            case AttackStyle.PulseBurst:
                foreach (var offset in new[] { -9F, 0F, 9F })
                    DrawEnergyBeam(g, new PointF(from.X + nx * offset * width, from.Y + ny * offset * width),
                        new PointF(to.X + nx * offset * 0.35F * width, to.Y + ny * offset * 0.35F * width), fade, offset == 0 ? width : width * 0.55F);
                DrawEnergyImpact(g, to, fade, width, 20);
                break;
            case AttackStyle.HeavyBlast:
                DrawEnergyBeam(g, from, to, fade, width * 2.4F);
                DrawEnergyImpact(g, to, fade, width, 34);
                using (var ringGlow = new Pen(Color.FromArgb((int)(95 * fade), 51, 229, 255), Math.Max(3, 5 * width)))
                    g.DrawEllipse(ringGlow, to.X - 18 * width, to.Y - 18 * width, 36 * width, 36 * width);
                break;
            case AttackStyle.Sword:
                var slashLength = 36 * width;
                var slashStart = new PointF(to.X - nx * slashLength / 2, to.Y - ny * slashLength / 2);
                var slashEnd = new PointF(to.X + nx * slashLength / 2, to.Y + ny * slashLength / 2);
                DrawEnergyBeam(g, slashStart, slashEnd, fade, width * 2.2F);
                var arc = new RectangleF(to.X - 24 * width, to.Y - 24 * width, 48 * width, 48 * width);
                using (var arcGlow = new Pen(Color.FromArgb((int)(80 * fade), 0, 197, 255), Math.Max(7, 10 * width)))
                using (var arcCore = new Pen(Color.FromArgb((int)(230 * fade), 159, 248, 255), Math.Max(1.5F, 2.5F * width)))
                {
                    var start = DisplayedFacingRight ? 215F : 35F;
                    g.DrawArc(arcGlow, arc, start, 110F);
                    g.DrawArc(arcCore, arc, start, 110F);
                }
                DrawEnergyImpact(g, to, fade, width, 16);
                break;
            default:
                DrawEnergyBeam(g, from, to, fade, width);
                DrawEnergyImpact(g, to, fade, width, 20);
                break;
        }
    }

    private static void DrawEnergyBeam(Graphics g, PointF from, PointF to, float fade, float width)
    {
        using var glow = new Pen(Color.FromArgb((int)(68 * fade), 30, 225, 255), Math.Max(5, 9 * width)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var beam = new Pen(Color.FromArgb((int)(188 * fade), 36, 215, 255), Math.Max(2, 3.2F * width)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var core = new Pen(Color.FromArgb((int)(245 * fade), 221, 255, 255), Math.Max(1, 1.2F * width)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(glow, from, to);
        g.DrawLine(beam, from, to);
        g.DrawLine(core, from, to);
    }

    private static void DrawEnergyImpact(Graphics g, PointF point, float fade, float width, float size)
    {
        var impactSize = size * width;
        using var impactGlow = new SolidBrush(Color.FromArgb((int)(100 * fade), 50, 231, 255));
        using var impactEdge = new Pen(Color.FromArgb((int)(230 * fade), 190, 250, 255), Math.Max(1, width));
        g.FillEllipse(impactGlow, point.X - impactSize / 2, point.Y - impactSize / 2, impactSize, impactSize);
        g.DrawEllipse(impactEdge, point.X - impactSize * 0.28F, point.Y - impactSize * 0.28F, impactSize * 0.56F, impactSize * 0.56F);
    }

    private static void DrawRifle(Graphics g, PointF grip, float scale, float angleDegrees, bool muzzleFlash)
    {
        var state = g.Save();
        g.TranslateTransform(grip.X, grip.Y);
        g.RotateTransform(angleDegrees);
        g.ScaleTransform(scale, scale);
        using var outerGlow = new Pen(Color.FromArgb(65, 0, 211, 255), 10) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var silhouette = new SolidBrush(Color.FromArgb(255, 8, 20, 35));
        using var metal = new LinearGradientBrush(new RectangleF(-25, -10, 58, 23), Color.FromArgb(220, 86, 116, 143), Color.FromArgb(255, 18, 37, 62), 90F);
        using var steel = new Pen(Color.FromArgb(235, 130, 193, 220), 1.2F);
        using var cyan = new Pen(Color.FromArgb(245, 56, 222, 255), 2.2F);
        using var core = new Pen(Color.FromArgb(255, 190, 250, 255), 1.1F);
        using var gripFill = new SolidBrush(Color.FromArgb(255, 12, 28, 48));
        using var flash = new SolidBrush(Color.FromArgb(220, 191, 250, 255));

        g.DrawLine(outerGlow, -11, 0, 30, 0);
        PointF[] profile = [new(-25, -3), new(-19, -7), new(-8, -6), new(-3, -9), new(12, -8), new(16, -5), new(29, -4), new(31, -2), new(31, 3), new(15, 4), new(10, 8), new(-2, 7), new(-7, 4), new(-19, 4)];
        using (var body = new GraphicsPath())
        {
            body.AddPolygon(profile);
            g.FillPath(silhouette, body);
            g.FillPath(metal, body);
            g.DrawPath(steel, body);
        }
        PointF[] handle = [new(-4, 5), new(5, 5), new(8, 16), new(3, 18), new(-1, 14)];
        using (var handlePath = new GraphicsPath())
        {
            handlePath.AddPolygon(handle);
            g.FillPath(gripFill, handlePath);
            g.DrawPath(steel, handlePath);
        }
        g.DrawLine(outerGlow, 10, 0, 29, 0);
        g.DrawLine(cyan, -4, -1, 16, -1);
        g.DrawLine(core, 1, 1, 13, 1);
        g.DrawLine(steel, -17, -4, -9, -4);
        g.DrawLine(cyan, 19, -2, 28, -2);
        g.DrawLine(steel, 27, -3, 27, 3);
        if (muzzleFlash)
        {
            using var flashGlow = new SolidBrush(Color.FromArgb(110, 52, 224, 255));
            g.FillEllipse(flashGlow, 27, -7, 15, 14);
            g.FillEllipse(flash, 29, -3, 6, 6);
            g.DrawLine(core, 31, 0, 38, 0);
        }
        g.Restore(state);
    }

    private void DrawDrop(Graphics g, Drop drop, Rectangle bounds, float sx, float sy)
    {
        var p = ToScreen(drop.X, drop.Y, bounds, sx, sy);
        if (drop.Kind == DropKind.Weapon)
        {
            var (artwork, length, thickness, vertical) = GetWeaponVisual(drop.Name);
            var scale = Math.Min(sx, sy) * 0.9F;
            var weaponLength = length * scale;
            using (var weaponGlow = new SolidBrush(Color.FromArgb(62, 0, 207, 255)))
                g.FillEllipse(weaponGlow, p.X - weaponLength * 0.62F, p.Y - thickness * scale, weaponLength * 1.24F, thickness * scale * 2);
            if (GetAttackStyle(drop.Name) == AttackStyle.DualPistols)
            {
                DrawWeaponSprite(g, artwork, new PointF(p.X, p.Y - 2.5F * scale), length * 0.85F, thickness * 0.85F, false, true, scale, false);
                DrawWeaponSprite(g, artwork, new PointF(p.X, p.Y + 2.5F * scale), length * 0.85F, thickness * 0.85F, false, true, scale, false);
            }
            else DrawWeaponSprite(g, artwork, p, length, thickness, vertical, true, scale, false);
            return;
        }
        if (drop.Kind == DropKind.Experience)
        {
            var size = 16 * Math.Min(sx, sy);
            var orb = new RectangleF(p.X - size / 2, p.Y - size / 2, size, size);
            using var experienceGlow = new SolidBrush(Color.FromArgb(95, 60, 244, 255));
            using var fill = new LinearGradientBrush(orb, Color.FromArgb(240, 179, 255, 255), Color.FromArgb(255, 0, 185, 255), 45F);
            using var edge = new Pen(Color.FromArgb(230, 155, 248, 255), Math.Max(1, 1.5F * sx));
            using var font = new Font("Segoe UI", Math.Max(6, 8 * sy), FontStyle.Bold);
            using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.FillEllipse(experienceGlow, p.X - size * 0.8F, p.Y - size * 0.8F, size * 1.6F, size * 1.6F);
            g.FillEllipse(fill, orb);
            g.DrawEllipse(edge, orb);
            g.DrawString("XP", font, Brushes.White, orb, centered);
            using var amountFont = new Font("Segoe UI", Math.Max(7, 9 * sy), FontStyle.Bold);
            g.DrawString($"+{drop.Amount}", amountFont, Brushes.White, p.X + size * 0.55F, p.Y - size * 0.75F);
            return;
        }
        var (sprite, width, height, glowColor) = drop.Kind switch
        {
            DropKind.Coin => (coinArtwork, 27F, 27F, Color.FromArgb(90, 255, 188, 47)),
            _ => (keyArtwork, 28F, 34F, Color.FromArgb(95, 61, 219, 255))
        };
        var screenWidth = width * sx;
        var screenHeight = height * sy;
        using var glow = new SolidBrush(glowColor);
        g.FillEllipse(glow, p.X - screenWidth * 0.55F, p.Y - screenHeight * 0.48F, screenWidth * 1.1F, screenHeight * 0.95F);
        g.DrawImage(sprite, new RectangleF(p.X - screenWidth / 2, p.Y - screenHeight / 2, screenWidth, screenHeight));
    }

    private void DrawBase(Graphics g, Rectangle bounds, float sx, float sy)
    {
        var p = ToScreen(730, 414, bounds, sx, sy);
        using var glow = new Pen(Color.FromArgb(hasKey ? 155 : 80, 0, 220, 255), Math.Max(7, 12 * sx));
        using var border = new Pen(hasKey ? Color.FromArgb(156, 255, 246) : Color.FromArgb(75, 188, 238), Math.Max(2, 3 * sx));
        g.DrawEllipse(glow, p.X - 72 * sx, p.Y - 62 * sy, 144 * sx, 124 * sy);
        g.DrawEllipse(border, p.X - 72 * sx, p.Y - 62 * sy, 144 * sx, 124 * sy);
        if (baseOpen)
        {
            using var openingGlow = new SolidBrush(Color.FromArgb(205, 15, 171, 255));
            using var openingCore = new SolidBrush(Color.FromArgb(240, 179, 246, 255));
            g.FillEllipse(openingGlow, p.X - 29 * sx, p.Y - 41 * sy, 58 * sx, 82 * sy);
            g.FillEllipse(openingCore, p.X - 13 * sx, p.Y - 28 * sy, 26 * sx, 56 * sy);
        }
    }

    private void DrawHud(Graphics g, Rectangle bounds, float sx, float sy)
    {
        var hudHeight = 150 * sy;
        g.DrawImage(hudArtwork, new Rectangle(0, 0, bounds.Width, (int)MathF.Ceiling(hudHeight)));

        // Keep the supplied HUD artwork intact and replace only its changing values.
        FillHudSlot(g, 131, 53, 213, 7, Color.FromArgb(8, 30, 48), sx, sy);
        FillHudSlot(g, 132, 54, 211 * health / 100F, 5, Color.FromArgb(238, 67, 82), sx, sy);
        FillHudSlot(g, 131, 82, 213, 7, Color.FromArgb(8, 30, 48), sx, sy);
        FillHudSlot(g, 132, 83, 211 * energy / 100F, 5, Color.FromArgb(43, 205, 245), sx, sy);

        FillHudSlot(g, 128, 61, 220, 21, Color.FromArgb(5, 24, 43), sx, sy);
        FillHudSlot(g, 127, 91, 222, 21, Color.FromArgb(6, 25, 44), sx, sy);
        FillHudSlot(g, 127, 115, 222, 17, Color.FromArgb(6, 25, 44), sx, sy);
        FillHudSlot(g, 385, 31, 224, 52, Color.FromArgb(12, 46, 72), sx, sy);
        FillHudSlot(g, 790, 41, 135, 34, Color.FromArgb(5, 29, 50), sx, sy);
        // Remove the standalone gold square; both resource counts live in the adjoining panel.
        FillHudSlot(g, 942, 22, 149, 79, Color.FromArgb(3, 19, 39), sx, sy);
        // Clear the duplicate coin counter; keep and move the key counter into its place.
        FillHudSlot(g, 1104, 30, 245, 54, Color.FromArgb(5, 25, 43), sx, sy);
        FillHudSlot(g, 1111, 84, 228, 28, Color.FromArgb(5, 25, 43), sx, sy);

        using var statFont = new Font("Segoe UI", Math.Max(9, 16 * sy), FontStyle.Bold);
        using var detailFont = new Font("Segoe UI", Math.Max(8, 15 * sy), FontStyle.Bold);
        using var statusFont = new Font("Segoe UI", Math.Max(7, 12 * sy), FontStyle.Regular);
        var mapName = locationName switch
        {
            "Bosque de Cristal" => "BOSQUE\nDE CRISTAL",
            "Zona de Interferencia" => "ZONA DE\nINTERFERENCIA",
            "Punto de Extracción" => "PUNTO DE\nEXTRACCIÓN",
            _ => locationName.ToUpperInvariant()
        };
        var zoneBounds = new RectangleF(393 * sx, 28 * sy, 209 * sx, 59 * sy);
        using var zoneFont = CreateFittedFont(g, mapName, zoneBounds.Width - 20 * sx, Math.Max(10, 18 * sy), Math.Max(7, 8 * sy));
        using var timeFont = new Font("Segoe UI", Math.Max(15, 27 * sy), FontStyle.Bold);
        using var countFont = new Font("Segoe UI", Math.Max(11, 19 * sy), FontStyle.Bold);
        using var killFont = new Font("Segoe UI", Math.Max(10, 17 * sy), FontStyle.Bold);
        using var white = new SolidBrush(Color.FromArgb(239, 247, 255));
        using var cyan = new SolidBrush(Color.FromArgb(102, 224, 255));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

        g.DrawString($"♥ {health}/100   ⚡ {energy}/100", statFont, white, new RectangleF(132 * sx, 60 * sy, 214 * sx, 23 * sy), centered);
        g.DrawString($"{weaponName} · {GetCellName()}", detailFont, white, new RectangleF(131 * sx, 90 * sy, 216 * sx, 22 * sy), centered);
        g.DrawString(statusMessage, statusFont, white, new RectangleF(131 * sx, 114 * sy, 216 * sx, 18 * sy), centered);
        using var zoneCentered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None };
        var clipState = g.Save();
        g.SetClip(zoneBounds);
        g.DrawString(mapName, zoneFont, cyan, zoneBounds, zoneCentered);
        g.Restore(clipState);
        var elapsed = TimeSpan.FromSeconds(MissionElapsedSeconds);
        g.DrawString($"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}", timeFont, cyan, new RectangleF(793 * sx, 40 * sy, 130 * sx, 35 * sy), centered);
        g.DrawImage(hudArtwork, new RectangleF(1111 * sx, 32 * sy, 52 * sx, 51 * sy),
            new Rectangle(960, 31, 55, 56), GraphicsUnit.Pixel);
        g.DrawString($"× {coins}", countFont, white, new RectangleF(1162 * sx, 39 * sy, 75 * sx, 29 * sy), centered);
        g.DrawImage(hudArtwork, new RectangleF(1244 * sx, 35 * sy, 29 * sx, 31 * sy),
            new Rectangle(1230, 33, 29, 31), GraphicsUnit.Pixel);
        g.DrawString($"× {(hasKey ? 1 : 0)}", countFont, white, new RectangleF(1274 * sx, 39 * sy, 68 * sx, 29 * sy), centered);
        g.DrawString($"BAJAS {kills}", killFont, white, new RectangleF(1112 * sx, 84 * sy, 147 * sx, 27 * sy), centered);
        DrawHudStar(g, 1272 * sx, 97 * sy, Math.Min(sx, sy));
        g.DrawString($"× {stars}", killFont, white, new RectangleF(1285 * sx, 84 * sy, 52 * sx, 27 * sy), centered);
    }

    private static void FillHudSlot(Graphics g, float x, float y, float width, float height, Color color, float sx, float sy)
    {
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, x * sx, y * sy, width * sx, height * sy);
    }

    private static Font CreateFittedFont(Graphics g, string text, float maxWidth, float preferredSize, float minSize)
    {
        var size = preferredSize;
        while (size > minSize)
        {
            var font = new Font("Segoe UI", size, FontStyle.Bold);
            if (g.MeasureString(text, font).Width <= maxWidth) return font;
            font.Dispose();
            size -= 0.5F;
        }
        return new Font("Segoe UI", minSize, FontStyle.Bold);
    }

    private static void DrawHudStar(Graphics g, float cx, float cy, float scale)
    {
        var points = new PointF[10];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = -MathF.PI / 2 + i * MathF.PI / 5;
            var radius = (i % 2 == 0 ? 8F : 3.8F) * scale;
            points[i] = new PointF(cx + MathF.Cos(angle) * radius, cy + MathF.Sin(angle) * radius);
        }
        using var fill = new SolidBrush(Color.FromArgb(255, 255, 197, 66));
        using var edge = new Pen(Color.FromArgb(255, 255, 232, 142), Math.Max(1, scale));
        g.FillPolygon(fill, points);
        g.DrawPolygon(edge, points);
    }

    private void DrawPauseShade(Graphics g, Rectangle bounds)
    {
        using var shade = new SolidBrush(Color.FromArgb(115, 0, 3, 14));
        g.FillRectangle(shade, bounds);
        using var font = new Font("Segoe UI", 13, FontStyle.Bold);
        var text = "JUEGO EN PAUSA";
        var size = g.MeasureString(text, font);
        using var brush = new SolidBrush(Color.White);
        g.DrawString(text, font, brush, (bounds.Width - size.Width) / 2, bounds.Height - 54);
    }

    private void DrawEndState(Graphics g, Rectangle bounds)
    {
        if (health <= 0)
        {
            using (var deathShade = new SolidBrush(Color.FromArgb(205, 0, 5, 19)))
                g.FillRectangle(deathShade, bounds);

            var panelWorld = DeathPanelBounds();
            var sx = bounds.Width / WorldWidth;
            var sy = bounds.Height / WorldHeight;
            var panelScreen = new RectangleF(panelWorld.X * sx, panelWorld.Y * sy,
                panelWorld.Width * sx, panelWorld.Height * sy);
            g.DrawImage(gameOverArtwork, panelScreen);
            DrawDeathTitle(g, panelScreen);
            return;
        }

        if (baseOpen)
        {
            DrawMissionComplete(g, bounds, missionCompleteArtwork);
            return;
        }

        using var shade = new SolidBrush(Color.FromArgb(220, 1, 7, 20));
        g.FillRectangle(shade, bounds);
        using var title = new Font("Segoe UI", Math.Max(18, bounds.Width / 30F), FontStyle.Bold);
        using var body = new Font("Segoe UI", Math.Max(10, bounds.Width / 75F), FontStyle.Regular);
        using var cyan = new SolidBrush(Neon);
        using var white = new SolidBrush(Color.White);
        var heading = "MISIÓN FALLIDA";
        var headingSize = g.MeasureString(heading, title);
        g.DrawString(heading, title, cyan, (bounds.Width - headingSize.Width) / 2, bounds.Height * 0.38F);
        var detail = "Presiona R para volver a intentarlo";
        var detailSize = g.MeasureString(detail, body);
        g.DrawString(detail, body, white, (bounds.Width - detailSize.Width) / 2, bounds.Height * 0.49F);
        var menu = "ESC · Volver al menú";
        var menuSize = g.MeasureString(menu, body);
        var menuY = bounds.Height * 0.57F;
        g.DrawString(menu, body, white, (bounds.Width - menuSize.Width) / 2, menuY);
        var buttonY = bounds.Height * 0.64F;
        var buttonWidth = bounds.Width * 0.25F;
        var buttonHeight = bounds.Height * 0.09F;
        var firstButton = new RectangleF(bounds.Width * 0.23F, buttonY, buttonWidth, buttonHeight);
        var secondButton = new RectangleF(bounds.Width * 0.52F, buttonY, buttonWidth, buttonHeight);
        DrawEndButton(g, firstButton, "Reintentar (R)", sx: bounds.Width / WorldWidth);
        DrawEndButton(g, secondButton, "Volver al menú", sx: bounds.Width / WorldWidth);
    }

    private static void DrawMissionComplete(Graphics g, Rectangle bounds, Image artwork)
    {
        using var shade = new SolidBrush(Color.FromArgb(185, 0, 5, 13));
        g.FillRectangle(shade, bounds);
        var panel = MissionPanelScreenBounds(bounds);
        g.DrawImage(artwork, panel);

        // Match the game economy: the blue gem in the supplied art represents EXP,
        // and its purple star is shown as the account's yellow star.
        var sx = panel.Width / artwork.Width;
        var sy = panel.Height / artwork.Height;
        var expIcon = new RectangleF(panel.Left + 837 * sx, panel.Top + 520 * sy, 90 * sx, 98 * sy);
        var starIcon = new RectangleF(panel.Left + 1086 * sx, panel.Top + 520 * sy, 92 * sx, 98 * sy);
        using var iconBackdrop = new SolidBrush(Color.FromArgb(0, 10, 13));
        using var expFill = new SolidBrush(Color.FromArgb(42, 205, 255));
        using var expInk = new SolidBrush(Color.FromArgb(0, 35, 62));
        using var starBrush = new SolidBrush(Color.FromArgb(255, 205, 43));
        using var starFont = new Font("Segoe UI Symbol", Math.Max(14, 76 * Math.Min(sx, sy)), FontStyle.Bold);
        using var xpFont = new Font("Segoe UI", Math.Max(6, 23 * Math.Min(sx, sy)), FontStyle.Bold);
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.FillEllipse(iconBackdrop, expIcon);
        g.FillEllipse(expFill, RectangleF.Inflate(expIcon, -24 * sx, -24 * sy));
        g.DrawString("XP", xpFont, expInk, expIcon, centered);
        g.FillEllipse(iconBackdrop, starIcon);
        g.DrawString("★", starFont, starBrush, starIcon, centered);
    }

    private static RectangleF MissionPanelScreenBounds(Rectangle bounds)
    {
        const float aspectRatio = 1672F / 941F;
        var width = Math.Min(bounds.Width * 0.54F, bounds.Height * 0.56F * aspectRatio);
        var height = width / aspectRatio;
        return new RectangleF((bounds.Width - width) / 2F, (bounds.Height - height) / 2F, width, height);
    }

    private RectangleF MissionPanelWorldBounds()
    {
        var viewport = battlefield.ClientSize;
        var screen = MissionPanelScreenBounds(new Rectangle(Point.Empty, viewport));
        var scaleX = WorldWidth / Math.Max(1, viewport.Width);
        var scaleY = WorldHeight / Math.Max(1, viewport.Height);
        return new RectangleF(screen.Left * scaleX, screen.Top * scaleY, screen.Width * scaleX, screen.Height * scaleY);
    }

    private static void DrawEndButton(Graphics g, RectangleF bounds, string label, float sx)
    {
        using var fill = new SolidBrush(Color.FromArgb(225, 5, 39, 82));
        using var border = new Pen(Neon, Math.Max(1.2F, 1.5F * sx));
        using var font = new Font("Segoe UI", Math.Max(8, 8.3F * sx), FontStyle.Bold);
        using var text = new SolidBrush(Color.White);
        g.FillRectangle(fill, bounds);
        g.DrawRectangle(border, Rectangle.Round(bounds));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, font, text, bounds, centered);
    }

    private void HandleSurfaceClick(Point point)
    {
        if (gameOver)
        {
            var uiPosition = ScreenToLayoutWorld(point);
            if (health <= 0)
            {
                if (EndButtonBounds(false).Contains(uiPosition.X, uiPosition.Y)) Restart();
                else if (EndButtonBounds(true).Contains(uiPosition.X, uiPosition.Y)) Close();
            }
            else
            {
                if (EndButtonBounds(false).Contains(uiPosition.X, uiPosition.Y)) NextLevelRequested?.Invoke(this, EventArgs.Empty);
            }
            return;
        }
        var uiPoint = ScreenToLayoutWorld(point);
        if (uiPoint.Y < 126 && uiPoint.X is >= 637 and <= 750)
        {
            TogglePause();
            return;
        }
        var world = ScreenToWorld(point);
        if (Distance(world.X, world.Y, 730, 414) <= 88)
        {
            InteractBase();
            battlefield.Invalidate();
            return;
        }
        FireAt(point);
    }

    private PointF ScreenToWorld(Point screenPoint)
    {
        var camera = GetCameraOrigin();
        return new PointF(
            camera.X + screenPoint.X * WorldWidth / Math.Max(1, battlefield.ClientSize.Width * CameraZoom),
            camera.Y + screenPoint.Y * WorldHeight / Math.Max(1, battlefield.ClientSize.Height * CameraZoom));
    }

    private PointF ScreenToLayoutWorld(Point screenPoint) => new(
        screenPoint.X * WorldWidth / Math.Max(1, battlefield.ClientSize.Width),
        screenPoint.Y * WorldHeight / Math.Max(1, battlefield.ClientSize.Height));

    private PointF GetCameraOrigin()
    {
        var viewWidth = WorldWidth / CameraZoom;
        var viewHeight = WorldHeight / CameraZoom;
        return new PointF(
            Math.Clamp(playerX - viewWidth / 2F, 0, WorldWidth - viewWidth),
            Math.Clamp(playerY - viewHeight / 2F, 0, WorldHeight - viewHeight));
    }

    private static PointF ToScreen(float x, float y, Rectangle bounds, float sx, float sy) =>
        new(bounds.Left + x * sx, bounds.Top + y * sy);

    private RectangleF EndButtonBounds(bool second)
    {
        if (health <= 0)
        {
            var panel = DeathPanelBounds();
            var scale = panel.Width / gameOverArtwork.Width;
            var buttonInPanel = second
                ? new RectangleF(1108, 559, 408, 138)
                : new RectangleF(675, 559, 408, 138);
            return new RectangleF(panel.X + buttonInPanel.X * scale, panel.Y + buttonInPanel.Y * scale,
                buttonInPanel.Width * scale, buttonInPanel.Height * scale);
        }

        if (baseOpen)
        {
            var panel = MissionPanelWorldBounds();
            return new RectangleF(panel.Left + panel.Width * 0.332F, panel.Top + panel.Height * 0.721F,
                panel.Width * 0.383F, panel.Height * 0.166F);
        }

        return new RectangleF(
            WorldWidth * (second ? 0.52F : 0.23F), WorldHeight * (baseOpen ? 0.735F : 0.64F),
            WorldWidth * 0.25F, WorldHeight * 0.09F);
    }

    private static RectangleF DeathPanelBounds()
    {
        var width = WorldWidth * 0.72F;
        var height = width * 786F / 1555F;
        var maxHeight = WorldHeight * 0.78F;
        if (height > maxHeight)
        {
            height = maxHeight;
            width = height * 1555F / 786F;
        }
        return new RectangleF((WorldWidth - width) / 2, (WorldHeight - height) / 2, width, height);
    }

    private static void DrawDeathTitle(Graphics g, RectangleF panel)
    {
        var scaleX = panel.Width / 1555F;
        var scaleY = panel.Height / 786F;
        var titlePlate = new RectangleF(panel.X + 590 * scaleX, panel.Y + 158 * scaleY,
            930 * scaleX, 138 * scaleY);
        using (var plate = new LinearGradientBrush(titlePlate,
            Color.FromArgb(252, 3, 10, 28), Color.FromArgb(252, 7, 16, 38), 90F))
            g.FillRectangle(plate, titlePlate);

        using (var streak = new Pen(Color.FromArgb(155, 237, 29, 54), Math.Max(1, 3 * scaleX)))
            g.DrawLine(streak, titlePlate.Left, titlePlate.Top + titlePlate.Height * 0.56F,
                titlePlate.Right, titlePlate.Top + titlePlate.Height * 0.56F);

        using var font = new Font("Segoe UI", Math.Max(12, 28 * scaleX), FontStyle.Bold | FontStyle.Italic);
        using var shadow = new SolidBrush(Color.FromArgb(210, 103, 11, 28));
        using var title = new SolidBrush(Color.FromArgb(255, 255, 66, 78));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var titleBounds = new RectangleF(titlePlate.X, titlePlate.Y - scaleY, titlePlate.Width, titlePlate.Height);
        var shadowBounds = titleBounds;
        shadowBounds.Offset(2 * scaleX, 3 * scaleY);
        g.DrawString("HAS MUERTO", font, shadow, shadowBounds, centered);
        g.DrawString("HAS MUERTO", font, title, titleBounds, centered);
    }

    private void UpdatePointer(Point point)
    {
        pointerPosition = point;
        pointerInside = true;
        if (gameOver)
        {
            SetCustomCursorHidden(false);
            var world = ScreenToLayoutWorld(point);
            battlefield.Cursor = EndButtonBounds(false).Contains(world.X, world.Y) ||
                EndButtonBounds(true).Contains(world.X, world.Y) ? Cursors.Hand : Cursors.Default;
        }
        else
        {
            battlefield.Cursor = Cursors.Default;
            var hudBottom = 150F * battlefield.ClientSize.Height / WorldHeight;
            var layoutPoint = ScreenToLayoutWorld(point);
            var overPauseButton = point.Y < hudBottom && layoutPoint.X is >= 637 and <= 750;
            battlefield.Cursor = overPauseButton ? Cursors.Hand : Cursors.Default;
            SetCustomCursorHidden(!paused && point.Y >= hudBottom);
        }
    }

    private void PointerLeft()
    {
        pointerInside = false;
        SetCustomCursorHidden(false);
    }

    private void SetCustomCursorHidden(bool hidden)
    {
        if (customCursorHidden == hidden) return;
        if (hidden) System.Windows.Forms.Cursor.Hide();
        else System.Windows.Forms.Cursor.Show();
        customCursorHidden = hidden;
    }

    private string GetCellName()
    {
        float[] columns = [164, 260, 356, 452, 548, 644, 740, 836, 932, 1028, 1124];
        float[] rows = [688, 588, 506, 406, 326, 266];
        var col = Enumerable.Range(0, columns.Length).MinBy(i => MathF.Abs(playerX - columns[i]));
        var rowIndex = Enumerable.Range(0, rows.Length).MinBy(i => MathF.Abs(playerY - rows[i]));
        var row = rowIndex + 1;
        return $"{row}{(char)('A' + col)}";
    }

    private static float Distance(float x1, float y1, float x2, float y2)
    {
        var dx = x1 - x2;
        var dy = y1 - y2;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private sealed class Monster(string name, float x, float y, bool isLarge)
    {
        public string Name { get; } = name;
        public float X { get; set; } = x;
        public float Y { get; set; } = y;
        public bool IsLarge { get; } = isLarge;
        public bool IsMedium => !IsLarge && Name.Equals("Acechador", StringComparison.OrdinalIgnoreCase);
        public int MaxHealth { get; } = isLarge ? 200 : 100;
        public int Health { get; set; } = isLarge ? 200 : 100;
        public bool Alive { get; set; } = true;
        public bool AnnouncedToPlayer { get; set; }
        public float AttackTimer { get; set; }
        public float WalkPhase { get; set; }
        public float LaserCooldown { get; set; }
        public float LaserCharge { get; set; }
        public float LaserFlash { get; set; }
        public PointF LaserOrigin { get; set; }
        public PointF LaserTarget { get; set; }
    }

    private enum AttackStyle { DualPistols, RifleBeam, PulseBurst, HeavyBlast, Sword }
    private enum DropKind { Weapon, Coin, Key, Experience }
    private sealed record Drop(float X, float Y, DropKind Kind, string Name, int Amount = 0)
    {
        public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    }

    private sealed class BattlefieldSurface : Control
    {
        private readonly GameForm game;
        public BattlefieldSurface(GameForm game)
        {
            this.game = game;
            DoubleBuffered = true;
            BackColor = Color.Black;
            TabStop = true;
            MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) game.HandleSurfaceClick(e.Location); };
            MouseMove += (_, e) => game.UpdatePointer(e.Location);
            MouseLeave += (_, _) => game.PointerLeft();
            Cursor = Cursors.Default;
        }
        protected override void OnPaint(PaintEventArgs e) => game.DrawBattlefield(e.Graphics, ClientRectangle);
    }
}
