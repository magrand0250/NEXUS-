namespace NEXUS.windowsforms;

internal sealed class ExitConfirmationDialog : Form
{
    private static readonly Color DeepBlue = Color.FromArgb(4, 12, 31);
    private static readonly Color PanelBlue = Color.FromArgb(7, 20, 47);
    private static readonly Color NeonBlue = Color.FromArgb(0, 190, 255);
    private static readonly Color Amber = Color.FromArgb(255, 174, 30);

    public ExitConfirmationDialog()
    {
        Text = "NEXUS | Confirmar salida";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(390, 190);
        BackColor = DeepBlue;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F, FontStyle.Regular);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        DoubleBuffered = true;
        Padding = new Padding(2);

        var heading = new Label
        {
            Text = "¿Salir del sistema?",
            ForeColor = Amber,
            Font = new Font("Segoe UI Semibold", 14F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(92, 27)
        };

        var prompt = new Label
        {
            Text = "¿Estás seguro de que deseas desconectarte de NEXUS?",
            ForeColor = Color.FromArgb(225, 239, 255),
            Font = new Font("Segoe UI", 9.5F),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(92, 62),
            Size = new Size(270, 42)
        };

        var warning = new WarningIcon
        {
            Location = new Point(28, 48),
            Size = new Size(48, 48)
        };

        var yesButton = CreateButton("Sí", true);
        yesButton.Location = new Point(98, 128);
        yesButton.DialogResult = DialogResult.Yes;

        var noButton = CreateButton("No", false);
        noButton.Location = new Point(218, 128);
        noButton.DialogResult = DialogResult.No;

        Controls.AddRange([heading, prompt, warning, yesButton, noButton]);
        AcceptButton = yesButton;
        CancelButton = noButton;
        noButton.Select();
        Paint += DrawFrame;
    }

    private static Button CreateButton(string text, bool primary) => new()
    {
        Text = text,
        Size = new Size(104, 36),
        FlatStyle = FlatStyle.Flat,
        BackColor = primary ? Color.FromArgb(0, 65, 133) : Color.FromArgb(10, 30, 63),
        ForeColor = Color.White,
        Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
        Cursor = Cursors.Hand,
        UseVisualStyleBackColor = false,
        FlatAppearance = { BorderColor = primary ? NeonBlue : Color.FromArgb(80, 143, 202), BorderSize = 1, MouseOverBackColor = Color.FromArgb(0, 80, 153) }
    };

    private void DrawFrame(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var panel = new SolidBrush(PanelBlue);
        using var border = new Pen(Amber, 2F);
        using var inset = new Pen(Color.FromArgb(100, Amber), 1F);
        e.Graphics.FillRectangle(panel, new Rectangle(3, 3, ClientSize.Width - 6, ClientSize.Height - 6));
        e.Graphics.DrawPolygon(border, [new Point(16, 2), new Point(ClientSize.Width - 16, 2), new Point(ClientSize.Width - 2, 16), new Point(ClientSize.Width - 2, ClientSize.Height - 16), new Point(ClientSize.Width - 16, ClientSize.Height - 2), new Point(16, ClientSize.Height - 2), new Point(2, ClientSize.Height - 16), new Point(2, 16)]);
        e.Graphics.DrawLine(inset, 92, 56, ClientSize.Width - 28, 56);
    }

    private sealed class WarningIcon : Control
    {
        public WarningIcon() => DoubleBuffered = true;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Point[] triangle = [new(Width / 2, 3), new(Width - 3, Height - 4), new(3, Height - 4)];
            using var fill = new SolidBrush(Color.FromArgb(55, 255, 174, 30));
            using var outline = new Pen(Amber, 2.5F);
            e.Graphics.FillPolygon(fill, triangle);
            e.Graphics.DrawPolygon(outline, triangle);
            using var mark = new SolidBrush(Amber);
            e.Graphics.FillRectangle(mark, Width / 2 - 2, 17, 4, 14);
            e.Graphics.FillEllipse(mark, Width / 2 - 2, 34, 4, 4);
        }
    }
}
