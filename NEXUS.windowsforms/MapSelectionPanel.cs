namespace NEXUS.windowsforms;

using System.Drawing.Drawing2D;
using NEXUS.windowsforms.Persistence;

/// <summary>Interactive map selector laid over the map artwork supplied for NEXUS.</summary>
internal sealed class MapSelectionPanel : UserControl
{
    private const int ReferenceWidth = 1376;
    private const int ReferenceHeight = 768;
    private static readonly Color Cyan = Color.FromArgb(0, 195, 255);
    private readonly Image lockArtwork;
    private readonly MapOption[] maps =
    [
        new("Bosque de Cristal", "Bosque de Cristal", "Explora el bosque y recolecta una célula de energía.", "+10 XP + célula", new Rectangle(44, 135, 394, 387)),
        new("Sector Abisal", "Ruinas de IRIS", "Entra en las ruinas y enfréntate al robot de seguridad.", "+25 XP al derrotarlo", new Rectangle(445, 137, 254, 382)),
        new("Zona de Interferencia", "Zona de Anomalía", "Investiga la anomalía y recupera el núcleo energético.", "+30 XP + núcleo", new Rectangle(719, 137, 294, 382)),
        new("Punto de Extracción", "Punto de Extracción", "Regresa a la base cuando hayas recuperado el núcleo.", "+100 XP al completar", new Rectangle(1038, 136, 298, 385))
    ];

    private int selectedIndex;
    private ExplorerAccountProgress accountProgress = ExplorerAccountProgress.Empty("Explorador");

    public event EventHandler<string>? MapSelected;
    public event EventHandler? BackRequested;
    public event EventHandler? SettingsRequested;

    public MapSelectionPanel()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(3, 10, 27);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Opaque, true);
        UpdateStyles();
        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-map-selection.png");
        using (var image = Image.FromFile(imagePath)) BackgroundImage = new Bitmap(image);
        BackgroundImageLayout = ImageLayout.Stretch;
        var lockPath = Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-map-lock.png");
        using (var image = Image.FromFile(lockPath)) lockArtwork = new Bitmap(image);

        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        MouseClick += HandleMapClick;
        MouseMove += HandleMapMove;
    }

    public void SetAccountProgress(ExplorerAccountProgress progress)
    {
        accountProgress = progress;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Paint an opaque, full-size background. The default UserControl
        // background can expose the animated parent during resize/repaint.
        e.Graphics.Clear(BackColor);
        if (BackgroundImage is null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(BackgroundImage, ClientRectangle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            BackgroundImage?.Dispose();
            lockArtwork.Dispose();
        }
        base.Dispose(disposing);
    }

    private Point ToReference(Point point) => new(
        point.X * ReferenceWidth / Math.Max(1, ClientSize.Width),
        point.Y * ReferenceHeight / Math.Max(1, ClientSize.Height));

    private Rectangle Scale(Rectangle bounds, float scaleX, float scaleY) => new(
        (int)(bounds.X * scaleX), (int)(bounds.Y * scaleY),
        (int)(bounds.Width * scaleX), (int)(bounds.Height * scaleY));

    private void HandleMapClick(object? sender, MouseEventArgs e)
    {
        Focus();
        var point = ToReference(e.Location);
        if (e.Button == MouseButtons.Left)
        {
            for (var i = 0; i < maps.Length; i++)
                if (maps[i].CardBounds.Contains(point)) { SelectMap(i); return; }

            if (new Rectangle(486, 15, 48, 51).Contains(point))
                SelectMap((selectedIndex + maps.Length - 1) % maps.Length);
            else if (new Rectangle(844, 15, 49, 51).Contains(point))
                SelectMap((selectedIndex + 1) % maps.Length);
            else if (new Rectangle(1329, 8, 40, 53).Contains(point))
                SettingsRequested?.Invoke(this, EventArgs.Empty);
            else if (new Rectangle(1004, 590, 360, 125).Contains(point))
                StartSelectedMap();
            else if (new Rectangle(7, 713, 150, 51).Contains(point))
                BackRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void HandleMapMove(object? sender, MouseEventArgs e)
    {
        var point = ToReference(e.Location);
        Cursor = maps.Any(map => map.CardBounds.Contains(point)) ||
            new Rectangle(486, 15, 48, 51).Contains(point) ||
            new Rectangle(844, 15, 49, 51).Contains(point) ||
            new Rectangle(1329, 8, 40, 53).Contains(point) ||
            new Rectangle(1004, 590, 360, 125).Contains(point) ||
            new Rectangle(7, 713, 150, 51).Contains(point)
            ? Cursors.Hand : Cursors.Default;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Left) { SelectMap((selectedIndex + maps.Length - 1) % maps.Length); return true; }
        if (keyData == Keys.Right) { SelectMap((selectedIndex + 1) % maps.Length); return true; }
        if (keyData == Keys.Enter) { StartSelectedMap(); return true; }
        if (keyData == Keys.Escape) { BackRequested?.Invoke(this, EventArgs.Empty); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void SelectMap(int index)
    {
        if (index is < 0 or >= 4) return;
        selectedIndex = index;
        Invalidate();
    }

    private void StartSelectedMap()
    {
        if (selectedIndex != 0)
        {
            Invalidate();
            return;
        }
        MapSelected?.Invoke(this, maps[selectedIndex].GameZone);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        // Opaque controls skip WM_ERASEBKGND. Draw the image here instead of
        // relying on OnPaintBackground, which left the entire selector black.
        graphics.Clear(BackColor);
        if (BackgroundImage is not null && ClientSize.Width > 0 && ClientSize.Height > 0)
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(BackgroundImage, ClientRectangle);
        }
        base.OnPaint(e);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scaleX = ClientSize.Width / (float)ReferenceWidth;
        var scaleY = ClientSize.Height / (float)ReferenceHeight;

        // The supplied artwork starts with map one selected. Hide its baked marker and glow,
        // then draw both elements for the current selection below.
        if (BackgroundImage is not null)
        {
            var arrowSource = new Rectangle(170, 91, 48, 36);
            var arrowDestination = Scale(new Rectangle(211, 89, 62, 39), scaleX, scaleY);
            graphics.DrawImage(BackgroundImage, arrowDestination, arrowSource, GraphicsUnit.Pixel);
        }

        // Los mapas posteriores permanecen visibles, pero cubiertos por el candado y no se pueden abrir.
        for (var i = 1; i < maps.Length; i++)
        {
            var lockedCard = Scale(maps[i].CardBounds, scaleX, scaleY);
            using (var dim = new SolidBrush(Color.FromArgb(88, 0, 4, 19)))
                graphics.FillRectangle(dim, lockedCard);

            var lockWidth = Math.Min(142 * scaleX, lockedCard.Width * 0.56F);
            var lockHeight = lockWidth * lockArtwork.Height / (float)lockArtwork.Width;
            var lockBounds = new RectangleF(
                lockedCard.Left + (lockedCard.Width - lockWidth) / 2,
                lockedCard.Top + (lockedCard.Height - lockHeight) / 2,
                lockWidth, lockHeight);
            graphics.DrawImage(lockArtwork, lockBounds);

            using var lockedFont = new Font("Segoe UI", Math.Max(8, 14 * scaleY), FontStyle.Bold);
            using var lockedBrush = new SolidBrush(Color.FromArgb(238, 208, 236, 255));
            using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            graphics.DrawString("BLOQUEADO", lockedFont, lockedBrush,
                new RectangleF(lockedCard.Left, lockedCard.Bottom - 39 * scaleY, lockedCard.Width, 26 * scaleY), centered);
        }

        var first = maps[0].CardBounds;
        var firstOutline = new[]
        {
            P(first.Left + 22, first.Top, scaleX, scaleY), P(first.Right - 22, first.Top, scaleX, scaleY),
            P(first.Right, first.Top + 22, scaleX, scaleY), P(first.Right, first.Bottom - 22, scaleX, scaleY),
            P(first.Right - 22, first.Bottom, scaleX, scaleY), P(first.Left + 22, first.Bottom, scaleX, scaleY),
            P(first.Left, first.Bottom - 22, scaleX, scaleY), P(first.Left, first.Top + 22, scaleX, scaleY),
            P(first.Left + 22, first.Top, scaleX, scaleY)
        };
        using (var dimUnselected = new Pen(Color.FromArgb(205, 3, 13, 34), Math.Max(8, 13 * scaleX)))
            graphics.DrawLines(dimUnselected, firstOutline);

        var card = maps[selectedIndex].CardBounds;
        var outline = new[]
        {
            P(card.Left + 22, card.Top, scaleX, scaleY), P(card.Right - 22, card.Top, scaleX, scaleY),
            P(card.Right, card.Top + 22, scaleX, scaleY), P(card.Right, card.Bottom - 22, scaleX, scaleY),
            P(card.Right - 22, card.Bottom, scaleX, scaleY), P(card.Left + 22, card.Bottom, scaleX, scaleY),
            P(card.Left, card.Bottom - 22, scaleX, scaleY), P(card.Left, card.Top + 22, scaleX, scaleY),
            P(card.Left + 22, card.Top, scaleX, scaleY)
        };
        using (var glow = new Pen(Color.FromArgb(100, 0, 181, 255), Math.Max(5, 10 * scaleX)))
            graphics.DrawLines(glow, outline);
        using (var selected = new Pen(Cyan, Math.Max(2, 3 * scaleX)))
            graphics.DrawLines(selected, outline);

        var center = card.Left + card.Width / 2;
        var marker = new[]
        {
            P(center - 19, card.Top - 36, scaleX, scaleY),
            P(center + 19, card.Top - 36, scaleX, scaleY),
            P(center, card.Top - 13, scaleX, scaleY)
        };
        using (var markerGlow = new Pen(Color.FromArgb(150, 0, 196, 255), Math.Max(7, 12 * scaleX)))
            graphics.DrawLines(markerGlow, new[] { marker[0], marker[2], marker[1] });
        using (var markerFill = new SolidBrush(Color.FromArgb(117, 228, 255)))
            graphics.FillPolygon(markerFill, marker);

        DrawHeaderProgress(graphics, scaleX, scaleY, accountProgress);
        DrawHeaderStar(graphics, scaleX, scaleY);
        DrawDetails(graphics, maps[selectedIndex], scaleX, scaleY);
        DrawMapPreview(graphics, maps[selectedIndex], scaleX, scaleY);
    }

    private static void DrawHeaderProgress(Graphics g, float sx, float sy, ExplorerAccountProgress progress)
    {
        using var dark = new SolidBrush(Color.FromArgb(247, 2, 10, 29));
        using var xpTrack = new SolidBrush(Color.FromArgb(232, 5, 21, 46));
        using var xpEdge = new Pen(Color.FromArgb(190, 53, 161, 224), Math.Max(1, sx));
        using var white = new SolidBrush(Color.FromArgb(238, 246, 255));
        using var gold = new SolidBrush(Color.FromArgb(255, 242, 198, 115));
        using var cyan = new SolidBrush(Color.FromArgb(112, 222, 255));
        using var levelFont = new Font("Segoe UI", Math.Max(8, 13 * sy), FontStyle.Bold);
        using var smallFont = new Font("Segoe UI", Math.Max(7, 10 * sy), FontStyle.Bold);
        using var amountFont = new Font("Segoe UI", Math.Max(8, 13 * sy), FontStyle.Bold);

        var level = progress.Experience / 1800 + 1;
        var levelExperience = progress.Experience % 1800;

        g.FillRectangle(dark, 1021 * sx, 8 * sy, 56 * sx, 22 * sy);
        g.DrawString($"Lv. {level}", levelFont, white, 1024 * sx, 10 * sy);

        // A new profile starts at zero experience as well, so the XP bar is empty.
        var track = new RectangleF(1025 * sx, 36 * sy, 124 * sx, 8 * sy);
        g.FillRectangle(xpTrack, track);
        using (var xpFill = new SolidBrush(Color.FromArgb(0, 192, 255)))
            g.FillRectangle(xpFill, track.X, track.Y, track.Width * levelExperience / 1800F, track.Height);
        g.DrawRectangle(xpEdge, Rectangle.Round(track));
        g.FillRectangle(dark, 1051 * sx, 45 * sy, 94 * sx, 15 * sy);
        g.DrawString($"{levelExperience:N0} / 1,800 XP", smallFont, white, 1054 * sx, 46 * sy);

        // Keep the original coin and diamond icons while replacing their baked-in amounts.
        g.FillRectangle(dark, 1199 * sx, 11 * sy, 48 * sx, 23 * sy);
        g.DrawString(progress.Gold.ToString("N0"), amountFont, gold, 1203 * sx, 12 * sy);
        g.FillRectangle(dark, 1282 * sx, 11 * sy, 58 * sx, 23 * sy);
        g.DrawString(progress.Stars.ToString("N0"), amountFont, cyan, 1286 * sx, 12 * sy);
    }

    private static void DrawHeaderStar(Graphics g, float sx, float sy)
    {
        const int centerX = 1268;
        const int centerY = 21;
        var cx = centerX * sx;
        var cy = centerY * sy;
        var scale = Math.Min(sx, sy);
        var points = new PointF[10];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = -MathF.PI / 2 + i * MathF.PI / 5;
            var radius = (i % 2 == 0 ? 10.5F : 4.8F) * scale;
            points[i] = new PointF(cx + MathF.Cos(angle) * radius, cy + MathF.Sin(angle) * radius);
        }
        using var backing = new SolidBrush(Color.FromArgb(248, 3, 17, 42));
        using var glow = new Pen(Color.FromArgb(115, 255, 190, 68), Math.Max(4, 7 * scale));
        using var fill = new SolidBrush(Color.FromArgb(255, 255, 188, 53));
        using var edge = new Pen(Color.FromArgb(255, 255, 227, 137), Math.Max(1, 1.4F * scale));
        var backingBounds = new RectangleF((centerX - 13) * sx, (centerY - 13) * sy, 26 * sx, 26 * sy);
        g.FillEllipse(backing, backingBounds);
        g.DrawPolygon(glow, points);
        g.FillPolygon(fill, points);
        g.DrawPolygon(edge, points);
    }

    private void DrawMapPreview(Graphics graphics, MapOption map, float scaleX, float scaleY)
    {
        var preview = Scale(new Rectangle(38, 568, 288, 124), scaleX, scaleY);
        using (var background = new SolidBrush(Color.FromArgb(3, 12, 30)))
            graphics.FillRectangle(background, preview);

        var card = map.CardBounds;
        var source = new Rectangle(card.Left + 14, card.Top + 20, card.Width - 28, Math.Min(218, card.Height - 35));
        graphics.DrawImage(BackgroundImage!, preview, source, GraphicsUnit.Pixel);

        var labelHeight = 24 * scaleY;
        var labelBounds = new RectangleF(preview.Left, preview.Bottom - labelHeight, preview.Width, labelHeight);
        using var labelBackground = new SolidBrush(Color.FromArgb(220, 2, 12, 31));
        using var labelBrush = new SolidBrush(selectedIndex == 0
            ? Color.FromArgb(128, 227, 255)
            : Color.FromArgb(255, 220, 201, 255));
        using var font = new Font("Segoe UI", Math.Max(8, 12 * scaleY), FontStyle.Bold);
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.FillRectangle(labelBackground, labelBounds);
        graphics.DrawString(selectedIndex == 0 ? "MAPA DISPONIBLE" : "BLOQUEADO · COMPLETA EL ANTERIOR", font, labelBrush, labelBounds, centered);
    }

    private void DrawDetails(Graphics graphics, MapOption map, float scaleX, float scaleY)
    {
        var bounds = Scale(new Rectangle(347, 562, 468, 144), scaleX, scaleY);
        using var background = new SolidBrush(Color.FromArgb(225, 4, 17, 42));
        using var border = new Pen(Color.FromArgb(0, 171, 232), Math.Max(1, scaleX * 2));
        graphics.FillRectangle(background, bounds);
        graphics.DrawRectangle(border, bounds);

        var titleFont = new Font("Segoe UI", Math.Max(8, 18 * scaleY), FontStyle.Bold);
        var detailsFont = new Font("Segoe UI", Math.Max(7, 15 * scaleY));
        using (titleFont)
        using (detailsFont)
        using (var cyan = new SolidBrush(Color.FromArgb(106, 220, 255)))
        using (var white = new SolidBrush(Color.FromArgb(231, 242, 255)))
        {
            var x = bounds.Left + (int)(20 * scaleX);
            var y = bounds.Top + (int)(10 * scaleY);
            graphics.DrawString($"Detalles del mapa · {map.Title}", titleFont, cyan, x, y);
            graphics.DrawString($"Zona de destino: {map.GameZone}", detailsFont, white, x, y + (int)(39 * scaleY));
            graphics.DrawString($"Recompensa: {map.Reward}", detailsFont, white, x, y + (int)(68 * scaleY));
            graphics.DrawString($"Objetivo: {map.Objective}", detailsFont, white, new RectangleF(x, y + (int)(96 * scaleY), bounds.Width - (int)(30 * scaleX), (int)(42 * scaleY)));
        }
    }

    private static Point P(int x, int y, float scaleX, float scaleY) => new((int)(x * scaleX), (int)(y * scaleY));

    private sealed record MapOption(string Title, string GameZone, string Objective, string Reward, Rectangle CardBounds);

}
