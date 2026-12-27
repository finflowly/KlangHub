using System;
using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class LogConsole : RichTextBox
    {
        private const int TimeLength = 12;

        public LogConsole()
        {
            BorderStyle = BorderStyle.None;
            ReadOnly = true;
            HideSelection = false;
            DetectUrls = false;
            BackColor = Theme.Ink2;
            ForeColor = Theme.Ivory;
            Font = Ui.Font(this, Face.Mono, 13.5f);
            ScrollBars = RichTextBoxScrollBars.Vertical;
        }

        internal static Color ColorOf(string line)
        {
            if (line.Length < TimeLength + 5)
                return Theme.Ivory;

            return line.Substring(TimeLength, 5) switch
            {
                " ERR " => Theme.Ember,
                " WRN " => Theme.Amber,
                _ => Theme.Blend(Theme.Ivory, Theme.Slate, 0.4f),
            };
        }

        public void Append(string line)
        {
            int time = Math.Min(TimeLength, line.Length);
            Write(line[..time], Theme.Slate2);
            Write(line[time..], ColorOf(line));
        }

        private void Write(string text, Color color)
        {
            Select(TextLength, 0);
            SelectionColor = color;
            AppendText(text);
        }
    }
}
