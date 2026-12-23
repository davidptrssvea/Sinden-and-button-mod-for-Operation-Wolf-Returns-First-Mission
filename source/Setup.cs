using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Operation Wolf Sinden Setup")]
[assembly: AssemblyDescription("Sinden Aim 1.1 + optional button profile installer")]
[assembly: AssemblyVersion("1.2.2.0")]
[assembly: AssemblyFileVersion("1.2.2.0")]

namespace WolfSetup
{
    public sealed class SetupForm : Form
    {
        private TextBox game = new TextBox(), sinden = new TextBox(), log = new TextBox();
        private CheckBox buttons = new CheckBox();
        private Button install = new Button(), restore = new Button(), gameBrowse = new Button(), sindenBrowse = new Button();
        private bool busy;
        public SetupForm()
        {
            Text = "Operation Wolf - Sinden Setup 1.2.2";
            Font = new Font("Segoe UI", 10F); AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(770, 620); MinimumSize = new Size(790, 660);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 247, 250);
            var title = new Label { Text = "Operation Wolf + Sinden", Font = new Font("Segoe UI", 21, FontStyle.Bold), Location = new Point(25, 20), Size = new Size(710, 45) };
            var intro = new Label { Text = "Direct raw mouse aiming without DemulShooter.\nWindows / Steam, non-VR | One lightgun | Build 12197373", Location = new Point(28, 72), Size = new Size(710, 48) };
            var gameLabel = new Label { Text = "Game folder (contains OperationWolf.exe)", Location = new Point(28, 133), Size = new Size(650, 24) };
            game.SetBounds(28, 161, 600, 28); game.Text = DiscoverGame();
            gameBrowse.Text = "Browse..."; gameBrowse.SetBounds(638, 159, 100, 32); gameBrowse.Click += delegate { BrowseGame(); };
            buttons.Text = "Also install button mapping in Sinden and the game (optional)";
            buttons.SetBounds(28, 213, 710, 28); buttons.Checked = false;
            var optional = new Label { Text = "Player A: pump/offscreen trigger = reload | G = grenade | H = medkit\nSpace = cover/skip cinematic | Esc = pause | D-pad = weapons 1-4", Location = new Point(49, 246), Size = new Size(690, 47) };
            var sindenLabel = new Label { Text = "Sinden Lightgun.exe (Windows 2.08 or 2.08b / 2.8.0.2)", Location = new Point(28, 305), Size = new Size(650, 24) };
            sinden.SetBounds(28, 333, 600, 28); sinden.Text = DiscoverSinden(); sinden.Enabled = false;
            sindenBrowse.Text = "Browse..."; sindenBrowse.SetBounds(638, 331, 100, 32); sindenBrowse.Enabled = false;
            sindenBrowse.Click += delegate { using (var d = new OpenFileDialog { Filter = "Sinden|Lightgun.exe", Title = "Select Sinden Lightgun.exe" }) if (d.ShowDialog(this) == DialogResult.OK) sinden.Text = d.FileName; };
            buttons.CheckedChanged += delegate { sinden.Enabled = sindenBrowse.Enabled = buttons.Checked; };
            var note = new Label { Text = "Close the game first. Also close Sinden if you select button mapping.\nCalibration, recoil and Player B are preserved. Backups stay in the game folder.", Location = new Point(28, 377), Size = new Size(710, 47) };
            install.Text = "Install"; install.SetBounds(28, 435, 170, 40); install.Click += async delegate { await Run(false); };
            restore.Text = "Restore / uninstall"; restore.SetBounds(210, 435, 230, 40); restore.Click += async delegate { await Run(true); };
            log.SetBounds(28, 491, 710, 102); log.Multiline = true; log.ReadOnly = true; log.ScrollBars = ScrollBars.Vertical;
            log.BackColor = Color.White; log.Text = "Aim only is selected by default. Button mapping is entirely optional.";
            Controls.AddRange(new Control[] { title, intro, gameLabel, game, gameBrowse, buttons, optional, sindenLabel, sinden, sindenBrowse, note, install, restore, log });
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (busy) e.Cancel = true; };
        }
        private void BrowseGame()
        {
            using (var d = new OpenFileDialog { Filter = "Operation Wolf|OperationWolf.exe", Title = "Select the game executable: OperationWolf.exe" })
                if (d.ShowDialog(this) == DialogResult.OK) game.Text = Path.GetDirectoryName(d.FileName);
        }
        private void Append(string text) { if (IsHandleCreated) BeginInvoke((Action)delegate { log.AppendText(Environment.NewLine + text); }); }
        private async Task Run(bool remove)
        {
            string path = game.Text, gun = sinden.Text; bool mapping = buttons.Checked;
            busy = true; install.Enabled = restore.Enabled = gameBrowse.Enabled = sindenBrowse.Enabled = buttons.Enabled = game.Enabled = sinden.Enabled = false;
            log.Clear();
            try
            {
                await Task.Run(delegate
                {
                    var engine = new Engine(Engine.EmbeddedPackage()) { Log = Append };
                    if (remove) engine.Restore(path); else engine.Install(path, mapping, gun);
                });
                MessageBox.Show(this, remove ? "Restore complete. The backup remains in the game folder.\nRestart Sinden if its button bindings were restored." :
                    (mapping ? "Done! Restart Sinden to load the button bindings. Enable its white border and launch the non-VR game.\n\nThe game button profile stays active while the optional component is installed." :
                    "Done! Start Sinden and enable its white border, then launch the non-VR game.\n\nButton bindings have not been changed."), "Operation Wolf Sinden", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Append("ERROR: " + ex.Message); MessageBox.Show(this, ex.Message, "Could not complete the operation", MessageBoxButtons.OK, MessageBoxIcon.Exclamation); }
            finally { busy = false; install.Enabled = restore.Enabled = gameBrowse.Enabled = buttons.Enabled = game.Enabled = true; sinden.Enabled = sindenBrowse.Enabled = buttons.Checked; }
        }
        internal static string DiscoverGame()
        {
            var libraries = new List<string>();
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!String.IsNullOrEmpty(steam))
            {
                libraries.Add(steam);
                string file = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(file)) foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"path\"\\s*\"([^\"]+)\"")) libraries.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            foreach (string library in libraries)
            {
                string manifest = Path.Combine(library, @"steamapps\appmanifest_1852650.acf");
                if (!File.Exists(manifest)) continue;
                var match = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s*\"([^\"]+)\"");
                if (!match.Success) continue;
                string path = Path.Combine(library, "steamapps", "common", match.Groups[1].Value);
                if (File.Exists(Path.Combine(path, "OperationWolf.exe"))) return path;
            }
            return "";
        }
        internal static string DiscoverSinden()
        {
            foreach (var p in Process.GetProcessesByName("Lightgun"))
                try { return p.MainModule.FileName; } catch { }
            return "";
        }
    }
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            // Use English framework messages on localized Windows installations too.
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }
}
