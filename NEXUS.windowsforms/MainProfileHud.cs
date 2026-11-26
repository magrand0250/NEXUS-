namespace NEXUS.windowsforms;

using System.Drawing.Drawing2D;
using NEXUS.windowsforms.Persistence;

/// <summary>Compact account progress display shown along the bottom center of the main menu.</summary>
internal sealed class MainProfileHud : Control
{
    private const float ReferenceWidth = 375F;
    private const float ReferenceHeight = 100F;
    private readonly Image explorer;
    private ExplorerAccountProgress progress = ExplorerAccountProgress.Empty("Explorador");
    public bool ShouldDraw { get; private set; }

    public MainProfileHud()
    {
        explorer = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-player.png"));
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
    }

    public void SetProgress(ExplorerAccountProgress accountProgress)
    {
        progress = accountProgress;
        ShouldDraw = true;
        Visible = true;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) explorer.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        DrawAt(e.Graphics, new Rectangle(Point.Empty, ClientSize));
    }

    public void DrawAt(Graphics g, Rectangle bounds)
    {
        if (!ShouldDraw || bounds.Width <= 0 || bounds.Height <= 0) return;
        var state = g.Save();
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(bounds.Width / ReferenceWidth, bounds.Height / ReferenceHeight);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        var panel = new RectangleF(3, 4, 369, 92);
        var panelPoints = CutCorners(panel, 15);
        using (var glow = new Pen(Color.FromArgb(70, 0, 190, 255), 6)) g.DrawPolygon(glow, panelPoints);
        using (var fill = new LinearGradientBrush(panel, Color.FromArgb(242, 3, 23, 48), Color.FromArgb(232, 2, 11, 29), 0F))
            g.FillPolygon(fill, panelPoints);
        using (var edge = new Pen(Color.FromArgb(225, 0, 183, 255), 2)) g.DrawPolygon(edge, panelPoints);

        DrawPortrait(g);
        DrawProgress(g);
        DrawCurrencies(g);
        g.Restore(state);
    }

    private void DrawPortrait(Graphics g)
    {
        var avatar = new RectangleF(12, 15, 67, 70);
        var hex = CutCorners(avatar, 18);
        using var backing = new SolidBrush(Color.FromArgb(220, 2, 36, 76));
        using var glow = new Pen(Color.FromArgb(115, 0, 197, 255), 5);
        using var edge = new Pen(Color.FromArgb(255, 51, 207, 255), 2);
        using var avatarClip = new GraphicsPath();
        avatarClip.AddPolygon(hex);
        g.FillPolygon(backing, hex);
        g.DrawPolygon(glow, hex);
        var state = g.Save();
        g.SetClip(avatarClip);
        var source = new Rectangle(37, 0, 306, 320);
        g.DrawImage(explorer, avatar, source, GraphicsUnit.Pixel);
        g.Restore(state);
        g.DrawPolygon(edge, hex);
    }

    private void DrawProgress(Graphics g)
    {
        var level = progress.Experience / 1800 + 1;
        var current = progress.Experience % 1800;
        var explorerName = string.IsNullOrWhiteSpace(progress.ExplorerName) ? "Explorador" : progress.ExplorerName.Trim();
        using var nameFont = new Font("Segoe UI", 17F, FontStyle.Bold);
        using var levelFont = new Font("Segoe UI", 12F, FontStyle.Bold);
        using var xpFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var cyan = new SolidBrush(Color.FromArgb(72, 220, 255));
        using var white = new SolidBrush(Color.White);
        using var nameFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(explorerName, nameFont, cyan, new RectangleF(91, 5, 155, 24), nameFormat);
        g.DrawString($"LV. {level}", levelFont, white, 91, 29);

        var bar = new RectangleF(91, 51, 150, 9);
        using var track = new SolidBrush(Color.FromArgb(245, 2, 12, 29));
        using var border = new Pen(Color.FromArgb(190, 0, 181, 255), 1.5F);
        using var xp = new LinearGradientBrush(bar, Color.FromArgb(68, 229, 255), Color.FromArgb(0, 149, 255), 0F);
        g.FillRectangle(track, bar);
        g.FillRectangle(xp, bar.X, bar.Y, bar.Width * current / 1800F, bar.Height);
        g.DrawRectangle(border, bar.X, bar.Y, bar.Width, bar.Height);
        g.DrawString($"{current:N0} / 1,800 XP", xpFont, white, 91, 66);
    }

    private void DrawCurrencies(Graphics g)
    {
        using var coinFill = new LinearGradientBrush(new RectangleF(258, 16, 24, 24),
            Color.FromArgb(255, 255, 226, 117), Color.FromArgb(226, 141, 24), 45F);
        using var coinEdge = new Pen(Color.FromArgb(255, 255, 216, 105), 2);
        using var starFill = new SolidBrush(Color.FromArgb(255, 255, 199, 63));
        using var starEdge = new Pen(Color.FromArgb(255, 255, 239, 171), 1.4F);
        using var amountFont = new Font("Segoe UI", 17F, FontStyle.Bold);
        using var coinFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var gold = new SolidBrush(Color.FromArgb(255, 255, 218, 126));
        using var cyan = new SolidBrush(Color.FromArgb(162, 237, 255));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var coin = new RectangleF(258, 16, 24, 24);
        g.FillEllipse(coinFill, coin);
        g.DrawEllipse(coinEdge, coin);
        g.DrawString("N", coinFont, Brushes.White, coin, centered);
        g.DrawString(progress.Gold.ToString("N0"), amountFont, gold, new RectangleF(286, 13, 76, 30));

        var starCenter = new PointF(270, 67);
        var star = StarPoints(starCenter, 13, 6);
        g.FillPolygon(starFill, star);
        g.DrawPolygon(starEdge, star);
        g.DrawString(progress.Stars.ToString("N0"), amountFont, cyan, new RectangleF(286, 51, 76, 30));
    }

    private static PointF[] CutCorners(RectangleF rect, float cut) =>
    [
        new(rect.Left + cut, rect.Top), new(rect.Right - cut, rect.Top),
        new(rect.Right, rect.Top + cut), new(rect.Right, rect.Bottom - cut),
        new(rect.Right - cut, rect.Bottom), new(rect.Left + cut, rect.Bottom),
        new(rect.Left, rect.Bottom - cut), new(rect.Left, rect.Top + cut)
    ];

    private static PointF[] StarPoints(PointF center, float outer, float inner)
    {
        var points = new PointF[10];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = -MathF.PI / 2 + i * MathF.PI / 5;
            var radius = i % 2 == 0 ? outer : inner;
            points[i] = new PointF(center.X + MathF.Cos(angle) * radius, center.Y + MathF.Sin(angle) * radius);
        }
        return points;
    }
}
