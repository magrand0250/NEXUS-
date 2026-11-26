namespace NEXUS.windowsforms;

using System.Drawing.Drawing2D;

/// <summary>Story sequence rendered over the user's cinematic reference image.</summary>
internal sealed class CinematicPanel : UserControl
{
    private const int ReferenceWidth = 1376;
    private const int ReferenceHeight = 768;
    private const string CinematicTitle = "NEXUS: EL DESPERTAR DE UNA NUEVA REALIDAD";
    private static readonly string[] Pages =
    [
        CinematicTitle + "\n\nEn el año 2089, la humanidad alcanzó uno de sus mayores avances tecnológicos: la creación de NEXUS, un sistema capaz de conectar nuestro mundo con realidades desconocidas. Gracias a esta tecnología, la organización IRIS comenzó a realizar expediciones para explorar nuevos territorios y descubrir los secretos que escondían otras dimensiones.",
        "Sin embargo, durante una de estas exploraciones, ocurrió un accidente inesperado. Una poderosa anomalía dimensional desestabilizó el sistema y provocó la pérdida de contacto con una expedición anterior. Desde entonces, extrañas señales y fenómenos comenzaron a aparecer en las zonas afectadas.",
        "Ante esta amenaza, IRIS decide enviar a un nuevo explorador con una misión importante: investigar el origen de la anomalía, recuperar el núcleo energético perdido y encontrar respuestas sobre lo que realmente sucedió.",
        "Ahora tú eres ese explorador. Deberás recorrer territorios desconocidos, enfrentar peligros, conseguir recursos y sobrevivir a los desafíos que encontrarás en cada zona.",
        "Pero ten cuidado: no todo lo que encontrarás en estas realidades será lo que parece.\n\nTu misión comienza ahora. Bienvenido a NEXUS."
    ];

    private readonly System.Windows.Forms.Timer typewriter = new() { Interval = 24 };
    private int pageIndex;
    private int visibleCharacters;
    private bool isTyping;

    public event EventHandler? Completed;

    public CinematicPanel()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.Black;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        TabStop = true;

        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", "nexus-cinematic-frame.png");
        using (var image = Image.FromFile(imagePath)) BackgroundImage = new Bitmap(image);
        BackgroundImageLayout = ImageLayout.Stretch;

        typewriter.Tick += (_, _) =>
        {
            visibleCharacters = Math.Min(Pages[pageIndex].Length, visibleCharacters + 1);
            Invalidate();
            if (visibleCharacters >= Pages[pageIndex].Length)
            {
                isTyping = false;
                typewriter.Stop();
            }
        };
        Resize += (_, _) => Invalidate();
        StartTyping();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            typewriter.Stop();
            typewriter.Dispose();
            BackgroundImage?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void StartTyping()
    {
        isTyping = true;
        typewriter.Start();
    }

    private void Next()
    {
        if (isTyping)
        {
            visibleCharacters = Pages[pageIndex].Length;
            isTyping = false;
            typewriter.Stop();
            Invalidate();
            return;
        }

        if (pageIndex >= Pages.Length - 1)
        {
            Completed?.Invoke(this, EventArgs.Empty);
            return;
        }

        pageIndex++;
        visibleCharacters = 0;
        StartTyping();
        Invalidate();
    }

    public void Skip() => Completed?.Invoke(this, EventArgs.Empty);

    private Point ToReference(Point point) => new(
        point.X * ReferenceWidth / Math.Max(1, ClientSize.Width),
        point.Y * ReferenceHeight / Math.Max(1, ClientSize.Height));

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        var point = ToReference(e.Location);
        if (new Rectangle(905, 497, 260, 105).Contains(point)) Next();
        else if (new Rectangle(472, 680, 435, 70).Contains(point)) Skip();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var point = ToReference(e.Location);
        Cursor = new Rectangle(905, 497, 260, 105).Contains(point) || new Rectangle(472, 680, 435, 70).Contains(point)
            ? Cursors.Hand : Cursors.Default;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Skip(); return true; }
        if (keyData is Keys.Enter or Keys.Space) { Next(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scaleX = ClientSize.Width / (float)ReferenceWidth;
        var scaleY = ClientSize.Height / (float)ReferenceHeight;

        var typed = Pages[pageIndex][..visibleCharacters];
        string body;
        if (pageIndex == 0)
        {
            var titleLength = Math.Min(typed.Length, CinematicTitle.Length);
            using var titleFont = new Font("Segoe UI", Math.Max(12, 28 * scaleY), FontStyle.Bold);
            using var titleBrush = new SolidBrush(Color.FromArgb(171, 229, 255));
            var titleBounds = new RectangleF(236 * scaleX, 132 * scaleY, 880 * scaleX, 46 * scaleY);
            graphics.DrawString(typed[..titleLength], titleFont, titleBrush, titleBounds);

            var bodyStart = CinematicTitle.Length + 2;
            body = typed.Length > bodyStart ? typed[bodyStart..] : string.Empty;
        }
        else
        {
            body = typed;
        }
        using var bodyFont = new Font("Segoe UI", Math.Max(11, 24 * scaleY), FontStyle.Regular);
        using var bodyBrush = new SolidBrush(Color.FromArgb(230, 241, 255));
        using var shadow = new SolidBrush(Color.FromArgb(135, 0, 0, 0));
        var top = (pageIndex == 0 ? 190 : 144) * scaleY;
        var textBounds = new RectangleF(235 * scaleX, top, 885 * scaleX, (pageIndex == 0 ? 290 : 340) * scaleY);
        var format = new StringFormat(StringFormatFlags.LineLimit) { Trimming = StringTrimming.Word };
        graphics.DrawString(body, bodyFont, shadow, new RectangleF(textBounds.X + 1, textBounds.Y + 1, textBounds.Width, textBounds.Height), format);
        graphics.DrawString(body, bodyFont, bodyBrush, textBounds, format);

        using var pageFont = new Font("Segoe UI", Math.Max(8, 15 * scaleY), FontStyle.Bold);
        using var pageBrush = new SolidBrush(Color.FromArgb(111, 218, 255));
        graphics.DrawString($"ARCHIVO {pageIndex + 1:00} / {Pages.Length:00}", pageFont, pageBrush,
            new PointF(960 * scaleX, 68 * scaleY));

        if (pageIndex == Pages.Length - 1 && !isTyping)
        {
            PointF[] face =
            [
                P(959, 529, scaleX, scaleY), P(1117, 529, scaleX, scaleY),
                P(1140, 548, scaleX, scaleY), P(1140, 568, scaleX, scaleY),
                P(1117, 586, scaleX, scaleY), P(959, 586, scaleX, scaleY),
                P(938, 568, scaleX, scaleY), P(938, 548, scaleX, scaleY)
            ];
            using var labelFill = new LinearGradientBrush(
                new Point((int)(960 * scaleX), (int)(530 * scaleY)),
                new Point((int)(960 * scaleX), (int)(585 * scaleY)),
                Color.FromArgb(255, 4, 83, 168), Color.FromArgb(255, 2, 35, 89));
            graphics.FillPolygon(labelFill, face);
            using (var shine = new Pen(Color.FromArgb(125, 85, 226, 255), Math.Max(1, 1.5F * scaleX)))
                graphics.DrawLine(shine, P(965, 532, scaleX, scaleY), P(1112, 532, scaleX, scaleY));

            using var startFont = new Font("Segoe UI", Math.Max(10, 22 * scaleY), FontStyle.Bold);
            using var startBrush = new SolidBrush(Color.White);
            var labelBounds = new RectangleF(944 * scaleX, 532 * scaleY, 150 * scaleX, 49 * scaleY);
            using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            graphics.DrawString("EMPEZAR", startFont, startBrush, labelBounds, centered);

            using var chevrons = new Pen(Color.FromArgb(115, 232, 255), Math.Max(2, 4 * scaleX))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            graphics.DrawLines(chevrons, new[] { P(1104, 544, scaleX, scaleY), P(1120, 557, scaleX, scaleY), P(1104, 570, scaleX, scaleY) });
            graphics.DrawLines(chevrons, new[] { P(1121, 544, scaleX, scaleY), P(1137, 557, scaleX, scaleY), P(1121, 570, scaleX, scaleY) });
        }
    }

    private static PointF P(int x, int y, float scaleX, float scaleY) => new(x * scaleX, y * scaleY);
}
