namespace NEXUS.windowsforms;

using System.Drawing.Drawing2D;

/// <summary>Compact audio-only settings overlay matching the NEXUS neon interface.</summary>
internal sealed class SettingsPanel : Control
{
    private const int ReferenceWidth = 1366;
    private const int ReferenceHeight = 768;
    private static readonly Color Cyan = Color.FromArgb(47, 211, 255);
    private int master = GameAudio.MasterVolume;
    private int music = GameAudio.MusicVolume;
    private int coins = GameAudio.CoinVolume;
    private int weapon = GameAudio.WeaponVolume;
    private int monsters = GameAudio.MonsterVolume;
    private int originalMaster;
    private int originalMusic;
    private int originalCoins;
    private int originalWeapon;
    private int originalMonsters;
    private int activeSlider = -1;

    public event EventHandler? SaveAndExit;
    public event EventHandler? CancelRequested;

    public SettingsPanel()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(2, 8, 24);
        ForeColor = Color.White;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        originalMaster = master;
        originalMusic = music;
        originalCoins = coins;
        originalWeapon = weapon;
        originalMonsters = monsters;
        TabStop = true;
        Cursor = Cursors.Default;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var sx = ClientSize.Width / (float)ReferenceWidth;
        var sy = ClientSize.Height / (float)ReferenceHeight;
        var scale = Math.Min(sx, sy);

        using (var background = new LinearGradientBrush(ClientRectangle,
            Color.FromArgb(5, 20, 45), Color.FromArgb(1, 5, 19), 90F))
            g.FillRectangle(background, ClientRectangle);
        DrawStars(g, sx, sy);
        using (var shade = new SolidBrush(Color.FromArgb(68, 0, 4, 17)))
            g.FillRectangle(shade, ClientRectangle);

        var frame = new RectangleF(46 * sx, 24 * sy, 1274 * sx, 716 * sy);
        DrawAngularFrame(g, frame, scale, Color.FromArgb(0, 155, 237));
        DrawCenteredText(g, "CONFIGURACIÓN", new RectangleF(0, 68 * sy, ClientSize.Width, 76 * sy),
            Math.Max(20, 47 * scale), FontStyle.Bold, Color.FromArgb(181, 232, 255));
        DrawCenteredText(g, "SISTEMA DE INMERSIÓN  ·  SONIDO", new RectangleF(0, 140 * sy, ClientSize.Width, 32 * sy),
            Math.Max(10, 17 * scale), FontStyle.Regular, Color.FromArgb(107, 205, 238));

        var panel = RefRect(206, 183, 954, 415, sx, sy);
        DrawAngularFrame(g, panel, scale, Cyan);
        DrawCenteredText(g, "AUDIO", new RectangleF(panel.X, panel.Y + 16 * sy, panel.Width, 42 * sy),
            Math.Max(14, 27 * scale), FontStyle.Bold, Color.FromArgb(124, 225, 255));
        using (var divider = new Pen(Color.FromArgb(100, 46, 186, 243), Math.Max(1, scale)))
            g.DrawLine(divider, panel.Left + 42 * sx, panel.Top + 66 * sy, panel.Right - 42 * sx, panel.Top + 66 * sy);

        DrawSlider(g, "Volumen general", master, 0, panel, sx, sy, scale);
        DrawSlider(g, "Música", music, 1, panel, sx, sy, scale);
        DrawSlider(g, "Recogida de monedas", coins, 2, panel, sx, sy, scale);
        DrawSlider(g, "Disparo del arma", weapon, 3, panel, sx, sy, scale);
        DrawSlider(g, "Sonidos de monstruos", monsters, 4, panel, sx, sy, scale);
        DrawButton(g, RefRect(471, 622, 190, 59, sx, sy), "CANCELAR", false, scale);
        DrawButton(g, RefRect(681, 622, 260, 59, sx, sy), "GUARDAR Y SALIR", true, scale);
    }

    private void DrawSlider(Graphics g, string label, int value, int index, Rectangle panel, float sx, float sy, float scale)
    {
        var rowY = panel.Top + (75 + index * 59) * sy;
        var left = panel.Left + 58 * sx;
        var right = panel.Right - 58 * sx;
        using var labelFont = new Font("Segoe UI", Math.Max(11, 20 * scale), FontStyle.Regular);
        using var valueFont = new Font("Segoe UI", Math.Max(10, 19 * scale), FontStyle.Bold);
        using var text = new SolidBrush(Color.FromArgb(235, 244, 255));
        using var cyan = new SolidBrush(Color.FromArgb(125, 224, 255));
        g.DrawString(label, labelFont, text, left, rowY);
        var valueText = $"{value}%";
        var valueSize = g.MeasureString(valueText, valueFont);
        g.DrawString(valueText, valueFont, cyan, right - valueSize.Width, rowY);

        var track = new RectangleF(left, rowY + 37 * sy, right - left, 15 * sy);
        using var trackFill = new SolidBrush(Color.FromArgb(190, 2, 15, 37));
        using var trackEdge = new Pen(Color.FromArgb(136, 95, 194, 235), Math.Max(1, scale));
        using var active = new LinearGradientBrush(track, Color.FromArgb(0, 123, 255), Color.FromArgb(25, 226, 255), 0F);
        using var glow = new SolidBrush(Color.FromArgb(64, 0, 192, 255));
        g.FillRectangle(trackFill, track);
        var fill = new RectangleF(track.X + 2 * sx, track.Y + 2 * sy,
            Math.Max(0, (track.Width - 4 * sx) * value / 100F), Math.Max(2, track.Height - 4 * sy));
        g.FillRectangle(active, fill);
        g.DrawRectangle(trackEdge, Rectangle.Round(track));
        var thumbX = track.X + track.Width * value / 100F;
        g.FillEllipse(glow, thumbX - 13 * scale, track.Y - 6 * scale, 26 * scale, 26 * scale);
        using var thumb = new SolidBrush(Color.FromArgb(73, 229, 255));
        g.FillEllipse(thumb, thumbX - 7 * scale, track.Y + track.Height / 2 - 7 * scale, 14 * scale, 14 * scale);
    }

    private static void DrawButton(Graphics g, Rectangle rect, string label, bool primary, float scale)
    {
        using var fill = new LinearGradientBrush(rect,
            primary ? Color.FromArgb(0, 103, 205) : Color.FromArgb(3, 26, 57),
            primary ? Color.FromArgb(0, 42, 103) : Color.FromArgb(3, 13, 36), 90F);
        using var edge = new Pen(primary ? Color.FromArgb(60, 218, 255) : Color.FromArgb(73, 186, 235), Math.Max(1.5F, 2 * scale));
        using var font = new Font("Segoe UI", Math.Max(10, 17 * scale), FontStyle.Bold);
        using var text = new SolidBrush(Color.FromArgb(235, 248, 255));
        var corner = Size.Round(new SizeF(15 * scale, 15 * scale));
        g.FillRoundedRectangle(fill, rect, corner);
        g.DrawRoundedRectangle(edge, rect, corner);
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, font, text, rect, centered);
    }

    private static void DrawAngularFrame(Graphics g, RectangleF rect, float scale, Color color)
    {
        var cut = 19 * scale;
        var points = new[]
        {
            new PointF(rect.Left + cut, rect.Top), new PointF(rect.Right - cut, rect.Top),
            new PointF(rect.Right, rect.Top + cut), new PointF(rect.Right, rect.Bottom - cut),
            new PointF(rect.Right - cut, rect.Bottom), new PointF(rect.Left + cut, rect.Bottom),
            new PointF(rect.Left, rect.Bottom - cut), new PointF(rect.Left, rect.Top + cut)
        };
        using var glow = new Pen(Color.FromArgb(72, color), Math.Max(5, 8 * scale));
        using var edge = new Pen(Color.FromArgb(226, color), Math.Max(1.5F, 2 * scale));
        g.DrawPolygon(glow, points);
        g.DrawPolygon(edge, points);
    }

    private static void DrawStars(Graphics g, float sx, float sy)
    {
        var random = new Random(2089);
        using var brush = new SolidBrush(Color.FromArgb(135, 91, 184, 232));
        for (var i = 0; i < 105; i++)
        {
            var x = random.Next(0, ReferenceWidth) * sx;
            var y = random.Next(0, ReferenceHeight) * sy;
            var size = (i % 9 == 0 ? 2.2F : 1.2F) * Math.Min(sx, sy);
            g.FillEllipse(brush, x, y, size, size);
        }
    }

    private static Rectangle RefRect(int x, int y, int width, int height, float sx, float sy) => new(
        (int)(x * sx), (int)(y * sy), (int)(width * sx), (int)(height * sy));

    private static void DrawCenteredText(Graphics g, string text, RectangleF bounds, float size, FontStyle style, Color color)
    {
        using var font = new Font("Segoe UI", size, style);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, brush, bounds, format);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        var point = ToReference(e.Location);
        if (new Rectangle(471, 622, 190, 59).Contains(point))
        {
            RestoreVolumes();
            CancelRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (new Rectangle(681, 622, 260, 59).Contains(point))
        {
            SaveAndExit?.Invoke(this, EventArgs.Empty);
            return;
        }

        var panel = new Rectangle(206, 183, 954, 415);
        for (var i = 0; i < 5; i++)
        {
            var track = new Rectangle(panel.X + 58, panel.Y + 112 + i * 59, panel.Width - 116, 22);
            if (!track.Contains(point)) continue;
            activeSlider = i;
            UpdateSlider(point.X, i);
            Capture = true;
            return;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (activeSlider >= 0 && e.Button.HasFlag(MouseButtons.Left)) UpdateSlider(ToReference(e.Location).X, activeSlider);
        var point = ToReference(e.Location);
        Cursor = new Rectangle(471, 622, 190, 59).Contains(point) || new Rectangle(681, 622, 260, 59).Contains(point) ||
            Enumerable.Range(0, 5).Any(i =>
                new Rectangle(264, 295 + i * 59, 838, 22).Contains(point))
            ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        activeSlider = -1;
        Capture = false;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            RestoreVolumes();
            CancelRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void UpdateSlider(int x, int index)
    {
        var value = Math.Clamp((x - 264) * 100 / 838, 0, 100);
        if (index == 0) master = value;
        else if (index == 1) music = value;
        else if (index == 2) coins = value;
        else if (index == 3) weapon = value;
        else monsters = value;
        GameAudio.SetVolumes(master, music, coins, weapon, monsters);
        Invalidate();
    }

    private void RestoreVolumes() => GameAudio.SetVolumes(originalMaster, originalMusic, originalCoins, originalWeapon, originalMonsters);

    private Point ToReference(Point point) => new(
        point.X * ReferenceWidth / Math.Max(1, ClientSize.Width),
        point.Y * ReferenceHeight / Math.Max(1, ClientSize.Height));
}
