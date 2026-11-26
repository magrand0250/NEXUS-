namespace NEXUS.windowsforms;

using NEXUS.windowsforms.Persistence;

public partial class Form1 : Form
{
    private readonly Image animatedMenuBackground;
    private GameForm? gameView;
    private MapSelectionPanel? mapSelection;
    private CinematicPanel? cinematicView;
    private SettingsPanel? settingsPanel;
    private SaveGameManagerPanel? saveManager;
    private Panel? moduleOverlay;
    private MainProfileHud mainProfileHud = null!;
    private Rectangle musicToggleBounds;
    private SqlServerSaveGameRepository? pendingSaveRepository;
    private ExplorerAccountProgress? pendingAccountProgress;
    private string? activeExplorerName;
    private string? pendingSaveName;
    private bool openingMaps;
    private bool isWindowResizing;
    private bool menuFrameInvalidationQueued;

    public Form1()
    {
        InitializeComponent();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        var previousMenuBackground = BackgroundImage;
        BackgroundImage = null;
        previousMenuBackground?.Dispose();
        animatedMenuBackground = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-main-menu.gif"));
        ImageAnimator.Animate(animatedMenuBackground, MenuFrameChanged);
        mainProfileHud = new MainProfileHud { Visible = false };

        MouseClick += HandleMenuClick;
        MouseMove += HandleMenuMouseMove;
        KeyDown += HandleEscape;
        KeyPreview = true;
        Resize += HandleResize;
        Shown += (_, _) =>
        {
            GameAudio.Start();
            ShowLoadingScreen();
        };
        FormClosed += (_, _) =>
        {
            ImageAnimator.StopAnimate(animatedMenuBackground, MenuFrameChanged);
            animatedMenuBackground.Dispose();
            mainProfileHud.Dispose();
            GameAudio.Stop();
        };
        PositionHotspots();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (animatedMenuBackground is null)
        {
            base.OnPaintBackground(e);
            return;
        }

        ImageAnimator.UpdateFrames(animatedMenuBackground);
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(animatedMenuBackground, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        mainProfileHud?.DrawAt(e.Graphics, mainProfileHud.Bounds);
        DrawMusicToggle(e.Graphics);
    }

    private void MenuFrameChanged(object? sender, EventArgs e)
    {
        if (IsDisposed || Disposing || !IsHandleCreated || isWindowResizing || menuFrameInvalidationQueued) return;
        // The animated menu must not keep invalidating the parent underneath a
        // full-window screen; it can otherwise leak through transparent areas.
        if (mapSelection is not null || gameView is not null || cinematicView is not null ||
            settingsPanel is not null || saveManager is not null || moduleOverlay is not null) return;
        menuFrameInvalidationQueued = true;
        try
        {
            BeginInvoke((Action)(() =>
            {
                menuFrameInvalidationQueued = false;
                if (IsDisposed || Disposing || isWindowResizing || mapSelection is not null || gameView is not null ||
                    cinematicView is not null || settingsPanel is not null || saveManager is not null || moduleOverlay is not null)
                    return;
                Invalidate();
            }));
        }
        catch (InvalidOperationException) { menuFrameInvalidationQueued = false; }
    }

    protected override void WndProc(ref Message m)
    {
        const int WmEnterSizeMove = 0x0231;
        const int WmExitSizeMove = 0x0232;
        if (m.Msg == WmEnterSizeMove) isWindowResizing = true;
        base.WndProc(ref m);
        if (m.Msg == WmExitSizeMove)
        {
            isWindowResizing = false;
            PositionHotspots();
            ImageAnimator.UpdateFrames(animatedMenuBackground);
            Invalidate();
            Update();
        }
    }

    private void HandleMenuClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (musicToggleBounds.Contains(e.Location)) ToggleMusic(this, EventArgs.Empty);
        else if (GetHotspotBounds(0.602, 0.374, 0.344, 0.098).Contains(e.Location)) StartSimulation(this, EventArgs.Empty);
        else if (GetHotspotBounds(0.606, 0.484, 0.337, 0.084).Contains(e.Location)) ShowMaps(this, EventArgs.Empty);
        else if (GetHotspotBounds(0.606, 0.570, 0.337, 0.083).Contains(e.Location)) ShowSystemInfo(this, EventArgs.Empty);
        else if (GetHotspotBounds(0.606, 0.657, 0.337, 0.082).Contains(e.Location)) OpenSettings(this, EventArgs.Empty);
        else if (GetHotspotBounds(0.606, 0.744, 0.337, 0.082).Contains(e.Location)) Disconnect(this, EventArgs.Empty);
    }

    private void HandleMenuMouseMove(object? sender, MouseEventArgs e)
    {
        Cursor = musicToggleBounds.Contains(e.Location) ||
                 GetHotspotBounds(0.602, 0.374, 0.344, 0.098).Contains(e.Location) ||
                 GetHotspotBounds(0.606, 0.484, 0.337, 0.084).Contains(e.Location) ||
                 GetHotspotBounds(0.606, 0.570, 0.337, 0.083).Contains(e.Location) ||
                 GetHotspotBounds(0.606, 0.657, 0.337, 0.082).Contains(e.Location) ||
                 GetHotspotBounds(0.606, 0.744, 0.337, 0.082).Contains(e.Location)
            ? Cursors.Hand : Cursors.Default;
    }

    private void HandleEscape(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Escape) return;

        e.Handled = true;
        e.SuppressKeyPress = true;
        if (settingsPanel is not null)
        {
            CloseSettings();
            return;
        }
        if (saveManager is not null)
        {
            CloseSaveManager();
            return;
        }
        if (moduleOverlay is not null)
        {
            CloseModule();
            return;
        }
        if (mapSelection is not null)
        {
            CloseMapSelection();
            return;
        }
        if (cinematicView is not null)
        {
            cinematicView.Skip();
            return;
        }
        if (gameView is not null) gameView.TogglePauseFromShell();
    }

    private void HandleResize(object? sender, EventArgs e) => PositionHotspots();

    private void PositionHotspots()
    {
        musicToggleBounds = GetHotspotBounds(0.835, 0.925, 0.135, 0.052);
        if (mainProfileHud is not null)
        {
            var hudWidth = Math.Clamp((int)(ClientSize.Width * 0.30F), 245, 375);
            var hudHeight = (int)(hudWidth * 100F / 375F);
            mainProfileHud.Bounds = new Rectangle((ClientSize.Width - hudWidth) / 2,
                ClientSize.Height - hudHeight - Math.Max(8, ClientSize.Height / 45), hudWidth, hudHeight);
        }
    }

    private void ToggleMusic(object? sender, EventArgs e)
    {
        GameAudio.SetMusicEnabled(!GameAudio.MusicEnabled);
        Invalidate(musicToggleBounds);
    }

    private void DrawMusicToggle(Graphics graphics)
    {
        if (musicToggleBounds.Width <= 0 || musicToggleBounds.Height <= 0) return;
        var scale = Math.Clamp(ClientSize.Width / 105F, 8F, 13F) / 9F;
        var r = musicToggleBounds;
        var cut = Math.Max(5, 7 * scale);
        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddPolygon(new[]
        {
            new PointF(r.Left + cut, r.Top), new PointF(r.Right - cut, r.Top),
            new PointF(r.Right, r.Top + cut), new PointF(r.Right, r.Bottom - cut),
            new PointF(r.Right - cut, r.Bottom), new PointF(r.Left + cut, r.Bottom),
            new PointF(r.Left, r.Bottom - cut), new PointF(r.Left, r.Top + cut)
        });
        using var fill = new System.Drawing.Drawing2D.LinearGradientBrush(r,
            Color.FromArgb(225, 3, 33, 69), Color.FromArgb(235, 2, 15, 39), 90F);
        using var glow = new Pen(Color.FromArgb(75, 0, 196, 255), Math.Max(4, 6 * scale));
        using var edge = new Pen(Color.FromArgb(245, 0, 190, 255), Math.Max(1, 1.8F * scale));
        using var font = new Font("Segoe UI", Math.Clamp(ClientSize.Width / 105F, 8F, 13F), FontStyle.Bold);
        using var text = new SolidBrush(Color.FromArgb(225, 175, 241, 255));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.FillPath(fill, path);
        graphics.DrawPath(glow, path);
        graphics.DrawPath(edge, path);
        graphics.DrawString(GameAudio.MusicEnabled ? "MÚSICA SÍ" : "MÚSICA NO", font, text, r, centered);
    }

    private Rectangle GetHotspotBounds(double x, double y, double width, double height) => new(
        (int)(ClientSize.Width * x),
        (int)(ClientSize.Height * y),
        (int)(ClientSize.Width * width),
        (int)(ClientSize.Height * height));

    private void StartSimulation(object? sender, EventArgs e)
    {
        var repository = CreateRepositoryIfConfigured();
        if (saveManager is not null) return;
        saveManager = new SaveGameManagerPanel(repository);
        var panel = saveManager;
        panel.ContinueRequested += snapshot =>
        {
            CloseSaveManager();
            activeExplorerName = snapshot.Name;
            mainProfileHud.SetProgress(new ExplorerAccountProgress(snapshot.Name, snapshot.ProfileGold, snapshot.Stars, snapshot.Experience, snapshot.ProfileKills));
            LaunchGame(null, snapshot, repository);
        };
        panel.NewGameRequested += (name, progress) =>
        {
            CloseSaveManager();
            pendingSaveName = name;
            pendingSaveRepository = repository;
            pendingAccountProgress = progress;
            activeExplorerName = name;
            mainProfileHud.SetProgress(progress);
            ShowCinematic();
        };
        panel.BackRequested += CloseSaveManager;
        Controls.Add(panel);
        panel.BringToFront();
        panel.Focus();
    }

    private void CloseSaveManager()
    {
        if (saveManager is null) return;
        Controls.Remove(saveManager);
        saveManager.Dispose();
        saveManager = null;
        RestoreUnderlyingScreen();
        Activate();
    }

    private void ShowCinematic()
    {
        if (cinematicView is not null) return;
        cinematicView = new CinematicPanel();
        var cinematic = cinematicView;
        cinematic.Completed += (_, _) =>
        {
            CloseCinematic();
            LaunchGame(null, repository: pendingSaveRepository ?? CreateRepositoryIfConfigured(), newSaveName: pendingSaveName, accountProgress: pendingAccountProgress);
            pendingSaveName = null;
            pendingSaveRepository = null;
            pendingAccountProgress = null;
        };
        Controls.Add(cinematic);
        cinematic.BringToFront();
        cinematic.Focus();
    }

    private void CloseCinematic()
    {
        if (cinematicView is null) return;
        Controls.Remove(cinematicView);
        cinematicView.Dispose();
        cinematicView = null;
    }

    private void LaunchGame(string? initialMap, GameSaveSnapshot? savedState = null, SqlServerSaveGameRepository? repository = null, string? newSaveName = null, ExplorerAccountProgress? accountProgress = null)
    {
        if (gameView is not null) return;
        repository ??= CreateRepositoryIfConfigured();
        gameView = new GameForm(() => OpenSettings(this, EventArgs.Empty), initialMap, savedState, repository, newSaveName, accountProgress)
        {
            TopLevel = false,
            FormBorderStyle = FormBorderStyle.None,
            Dock = DockStyle.Fill
        };
        var currentGame = gameView;
        currentGame.FormClosed += (_, _) =>
        {
            Controls.Remove(currentGame);
            currentGame.Dispose();
            if (ReferenceEquals(gameView, currentGame)) gameView = null;
            _ = RefreshMainProfileHudAsync();
        };
        currentGame.NextLevelRequested += async (_, _) =>
        {
            if (!ReferenceEquals(gameView, currentGame)) return;
            GameSaveSnapshot? nextState = null;
            try { nextState = await currentGame.PrepareNextLevelAsync(); }
            catch (Exception ex) { MessageBox.Show(this, $"No se pudo guardar la transición al siguiente sector.\n{ex.Message}", "Error SQL", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            gameView = null;
            Controls.Remove(currentGame);
            currentGame.CloseAfterTransition();
            LaunchGame("Ruinas de IRIS", nextState, CreateRepositoryIfConfigured());
        };
        Controls.Add(currentGame);
        currentGame.Show();
        currentGame.BringToFront();
    }

    private static SqlServerSaveGameRepository CreateRepositoryIfConfigured()
    {
        var connection = Environment.GetEnvironmentVariable("NEXUS_SQLSERVER");
        if (string.IsNullOrWhiteSpace(connection))
            connection = @"Server=.\SQLEXPRESS;Database=NEXUS;Integrated Security=True;Encrypt=Optional;TrustServerCertificate=True";
        return new SqlServerSaveGameRepository(connection);
    }

    private void ShowLoadingScreen()
    {
        var loading = new LoadingScreenForm
        {
            TopLevel = false,
            FormBorderStyle = FormBorderStyle.None,
            Dock = DockStyle.Fill
        };
        loading.FormClosed += async (_, _) =>
        {
            Controls.Remove(loading);
            loading.Dispose();
            await RefreshMainProfileHudAsync();
        };
        Controls.Add(loading);
        loading.Show();
        loading.BringToFront();
        loading.StartLoading();
    }

    private async void ShowMaps(object? sender, EventArgs e)
    {
        if (mapSelection is not null || openingMaps) return;
        openingMaps = true;
        try
        {
            var repository = CreateRepositoryIfConfigured();
            var explorerName = activeExplorerName ?? await repository.GetLatestExplorerNameAsync() ?? "Explorador";
            var progress = await repository.GetAccountProgressAsync(explorerName);
            activeExplorerName = explorerName;
            mainProfileHud.SetProgress(progress);
            mapSelection = new MapSelectionPanel();
            mapSelection.SetAccountProgress(progress);
            var selector = mapSelection;
            selector.MapSelected += (_, zone) =>
            {
                CloseMapSelection();
                LaunchGame(zone, repository: repository, newSaveName: explorerName, accountProgress: progress);
            };
            selector.BackRequested += (_, _) => CloseMapSelection();
            selector.SettingsRequested += (_, _) => OpenSettings(this, EventArgs.Empty);
            Controls.Add(selector);
            selector.BringToFront();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"No se pudo cargar el perfil de explorador desde SQL Server. Revisa el acceso y el permiso para inicializar ExplorerAccount.\n\n{ex.Message}", "Perfil no disponible", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { openingMaps = false; }
    }

    private void CloseMapSelection()
    {
        if (mapSelection is null) return;
        Controls.Remove(mapSelection);
        mapSelection.Dispose();
        mapSelection = null;
        RestoreUnderlyingScreen();
        Activate();
    }

    private void RestoreUnderlyingScreen()
    {
        if (IsDisposed || Disposing || !IsHandleCreated) return;

        // Defer until the current click handler has finished. Back returns to
        // the menu, while Continue/Start may immediately replace the panel with
        // the game or cinematic; repaint only the screen that is still active.
        try
        {
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || Disposing || saveManager is not null || mapSelection is not null ||
                    cinematicView is not null || settingsPanel is not null || gameView is not null || moduleOverlay is not null)
                    return;

                ImageAnimator.UpdateFrames(animatedMenuBackground);
                Invalidate(invalidateChildren: true);
                Refresh();
            }));
        }
        catch (InvalidOperationException) { }
    }

    private async Task RefreshMainProfileHudAsync()
    {
        try
        {
            var repository = CreateRepositoryIfConfigured();
            var explorerName = activeExplorerName ?? await repository.GetLatestExplorerNameAsync() ?? "Explorador";
            var progress = await repository.GetAccountProgressAsync(explorerName);
            activeExplorerName = explorerName;
            mainProfileHud.SetProgress(progress);
        }
        catch
        {
            if (mainProfileHud is not null) mainProfileHud.Visible = false;
        }
    }

    private void ShowSystemInfo(object? sender, EventArgs e) => ShowModule(
        "INFORMACIÓN DEL SISTEMA",
        "NEXUS v1.0\nSistema de inmersión\nProtocolo activo: IRIS\nEstado: en línea");

    private void OpenSettings(object? sender, EventArgs e)
    {
        if (settingsPanel is not null) return;
        settingsPanel = new SettingsPanel();
        var panel = settingsPanel;
        panel.SaveAndExit += (_, _) => CloseSettings();
        panel.CancelRequested += (_, _) => CloseSettings();
        Controls.Add(panel);
        panel.BringToFront();
        panel.Focus();
    }

    private void CloseSettings()
    {
        if (settingsPanel is null) return;
        Controls.Remove(settingsPanel);
        settingsPanel.Dispose();
        settingsPanel = null;
        if (gameView is not null) { gameView.Refresh(); gameView.Focus(); }
        else if (mapSelection is not null) { mapSelection.Refresh(); mapSelection.Focus(); }
        else { RestoreUnderlyingScreen(); Activate(); }
    }

    private void Disconnect(object? sender, EventArgs e)
    {
        Close();
    }

    private void ShowModule(string title, string message)
    {
        if (moduleOverlay is not null) return;
        var overlay = new BufferedOverlayPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(3, 10, 27) };
        moduleOverlay = overlay;
        var card = new Panel { Size = new Size(440, 250), BackColor = Color.FromArgb(8, 24, 53), BorderStyle = BorderStyle.FixedSingle };
        var heading = new Label { Text = title, ForeColor = Color.FromArgb(118, 213, 255), Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Top, Height = 52 };
        var body = new Label { Text = message, ForeColor = Color.White, Font = new Font("Segoe UI", 11), TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill };
        var accept = new Button { Text = "Aceptar", ForeColor = Color.White, BackColor = Color.FromArgb(10, 36, 72), FlatStyle = FlatStyle.Flat, Size = new Size(150, 38), Dock = DockStyle.Bottom };
        accept.FlatAppearance.BorderColor = Color.FromArgb(0, 190, 255);
        accept.Click += (_, _) => CloseModule();
        card.Controls.Add(body);
        card.Controls.Add(accept);
        card.Controls.Add(heading);
        overlay.Controls.Add(card);
        overlay.Resize += (_, _) => card.Location = new Point((overlay.ClientSize.Width - card.Width) / 2, (overlay.ClientSize.Height - card.Height) / 2);
        card.Location = new Point((ClientSize.Width - card.Width) / 2, (ClientSize.Height - card.Height) / 2);
        Controls.Add(overlay);
        overlay.BringToFront();
    }

    private void CloseModule()
    {
        if (moduleOverlay is null) return;
        Controls.Remove(moduleOverlay);
        moduleOverlay.Dispose();
        moduleOverlay = null;
        RestoreUnderlyingScreen();
        Activate();
    }

    private sealed class BufferedOverlayPanel : Panel
    {
        public BufferedOverlayPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            UpdateStyles();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(BackColor);
    }
}
