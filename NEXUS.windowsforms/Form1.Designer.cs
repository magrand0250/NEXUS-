#nullable enable

namespace NEXUS.windowsforms;

partial class Form1
{
    private System.ComponentModel.IContainer? components;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        var resources = new System.ComponentModel.ComponentResourceManager(typeof(Form1));
        SuspendLayout();

        BackgroundImage = (Image?)resources.GetObject("$this.BackgroundImage");
        BackgroundImageLayout = ImageLayout.Stretch;
        BackColor = Color.Black;
        ClientSize = new Size(800, 450);
        MinimumSize = new Size(720, 430);
        FormBorderStyle = FormBorderStyle.Sizable;
        KeyPreview = true;
        Name = "NexusMainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "NEXUS | Sistema de inmersión";
        WindowState = FormWindowState.Normal;
        ResumeLayout(false);
    }
}
