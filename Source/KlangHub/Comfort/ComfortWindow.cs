using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;

namespace KlangHub.Comfort
{
    public sealed class ComfortWindow : Form
    {
        public ComfortWindow(ComfortPanel panel)
        {
            Text = Properties.Strings.Comfort_Title_Text;
            BackColor = Theme.Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(640, 720);
            MinimumSize = new Size(520, 420);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Theme.LoadTrayIcon();
            panel.Dock = DockStyle.Fill;
            Controls.Add(panel);
        }

        protected override void OnHandleCreated(System.EventArgs e)
        {
            base.OnHandleCreated(e);
            DwmChrome.Apply(this, dark: true);
        }
    }
}
