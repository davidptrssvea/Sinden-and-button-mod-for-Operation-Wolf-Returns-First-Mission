using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WolfSetup;
public static class UITests
{
    [STAThread]
    public static void Main(string[] args)
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new SetupForm())
        {
            form.CreateControl(); form.PerformLayout();
            foreach (Control control in form.Controls) { var handle = control.Handle; control.PerformLayout(); }
            var option = form.Controls.OfType<CheckBox>().Single();
            if (option.Checked) throw new Exception("Optional controls enabled by default");
            var gun = form.Controls.OfType<TextBox>().Where(t => !t.Multiline && !t.Enabled).Single();
            option.Checked = true;
            if (!gun.Enabled) throw new Exception("Sinden selector did not enable");
            option.Checked = false;
            if (gun.Enabled) throw new Exception("Sinden selector did not disable");
            if (option.Text != "Also install button mapping in Sinden and the game (optional)")
                throw new Exception("Unexpected option label");
            if (!form.Controls.OfType<Button>().Any(b => b.Text == "Install") ||
                !form.Controls.OfType<Button>().Any(b => b.Text == "Restore / uninstall"))
                throw new Exception("Expected English action labels");
            foreach (Control control in form.Controls)
                if (control is Label || control is CheckBox || control is Button)
                {
                    var measured = TextRenderer.MeasureText(control.Text, control.Font,
                        new Size(Int32.MaxValue, Int32.MaxValue), TextFormatFlags.NoPadding);
                    int allowance = control is CheckBox ? 24 : 0;
                    if (measured.Width + allowance > control.Width || measured.Height > control.Height)
                        throw new Exception("Label may be clipped: " + control.Text);
                }
            Console.WriteLine("PASS optional unchecked by default; Sinden selector follows checkbox; English action labels fit the form model. No desktop click-through test.");
        }
    }
}
