using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace LarpLauncher
{
    internal sealed partial class LauncherWindow
    {
        private static readonly Color Surface = Color.FromArgb(22, 25, 34);
        private static readonly Color Field = Color.FromArgb(35, 40, 54);
        private static readonly Color Border = Color.FromArgb(63, 72, 94);
        private static readonly Color Primary = Color.FromArgb(241, 244, 249);
        private static readonly Color Muted = Color.FromArgb(181, 190, 208);
        private static readonly Color Accent = Color.FromArgb(46, 84, 149);

        private void BuildLayout()
        {
            Text = LauncherText.Get("Mousse LARP Launcher ", "Mousse LARP 启动器 ") + LauncherBuild.Version + " | " + LauncherBuild.Gpu;
            Font = new Font(LauncherText.FontFamily, 10F);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            BackColor = Surface;
            ForeColor = Primary;

            Caption(LauncherText.Get("LARP Launcher", "LARP 游戏启动器"), 31, 23, 24F, Primary, true);
            Caption("Windows | " + LauncherBuild.Gpu, 33, 96, 10F, Muted, false);
            Caption(LauncherText.Get("Game folder", "游戏目录"), 33, 145, 10F, Primary, true);
            PathRow(path, browse, LauncherText.Get("Game folder", "游戏目录"), 181);
            Caption(LauncherText.Get("Select the folder containing game_scarlett_master.exe.", "选择包含 game_scarlett_master.exe 的文件夹。"), 33, 226, 9F, Muted, false);
            Caption(RuntimeInstallation.IsEmbedded ? LauncherText.Get("LARP is included.", "已内置 LARP 运行组件。") : LauncherText.Get("First start downloads the LARP runtime.", "首次启动会自动下载 LARP 运行组件。"), 33, 254, 9F, Muted, false);

            Preset(seriesX, 33);
            Preset(seriesS, 233);
            Caption(GraphicsMemory.ProfileHint(dedicatedGiB), 33, 340, 9F, Muted, false);
            intro.Location = new Point(33, 380);
            fullscreen.Location = new Point(198, 380);
            menyoo.Location = new Point(33, 415);
            Controls.Add(intro);
            Controls.Add(fullscreen);
            Controls.Add(menyoo);

            Button(launch, 33, 458, 237, 42, true);
            Button(log, 284, 458, 150, 42, false);
            Button(advanced, 448, 458, 175, 42, false);
            status.ForeColor = Muted;
            status.SetBounds(33, 512, 724, 47);
            status.AccessibleName = LauncherText.Get("Launch status", "启动状态");
            Controls.Add(status);
#if AMD_RADEON
            ClientSize = new Size(1120, 581);
#else
            shaderHeapStatus.ForeColor = Muted;
            shaderHeapStatus.SetBounds(33, 561, 724, 32);
            shaderHeapStatus.AccessibleName = LauncherText.Get("NVIDIA shader heap status", "NVIDIA 着色器堆状态");
            Controls.Add(shaderHeapStatus);
            Button(setShaderHeap1, 33, 600, 164, 38, false);
            Button(setShaderHeap2, 210, 600, 164, 38, false);
            Button(restoreShaderHeap, 387, 600, 185, 38, false);
            ClientSize = new Size(1120, 659);
#endif
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var cover = new ArtworkPanel { TabStop = false };
            cover.SetBounds(782, 0, ClientSize.Width - 782, ClientSize.Height);
            Controls.Add(cover);
        }

        private void Caption(string value, int x, int y, float size, Color color, bool bold)
        {
            Controls.Add(new Label {
                Text = value, Location = new Point(x, y), AutoSize = true, ForeColor = color,
                Font = new Font(LauncherText.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular)
            });
        }

        private void PathRow(TextBox field, Button select, string name, int y)
        {
            field.AccessibleName = name;
            field.BackColor = Field;
            field.ForeColor = Primary;
            field.BorderStyle = BorderStyle.FixedSingle;
            field.SetBounds(33, y + 3, 565, 32);
            Controls.Add(field);
            select.AccessibleName = LauncherText.Get("Browse for ", "浏览") + name;
            Button(select, 612, y, 145, 37, false);
        }

        private void Button(Button button, int x, int y, int width, int height, bool primary)
        {
            button.AutoSize = false;
            button.SetBounds(x, y, width, height);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = primary ? Accent : Border;
            button.BackColor = primary ? Accent : Field;
            button.ForeColor = Primary;
            button.UseVisualStyleBackColor = false;
            Controls.Add(button);
        }

        private void Preset(RadioButton button, int x)
        {
            button.Appearance = Appearance.Button;
            button.AutoSize = false;
            button.SetBounds(x, 293, 187, 40);
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.CheckedBackColor = Accent;
            button.FlatAppearance.BorderColor = Border;
            button.BackColor = Field;
            button.ForeColor = Primary;
            Controls.Add(button);
        }

        private sealed class ArtworkPanel : Control
        {
            private readonly Image artwork;

            public ArtworkPanel()
            {
                DoubleBuffered = true;
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Mousse.Cover.png"))
                using (Image source = Image.FromStream(stream)) artwork = new Bitmap(source);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width == 0 || Height == 0) return;
                float scale = Math.Max((float)Width / artwork.Width, (float)Height / artwork.Height);
                float width = artwork.Width * scale;
                float height = artwork.Height * scale;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(artwork, new RectangleF((Width - width) * 0.62f, (Height - height) / 2, width, height));
                using (var edge = new LinearGradientBrush(new Rectangle(0, 0, 45, Height), Surface,
                    Color.FromArgb(0, Surface), LinearGradientMode.Horizontal))
                    e.Graphics.FillRectangle(edge, 0, 0, 45, Height);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) artwork.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
