using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LarpLauncher
{
    internal sealed class PipelineWaitSettings
    {
        public const string EnvironmentVariable = "LARP_PIPELINE_WAIT_MS";

#if AMD_RADEON
        private const string FileName = "pipeline-wait-amd.txt";
#else
        private const string FileName = "pipeline-wait-nvidia.txt";
#endif

        private readonly string path;

        public PipelineWaitSettings(string profileDirectory)
        {
            path = Path.Combine(profileDirectory, FileName);
        }

        public string ReadBudget()
        {
            return File.Exists(path) && File.ReadAllText(path).Trim() == "8" ? "8" : "0";
        }

        public void Edit(IWin32Window owner)
        {
            using (var dialog = new Form {
                Text = LauncherText.Get("Advanced settings", "高级设置"),
                AutoScaleDimensions = new SizeF(96F, 96F), AutoScaleMode = AutoScaleMode.Dpi,
                Font = new Font(LauncherText.FontFamily, 10F), ClientSize = new Size(440, 200),
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var title = new Label { Text = LauncherText.Get("Pipeline wait", "管线等待"), AutoSize = true, Location = new Point(18, 16) };
                var standard = new RadioButton { Text = LauncherText.Get("Default wait", "默认等待"), AutoSize = true, Location = new Point(18, 44) };
                var experimental = new RadioButton { Text = LauncherText.Get("8 ms (experimental)", "8 ms（实验）"), AutoSize = true, Location = new Point(18, 72) };
                var help = new Label {
                    Text = LauncherText.Get("May reduce compilation hitches in new areas.", "可尝试缓解进入新区域时的编译卡顿。"),
                    AutoSize = true, Location = new Point(18, 105)
                };
                var restart = new Label {
                    Text = LauncherText.Get("Applies the next time you start the game.", "下次启动游戏生效。"),
                    AutoSize = true, Location = new Point(18, 127)
                };
                var save = new Button { Text = LauncherText.Get("Save", "保存"), DialogResult = DialogResult.OK, Location = new Point(245, 155), Size = new Size(82, 30) };
                var cancel = new Button { Text = LauncherText.Get("Cancel", "取消"), DialogResult = DialogResult.Cancel, Location = new Point(337, 155), Size = new Size(82, 30) };
                dialog.Controls.AddRange(new Control[] { title, standard, experimental, help, restart, save, cancel });
                experimental.Checked = ReadBudget() == "8";
                standard.Checked = !experimental.Checked;
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, experimental.Checked ? "8" : "0");
            }
        }
    }
}
