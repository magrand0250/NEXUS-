namespace NEXUS.windowsforms;

using System.Drawing.Drawing2D;
using System.Threading;

internal sealed class LoadingScreenForm : Form
{
    private const int ReferenceWidth = 1100;
    private const int ReferenceHeight = 614;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 50 };
    private readonly Image loadingAnimation;
    private Bitmap? renderedBackground;
    private int progress;
    private int frameInvalidationQueued;

    public LoadingScreenForm()
    {
        Text = "NEXUS | Cargando sistema";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 614);
        BackColor = Color.FromArgb(3, 10, 27);
        ForeColor = Color.White;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        ShowInTaskbar = false;

        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-loading.gif");
        loadingAnimation = Image.FromFile(imagePath);
        ImageAnimator.Animate(loadingAnimation, LoadingFrameChanged);

        timer.Tick += (_, _) =>
        {
            if (progress < 100)
            {
                progress++;
                Invalidate();
                if (progress == 100) timer.Interval = 450;
                return;
            }
            timer.Stop();
            DialogResult = DialogResult.OK;
            Close();
        };
        FormClosed += (_, _) =>
        {
            ImageAnimator.StopAnimate(loadingAnimation, LoadingFrameChanged);
            loadingAnimation.Dispose();
            renderedBackground?.Dispose();
            timer.Dispose();
        };
    }

    public void StartLoading()
    {
        RenderCurrentFrame();
        if (!timer.Enabled && !IsDisposed) timer.Start();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (renderedBackground is null)
        {
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
            e.Graphics.DrawImage(loadingAnimation, ClientRectangle);
            return;
        }

        // The GIF frame is cached at native resolution. Scale that small bitmap
        // to the current window on paint, so resizing never delays frame decode.
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.DrawImage(renderedBackground, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var sx = ClientSize.Width / (float)ReferenceWidth;
        var sy = ClientSize.Height / (float)ReferenceHeight;
        // Match the hexagonal loading rail already built into the reference GIF.
        // Painting the whole rail hides its baked-in 72% fill cleanly, so the
        // animated value is the only progress indicator visible.
        var bar = Scale(new Rectangle(207, 460, 605, 46), sx, sy);
        using var railPath = BeveledRail(bar, 21 * Math.Min(sx, sy));
        using var railFill = new SolidBrush(Color.FromArgb(255, 0, 9, 27));
        using var edgeGlow = new Pen(Color.FromArgb(100, 0, 192, 255), Math.Max(4, 7 * sx));
        using var edge = new Pen(Color.FromArgb(255, 0, 205, 255), Math.Max(1.5F, 2.2F * sx));
        g.FillPath(railFill, railPath);

        var insetX = (int)(14 * sx);
        var insetY = (int)(8 * sy);
        var inner = new Rectangle(bar.X + insetX, bar.Y + insetY,
            Math.Max(1, bar.Width - insetX * 2), Math.Max(1, bar.Height - insetY * 2));
        using var innerRailPath = BeveledRail(inner, 10 * Math.Min(sx, sy));
        using (var innerFill = new LinearGradientBrush(inner,
            Color.FromArgb(255, 0, 30, 69), Color.FromArgb(255, 0, 8, 28), LinearGradientMode.Vertical))
            g.FillPath(innerFill, innerRailPath);

        var fillWidth = Math.Max(0, inner.Width * progress / 100);
        if (fillWidth > 0)
        {
            var fillBounds = new Rectangle(inner.X, inner.Y, fillWidth, inner.Height);
            using var fillPath = BeveledRail(fillBounds, Math.Min(10 * Math.Min(sx, sy), fillBounds.Width / 3F));
            using var fill = new LinearGradientBrush(fillBounds,
                Color.FromArgb(68, 232, 255), Color.FromArgb(0, 139, 255), LinearGradientMode.Horizontal);
            var clippedState = g.Save();
            g.SetClip(innerRailPath);
            g.FillPath(fill, fillPath);
            using var stripePen = new Pen(Color.FromArgb(80, 198, 252, 255), Math.Max(2, 5 * sx));
            var stripeSpacing = Math.Max(12, (int)(19 * sx));
            for (var x = fillBounds.Left - fillBounds.Height; x < fillBounds.Right; x += stripeSpacing)
                g.DrawLine(stripePen, x, fillBounds.Bottom, x + fillBounds.Height, fillBounds.Top);
            g.Restore(clippedState);
        }
        g.DrawPath(edgeGlow, railPath);
        g.DrawPath(edge, railPath);

        // A small beveled badge covers the static percentage baked into the GIF
        // and makes the live value look like part of the same HUD.
        var percent = Scale(new Rectangle(817, 459, 81, 43), sx, sy);
        using var percentPath = BeveledRail(percent, 10 * Math.Min(sx, sy));
        using var percentBacking = new LinearGradientBrush(percent,
            Color.FromArgb(238, 5, 34, 73), Color.FromArgb(245, 2, 14, 38), LinearGradientMode.Vertical);
        using var percentEdge = new Pen(Color.FromArgb(235, 0, 194, 255), Math.Max(1, 1.4F * sx));
        g.FillPath(percentBacking, percentPath);
        g.DrawPath(percentEdge, percentPath);
        using var percentFont = new Font("Segoe UI", Math.Max(12, 28 * sy), FontStyle.Bold, GraphicsUnit.Pixel);
        using var percentBrush = new SolidBrush(Color.FromArgb(228, 246, 255));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString($"{progress}%", percentFont, percentBrush, percent, centered);
    }

    private void LoadingFrameChanged(object? sender, EventArgs e)
    {
        if (IsDisposed || Disposing || !IsHandleCreated || Interlocked.Exchange(ref frameInvalidationQueued, 1) != 0)
            return;
        try
        {
            BeginInvoke((Action)(() =>
            {
                Interlocked.Exchange(ref frameInvalidationQueued, 0);
                if (IsDisposed || Disposing) return;
                RenderCurrentFrame();
            }));
        }
        catch (InvalidOperationException) { Interlocked.Exchange(ref frameInvalidationQueued, 0); }
    }

    private void RenderCurrentFrame()
    {
        if (IsDisposed || Disposing || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        ImageAnimator.UpdateFrames(loadingAnimation);
        var next = new Bitmap(ReferenceWidth, ReferenceHeight, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(next))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(loadingAnimation, new Rectangle(0, 0, ReferenceWidth, ReferenceHeight));
        }

        var previous = renderedBackground;
        renderedBackground = next;
        previous?.Dispose();
        Invalidate();
    }

    private static Rectangle Scale(Rectangle rect, float sx, float sy) => new(
        (int)(rect.X * sx), (int)(rect.Y * sy), (int)(rect.Width * sx), (int)(rect.Height * sy));

    private static GraphicsPath BeveledRail(Rectangle bounds, float bevel)
    {
        var path = new GraphicsPath();
        var cut = Math.Min(bevel, Math.Min(bounds.Width / 3F, bounds.Height / 2F));
        path.AddPolygon(new[]
        {
            new PointF(bounds.Left + cut, bounds.Top),
            new PointF(bounds.Right - cut, bounds.Top),
            new PointF(bounds.Right, bounds.Top + bounds.Height / 2F),
            new PointF(bounds.Right - cut, bounds.Bottom),
            new PointF(bounds.Left + cut, bounds.Bottom),
            new PointF(bounds.Left, bounds.Top + bounds.Height / 2F)
        });
        return path;
    }
}
