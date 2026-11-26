namespace NEXUS.windowsforms;

using System.Drawing.Drawing2D;

/// <summary>Pause overlay built from the pause and exit artwork supplied for NEXUS.</summary>
internal sealed class PauseMenuForm : UserControl
{
    private static readonly Color Neon = Color.FromArgb(0, 183, 255);
    private readonly Action openSettings;
    private readonly Image? backgroundSnapshot;
    private readonly Image pauseArtwork;
    private readonly Image exitArtwork;
    private bool confirmingExit;

    public event EventHandler? ContinueRequested;
    public event EventHandler? ReturnToMenuRequested;
    public event EventHandler? ExitRequested;

    public PauseMenuForm(Action openSettings, Image? backgroundSnapshot)
    {
        this.openSettings = openSettings;
        this.backgroundSnapshot = backgroundSnapshot;
        pauseArtwork = LoadAsset("nexus-pause-panel.png");
        exitArtwork = LoadAsset("nexus-exit-confirmation.png");

        Dock = DockStyle.Fill;
        BackColor = Color.Transparent;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        ForeColor = Color.White;
        MouseClick += HandlePauseClick;
        MouseMove += HandlePauseMove;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            backgroundSnapshot?.Dispose();
            pauseArtwork.Dispose();
            exitArtwork.Dispose();
        }
        base.Dispose(disposing);
    }

    private void HandlePauseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        Focus();
        if (confirmingExit)
        {
            var bounds = ExitArtworkBounds();
            var x = (e.X - bounds.X) * exitArtwork.Width / Math.Max(1, bounds.Width);
            var y = (e.Y - bounds.Y) * exitArtwork.Height / Math.Max(1, bounds.Height);
            if (new Rectangle(88, 119, 140, 39).Contains(x, y)) ExitRequested?.Invoke(this, EventArgs.Empty);
            else if (new Rectangle(241, 119, 139, 39).Contains(x, y)) RestorePauseMenu();
            return;
        }

        var panel = PauseArtworkBounds();
        var px = (e.X - panel.X) * pauseArtwork.Width / Math.Max(1, panel.Width);
        var py = (e.Y - panel.Y) * pauseArtwork.Height / Math.Max(1, panel.Height);
        if (new Rectangle(46, 61, 224, 33).Contains(px, py)) ContinueRequested?.Invoke(this, EventArgs.Empty);
        else if (new Rectangle(46, 100, 224, 33).Contains(px, py)) openSettings();
        else if (new Rectangle(46, 139, 224, 33).Contains(px, py)) ReturnToMenuRequested?.Invoke(this, EventArgs.Empty);
        else if (new Rectangle(46, 178, 224, 33).Contains(px, py)) ShowExitConfirmation();
    }

    private void HandlePauseMove(object? sender, MouseEventArgs e)
    {
        if (confirmingExit)
        {
            var bounds = ExitArtworkBounds();
            var x = (e.X - bounds.X) * exitArtwork.Width / Math.Max(1, bounds.Width);
            var y = (e.Y - bounds.Y) * exitArtwork.Height / Math.Max(1, bounds.Height);
            Cursor = new Rectangle(88, 119, 140, 39).Contains(x, y) || new Rectangle(241, 119, 139, 39).Contains(x, y) ? Cursors.Hand : Cursors.Default;
            return;
        }
        var panel = PauseArtworkBounds();
        var xPause = (e.X - panel.X) * pauseArtwork.Width / Math.Max(1, panel.Width);
        var yPause = (e.Y - panel.Y) * pauseArtwork.Height / Math.Max(1, panel.Height);
        Cursor = Enumerable.Range(0, 4).Any(i => new Rectangle(46, 61 + i * 39, 224, 33).Contains(xPause, yPause)) ? Cursors.Hand : Cursors.Default;
    }

    private void ShowExitConfirmation()
    {
        confirmingExit = true;
        Invalidate();
    }

    private void RestorePauseMenu()
    {
        confirmingExit = false;
        Invalidate();
    }

    private Rectangle PauseArtworkBounds()
    {
        var panelWidth = Math.Min(440, Math.Max(300, (int)(ClientSize.Width * 0.42)));
        var panelHeight = (int)(panelWidth * (pauseArtwork.Height / (float)pauseArtwork.Width));
        var panelLeft = (ClientSize.Width - panelWidth) / 2;
        var panelTop = (ClientSize.Height - panelHeight) / 2;
        return new Rectangle(panelLeft, panelTop, panelWidth, panelHeight);
    }

    private Rectangle ExitArtworkBounds()
    {
        var width = Math.Min(500, Math.Max(360, (int)(ClientSize.Width * 0.46)));
        var height = (int)(width * (exitArtwork.Height / (float)exitArtwork.Width));
        return new Rectangle((ClientSize.Width - width) / 2, (ClientSize.Height - height) / 2, width, height);
    }

    private static Image LoadAsset(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", name);
        using var image = Image.FromFile(path);
        return new Bitmap(image);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (confirmingExit) RestorePauseMenu();
            else ContinueRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (backgroundSnapshot is not null)
            graphics.DrawImage(backgroundSnapshot, ClientRectangle);
        using var shade = new SolidBrush(Color.FromArgb(166, 1, 7, 23));
        graphics.FillRectangle(shade, ClientRectangle);

        if (!confirmingExit)
        {
            graphics.DrawImage(pauseArtwork, PauseArtworkBounds());
        }
        else
        {
            graphics.DrawImage(exitArtwork, ExitArtworkBounds());
        }

        if (!confirmingExit)
        {
            using var frame = new Pen(Color.FromArgb(0, 160, 255), 2);
            using var glow = new Pen(Color.FromArgb(90, 0, 125, 255), 8);
            var edge = 8;
            var cut = 26;
            var border = new[]
            {
                new Point(edge + cut, edge), new Point(ClientSize.Width - edge - cut, edge),
                new Point(ClientSize.Width - edge, edge + cut), new Point(ClientSize.Width - edge, ClientSize.Height - edge - cut),
                new Point(ClientSize.Width - edge - cut, ClientSize.Height - edge), new Point(edge + cut, ClientSize.Height - edge),
                new Point(edge, ClientSize.Height - edge - cut), new Point(edge, edge + cut), new Point(edge + cut, edge)
            };
            graphics.DrawLines(glow, border);
            graphics.DrawLines(frame, border);
        }
    }
}
