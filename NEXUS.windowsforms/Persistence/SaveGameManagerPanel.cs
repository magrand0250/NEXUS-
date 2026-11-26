namespace NEXUS.windowsforms.Persistence;

using System.Drawing.Drawing2D;

/// <summary>Embedded save-slot screen. Data is always read from and written to SQL Server.</summary>
internal sealed class SaveGameManagerPanel : UserControl
{
    private const float ReferenceWidth = 1360F;
    private const float ReferenceHeight = 768F;
    private static readonly RectangleF[] Slots =
    [
        new(163, 201, 1050, 130),
        new(163, 341, 1050, 126),
        new(163, 477, 1050, 126)
    ];
    private static readonly RectangleF RefreshButton = new(649, 650, 155, 76);
    private static readonly RectangleF DeleteButton = new(817, 650, 155, 76);
    private static readonly RectangleF NewButton = new(984, 650, 155, 76);
    private static readonly RectangleF ContinueButton = new(1152, 650, 155, 76);
    private static readonly RectangleF BackButton = new(0, 687, 155, 54);
    private static readonly Rectangle NewGameModal = new(234, 142, 932, 500);
    private static readonly RectangleF NewGameModalTarget = new(220, 135, 920, 494);
    private static readonly RectangleF NewGameStartButton = new(520, 464, 310, 110);
    private static readonly RectangleF NewGameCloseButton = new(1048, 153, 62, 62);

    private readonly SqlServerSaveGameRepository repository;
    private readonly Image background;
    private readonly Image explorer;
    private readonly Image deleteArtwork;
    private readonly Image newGameArtwork;
    private readonly TextBox explorerNameInput = new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Color.FromArgb(5, 28, 50),
        ForeColor = Color.FromArgb(135, 229, 255),
        MaxLength = 80,
        Text = "Explorador",
        Visible = false
    };
    private readonly List<SaveGameListItem> saves = [];
    private readonly System.Windows.Forms.Timer pulse = new() { Interval = 60 };
    private int selectedIndex = -1;
    private int firstVisible;
    private bool busy;
    private bool askingDelete;
    private bool creatingNewGame;
    private string? notice;

    public event Action<GameSaveSnapshot>? ContinueRequested;
    public event Action<string, ExplorerAccountProgress>? NewGameRequested;
    public event Action? BackRequested;

    public SaveGameManagerPanel(SqlServerSaveGameRepository repository)
    {
        this.repository = repository;
        background = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-save-manager-reference.jfif"));
        explorer = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-player.png"));
        deleteArtwork = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-save-delete-reference.jfif"));
        newGameArtwork = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-new-game-reference.jfif"));
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(2, 8, 22);
        TabStop = true;
        Controls.Add(explorerNameInput);
        explorerNameInput.KeyDown += (_, args) =>
        {
            if (args.KeyCode == Keys.Enter) { args.SuppressKeyPress = true; CommitNewGame(); }
            else if (args.KeyCode == Keys.Escape) { args.SuppressKeyPress = true; CancelNewGame(); }
        };
        Resize += (_, _) => PositionExplorerNameInput();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        pulse.Tick += (_, _) => Invalidate();
        pulse.Start();
        Disposed += (_, _) => { pulse.Stop(); pulse.Dispose(); background.Dispose(); explorer.Dispose(); deleteArtwork.Dispose(); newGameArtwork.Dispose(); explorerNameInput.Dispose(); };
        ShownRefresh();
    }

    private async void ShownRefresh() => await RefreshAsync();

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(ClientSize.Width / ReferenceWidth, ClientSize.Height / ReferenceHeight);
        g.DrawImage(background, 0, 0, ReferenceWidth, ReferenceHeight);

        for (var visible = 0; visible < Slots.Length; visible++)
        {
            var index = firstVisible + visible;
            if (index >= saves.Count)
            {
                DrawEmptySlot(g, Slots[visible]);
                continue;
            }

            DrawSaveSlot(g, Slots[visible], saves[index], index == selectedIndex);
        }

        if (busy) DrawNotice(g, "CONSULTANDO MEMORIA DE NEXUS...");
        else if (!string.IsNullOrWhiteSpace(notice)) DrawNotice(g, notice!);
        DrawBackButton(g);
        if (askingDelete) DrawDeleteConfirmation(g);
        if (creatingNewGame) DrawNewGamePrompt(g);
    }

    private void DrawSaveSlot(Graphics g, RectangleF slot, SaveGameListItem save, bool selected)
    {
        var content = new RectangleF(slot.X + 130, slot.Y + 12, slot.Width - 145, slot.Height - 24);
        using (var fill = new LinearGradientBrush(content, Color.FromArgb(242, 8, 32, 58), Color.FromArgb(242, 4, 19, 40), 0F))
            g.FillRectangle(fill, content);
        using (var border = new Pen(selected ? Color.FromArgb(18, 222, 255) : Color.FromArgb(95, 67, 153, 186), selected ? 2.8F : 1.2F))
            g.DrawRectangle(border, content.X, content.Y, content.Width, content.Height);

        var avatar = new RectangleF(slot.X + 12, slot.Y + 13, 103, slot.Height - 27);
        using (var portraitBack = new SolidBrush(Color.FromArgb(210, 5, 19, 39))) g.FillRectangle(portraitBack, avatar);
        var src = new Rectangle(65, 0, Math.Max(1, explorer.Width - 130), (int)(explorer.Height * 0.48));
        var portrait = new RectangleF(avatar.X + 13, avatar.Y + 4, avatar.Width - 26, avatar.Height - 8);
        g.DrawImage(explorer, portrait, src, GraphicsUnit.Pixel);
        using (var portraitFrame = new Pen(Color.FromArgb(0, 204, 255), 2F)) g.DrawRectangle(portraitFrame, avatar.X, avatar.Y, avatar.Width, avatar.Height);

        using var labelFont = new Font("Segoe UI", 12F, FontStyle.Bold);
        using var nameFont = new Font("Segoe UI", 21F, FontStyle.Bold);
        using var dateFont = new Font("Segoe UI", 12F, FontStyle.Regular);
        using var statFont = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        using var cyan = new SolidBrush(Color.FromArgb(108, 226, 255));
        using var white = new SolidBrush(Color.White);
        using var muted = new SolidBrush(Color.FromArgb(184, 213, 231));

        var nameBounds = new RectangleF(slot.X + 151, slot.Y + 25, 225, 37);
        g.DrawString(save.Name, nameFont, white, nameBounds, EllipsisFormat());
        using (var separator = new Pen(Color.FromArgb(0, 184, 236), 1.1F))
            g.DrawLine(separator, slot.X + 389, slot.Y + 26, slot.X + 389, slot.Bottom - 26);
        g.DrawString(save.UpdatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), dateFont, muted,
            new RectangleF(slot.X + 405, slot.Y + 37, 230, 28), EllipsisFormat());

        DrawStat(g, slot.X + 640, slot.Y + 15, "VIDA", $"{save.Health}%", Color.FromArgb(255, 105, 134), statFont, labelFont, cyan, white);
        DrawStat(g, slot.X + 640, slot.Y + 67, "ENERGÍA", $"{save.Energy}%", Color.FromArgb(0, 207, 255), statFont, labelFont, cyan, white);
        DrawStat(g, slot.X + 847, slot.Y + 15, "MONEDAS", save.Coins.ToString("N0"), Color.FromArgb(255, 195, 75), statFont, labelFont, cyan, white);
        DrawStat(g, slot.X + 847, slot.Y + 67, "ELIMINACIONES", save.Kills.ToString("N0"), Color.FromArgb(255, 120, 93), statFont, labelFont, cyan, white);

        if (selected)
        {
            using var glow = new Pen(Color.FromArgb(100 + (int)(65 * (0.5 + 0.5 * Math.Sin(Environment.TickCount / 200.0))), 0, 202, 255), 3F);
            g.DrawRectangle(glow, slot.X + 1, slot.Y + 1, slot.Width - 3, slot.Height - 2);
        }
    }

    private static void DrawStat(Graphics g, float x, float y, string label, string value, Color accent,
        Font valueFont, Font labelFont, Brush cyan, Brush white)
    {
        var box = new RectangleF(x, y, 195, 42);
        using var fill = new LinearGradientBrush(box, Color.FromArgb(225, 8, 29, 51), Color.FromArgb(225, 4, 17, 34), 0F);
        using var border = new Pen(Color.FromArgb(190, accent), 1.2F);
        g.FillRectangle(fill, box);
        g.DrawRectangle(border, box.X, box.Y, box.Width, box.Height);
        using var icon = new SolidBrush(accent);
        g.FillEllipse(icon, x + 7, y + 12, 16, 16);
        g.DrawString(label, labelFont, cyan, x + 29, y + 4);
        using var format = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        g.DrawString(value, valueFont, white, new RectangleF(x + 100, y + 4, 88, 32), format);
    }

    private static void DrawEmptySlot(Graphics g, RectangleF slot)
    {
        var content = new RectangleF(slot.X + 130, slot.Y + 12, slot.Width - 145, slot.Height - 24);
        using var fill = new LinearGradientBrush(content, Color.FromArgb(224, 6, 24, 43), Color.FromArgb(224, 4, 16, 31), 0F);
        using var border = new Pen(Color.FromArgb(105, 78, 131, 154), 1.2F);
        g.FillRectangle(fill, content);
        g.DrawRectangle(border, content.X, content.Y, content.Width, content.Height);
        using var emptyFont = new Font("Segoe UI", 22F, FontStyle.Bold);
        using var emptyBrush = new SolidBrush(Color.FromArgb(155, 148, 181, 200));
        g.DrawString("RANURA VACÍA", emptyFont, emptyBrush, slot.X + 150, slot.Y + 37);

        var plus = new RectangleF(slot.X + 20, slot.Y + 13, 92, slot.Height - 27);
        using var plusBorder = new Pen(Color.FromArgb(115, 115, 185, 216), 1.5F);
        using var plusBrush = new SolidBrush(Color.FromArgb(110, 132, 176, 203));
        g.DrawRectangle(plusBorder, plus.X, plus.Y, plus.Width, plus.Height);
        using var plusFont = new Font("Segoe UI Light", 38F, FontStyle.Regular);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("+", plusFont, plusBrush, plus, center);
    }

    private void DrawNotice(Graphics g, string message)
    {
        var bounds = new RectangleF(450, 318, 465, 42);
        using var fill = new SolidBrush(Color.FromArgb(238, 3, 12, 29));
        using var border = new Pen(Color.FromArgb(0, 197, 255), 1.5F);
        using var font = new Font("Segoe UI", 13F, FontStyle.Bold);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var color = new SolidBrush(Color.FromArgb(132, 232, 255));
        g.FillRectangle(fill, bounds);
        g.DrawRectangle(border, bounds.X, bounds.Y, bounds.Width, bounds.Height);
        g.DrawString(message, font, color, bounds, center);
    }

    private void DrawDeleteConfirmation(Graphics g)
    {
        using var shade = new SolidBrush(Color.FromArgb(210, 0, 5, 18));
        g.FillRectangle(shade, 0, 0, ReferenceWidth, ReferenceHeight);
        g.DrawImage(deleteArtwork, new RectangleF(195, 103, 970, 546), new Rectangle(207, 101, 983, 551), GraphicsUnit.Pixel);
    }

    private void DrawNewGamePrompt(Graphics g)
    {
        using var shade = new SolidBrush(Color.FromArgb(208, 0, 5, 18));
        g.FillRectangle(shade, 0, 0, ReferenceWidth, ReferenceHeight);
        g.DrawImage(newGameArtwork, NewGameModalTarget, NewGameModal, GraphicsUnit.Pixel);
        if (!string.IsNullOrWhiteSpace(notice))
        {
            using var font = new Font("Segoe UI", 12F, FontStyle.Bold);
            using var color = new SolidBrush(Color.FromArgb(255, 255, 149, 135));
            using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString(notice, font, color, new RectangleF(320, 584, 720, 28), centered);
        }
    }

    private void DrawBackButton(Graphics g)
    {
        // Reuse the button frame from the supplied save-screen art so Atrás matches the other controls.
        var source = new Rectangle(653, 650, 155, 76);
        g.DrawImage(background, BackButton, source, GraphicsUnit.Pixel);
        var labelPlate = new RectangleF(BackButton.X + 13, BackButton.Y + 11, BackButton.Width - 26, BackButton.Height - 22);
        using var fill = new LinearGradientBrush(labelPlate, Color.FromArgb(255, 7, 35, 65), Color.FromArgb(255, 3, 17, 38), 0F);
        using var font = new Font("Segoe UI", 14F, FontStyle.Bold);
        using var white = new SolidBrush(Color.White);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.FillRectangle(fill, labelPlate);
        g.DrawString("«  ATRÁS", font, white, labelPlate, center);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var p = ToReference(e.Location);
        if (creatingNewGame)
        {
            if (NewGameStartButton.Contains(p)) CommitNewGame();
            else if (NewGameCloseButton.Contains(p)) CancelNewGame();
            return;
        }
        if (askingDelete)
        {
            var modal = new RectangleF(195, 103, 970, 546);
            if (new RectangleF(309, 476, 365, 119).Contains(p)) _ = DeleteSelectedAsync();
            else if (new RectangleF(700, 476, 366, 119).Contains(p) || !modal.Contains(p))
            { askingDelete = false; Invalidate(); }
            return;
        }

        if (BackButton.Contains(p)) { BackRequested?.Invoke(); return; }
        if (RefreshButton.Contains(p)) { _ = RefreshAsync(); return; }
        if (DeleteButton.Contains(p))
        {
            if (selectedIndex < 0 || selectedIndex >= saves.Count) notice = "SELECCIONA UNA PARTIDA PARA ELIMINAR.";
            else { askingDelete = true; notice = null; }
            Invalidate();
            return;
        }
        if (NewButton.Contains(p)) { RequestNew(); return; }
        if (ContinueButton.Contains(p)) { _ = ContinueSelectedAsync(); return; }

        for (var visible = 0; visible < Slots.Length; visible++)
        {
            if (!Slots[visible].Contains(p)) continue;
            var index = firstVisible + visible;
            selectedIndex = index < saves.Count ? index : -1;
            notice = selectedIndex < 0 ? "ESTA RANURA ESTÁ VACÍA. ELIGE NUEVA PARTIDA." : null;
            Invalidate();
            break;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = ToReference(e.Location);
        Cursor = creatingNewGame
            ? (NewGameStartButton.Contains(p) || NewGameCloseButton.Contains(p) ? Cursors.Hand : Cursors.IBeam)
            : askingDelete
            ? (new RectangleF(309, 476, 365, 119).Contains(p) || new RectangleF(700, 476, 366, 119).Contains(p) ? Cursors.Hand : Cursors.Default)
            : (BackButton.Contains(p) || RefreshButton.Contains(p) || DeleteButton.Contains(p) || NewButton.Contains(p) || ContinueButton.Contains(p) || Slots.Any(s => s.Contains(p)) ? Cursors.Hand : Cursors.Default);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var maxFirst = Math.Max(0, saves.Count - Slots.Length);
        firstVisible = Math.Clamp(firstVisible + (e.Delta < 0 ? 1 : -1), 0, maxFirst);
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (creatingNewGame) CancelNewGame();
            else if (askingDelete) { askingDelete = false; Invalidate(); }
            else BackRequested?.Invoke();
            return true;
        }
        if (creatingNewGame && keyData == Keys.Enter) { CommitNewGame(); return true; }
        if (keyData == Keys.Enter) { _ = ContinueSelectedAsync(); return true; }
        if (keyData == Keys.Delete) { askingDelete = true; Invalidate(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task RefreshAsync()
    {
        if (busy) return;
        busy = true; notice = null; Invalidate();
        try
        {
            var prior = selectedIndex >= 0 && selectedIndex < saves.Count ? saves[selectedIndex].SaveGameId : (Guid?)null;
            var results = await repository.ListAsync();
            saves.Clear();
            saves.AddRange(results);
            selectedIndex = prior is null ? (saves.Count > 0 ? 0 : -1) : saves.FindIndex(s => s.SaveGameId == prior.Value);
            firstVisible = selectedIndex < 0 ? 0 : (selectedIndex / Slots.Length) * Slots.Length;
            if (saves.Count == 0) notice = "NO HAY PARTIDAS GUARDADAS. CREA UNA NUEVA PARA COMENZAR.";
        }
        catch (Exception ex)
        {
            notice = "NO SE PUDO LEER SQL SERVER: " + ex.Message;
        }
        finally { busy = false; if (!IsDisposed) Invalidate(); }
    }

    private async Task ContinueSelectedAsync()
    {
        if (busy) return;
        if (selectedIndex < 0 || selectedIndex >= saves.Count) { notice = "SELECCIONA UNA PARTIDA GUARDADA PARA CONTINUAR."; Invalidate(); return; }
        busy = true; notice = "RECUPERANDO PARTIDA..."; Invalidate();
        try
        {
            var snapshot = await repository.LoadAsync(saves[selectedIndex].SaveGameId);
            if (snapshot is null) { notice = "LA PARTIDA YA NO EXISTE. ACTUALIZA LA LISTA."; return; }
            ContinueRequested?.Invoke(snapshot);
        }
        catch (Exception ex) { notice = "NO SE PUDO CARGAR SQL SERVER: " + ex.Message; }
        finally { busy = false; if (!IsDisposed) Invalidate(); }
    }

    private async Task DeleteSelectedAsync()
    {
        if (busy) return;
        if (selectedIndex < 0 || selectedIndex >= saves.Count) { askingDelete = false; notice = "SELECCIONA UNA PARTIDA PARA ELIMINAR."; Invalidate(); return; }
        busy = true; askingDelete = false; notice = "ELIMINANDO PARTIDA..."; Invalidate();
        try
        {
            await repository.DeleteAsync(saves[selectedIndex].SaveGameId);
            selectedIndex = -1;
            busy = false;
            await RefreshAsync();
            notice = "PARTIDA ELIMINADA.";
        }
        catch (Exception ex) { notice = "NO SE PUDO ELIMINAR: " + ex.Message; }
        finally { busy = false; if (!IsDisposed) Invalidate(); }
    }

    private void RequestNew()
    {
        if (creatingNewGame) return;
        notice = null;
        creatingNewGame = true;
        explorerNameInput.Text = "Explorador";
        explorerNameInput.Visible = true;
        PositionExplorerNameInput();
        Invalidate();
        explorerNameInput.Focus();
        explorerNameInput.SelectAll();
    }

    private async void CommitNewGame()
    {
        if (!creatingNewGame || busy) return;
        string name;
        try { name = ExplorerName.Normalize(explorerNameInput.Text); }
        catch (ArgumentException ex) { notice = ex.Message; Invalidate(); return; }
        busy = true;
        notice = "CARGANDO PROGRESO DE LA CUENTA...";
        Invalidate();
        try
        {
            var progress = await repository.GetAccountProgressAsync(name);
            creatingNewGame = false;
            explorerNameInput.Visible = false;
            NewGameRequested?.Invoke(name, progress);
        }
        catch (Exception ex)
        {
            notice = "NO SE PUDO CARGAR LA CUENTA EN SQL SERVER: " + ex.Message;
        }
        finally { busy = false; if (!IsDisposed) Invalidate(); }
    }

    private void CancelNewGame()
    {
        creatingNewGame = false;
        explorerNameInput.Visible = false;
        Focus();
        Invalidate();
    }

    private void PositionExplorerNameInput()
    {
        var sx = ClientSize.Width / ReferenceWidth;
        var sy = ClientSize.Height / ReferenceHeight;
        explorerNameInput.Bounds = new Rectangle((int)(328 * sx), (int)(364 * sy), (int)(704 * sx), (int)(55 * sy));
        explorerNameInput.Font = new Font("Segoe UI", Math.Clamp(ClientSize.Width / 44F, 15F, 31F), FontStyle.Regular);
    }

    private PointF ToReference(Point point) => new(
        point.X * ReferenceWidth / Math.Max(1, ClientSize.Width),
        point.Y * ReferenceHeight / Math.Max(1, ClientSize.Height));

    private static StringFormat EllipsisFormat() => new() { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
}
