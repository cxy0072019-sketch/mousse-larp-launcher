using System;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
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
            #if !AMD_RADEON
            var saved = ReadOptions();
            if (File.Exists(OptionsPath)) return saved.ContainsKey(EnvironmentVariable) ? saved[EnvironmentVariable] : "0";
#endif
            return File.Exists(path) && File.ReadAllText(path).Trim() == "8" ? "8" : "0";
        }

        public void Edit(Form owner)
        {
#if !AMD_RADEON
            EditNvidia(owner);
#else
            using (var dialog = new Form {
                Text = LauncherText.Get("Advanced settings", "高级设置"),
                Icon = owner.Icon,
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
#endif
        }
#if !AMD_RADEON
        private string OptionsPath { get { return Path.Combine(Path.GetDirectoryName(path), "advanced-nvidia.ini"); } }
        private static string T(string en, string zh) { return LauncherText.Get(en, zh); }

        private sealed class Setting
        {
            public readonly string Key, Label;
            public readonly string[] Values, Captions;
            public Setting(string key, string label, string values, string captions)
            {
                Key = key; Label = label; Values = values.Split('|'); Captions = captions.Split('|');
            }
        }

        private static readonly Setting[] Options = {
            new Setting("LARP_RESOLUTION", T("Output resolution","输出分辨率"),
                "|3840x2160|3440x1440|2560x1440|1920x1080|1664x936|1280x720|5120x1440",
                T("Game / F10","跟随游戏 / F10")+"|3840 × 2160 (4K)|3440 × 1440|2560 × 1440|1920 × 1080|1664 × 936|1280 × 720|5120 × 1440"),
            new Setting("LARP_MOUSE_CAMERA", T("Mouse camera","鼠标视角"), "|direct|stick",
                T("Upstream default (direct)|Direct 1:1|Emulate right stick","上游默认（直接控制）|原生 1:1|模拟右摇杆")),
            new Setting("LARP_FRAME_GENERATION", T("Frame generation","帧生成倍率"), "|off|2x|3x|4x|5x|6x",
                T("Game / F10|Off","跟随游戏 / F10|关闭")+"|2×|3×|4×|5×|6×"),
            new Setting("LARP_MFG_UNLOCKER", T("Multi-frame generation unlocker","多帧生成解锁器"), "|1|0",
                T("Game / F10|On|Off","跟随游戏 / F10|开启|关闭")),
            new Setting("LARP_FG_BACKEND", T("DLSS frame pacing","DLSS 帧生成调度"), "|ngx|streamline",
                T("Game / F10|LARP (built-in)|NVIDIA Streamline","跟随游戏 / F10|LARP（内置）|NVIDIA Streamline")),
            new Setting("LARP_KEEP_GAME_TAA", T("Game TAA with upscaling","启用超分时的游戏抗锯齿"), "|1",
                T("Automatic|Keep game TAA","自动处理|保留游戏 TAA")),
            new Setting(EnvironmentVariable, T("Pipeline wait","管线等待"), "0|8",
                T("Default wait|8 ms (experimental)","默认等待|8 ms（实验）")),
            new Setting("LARP_KEEP_GRAPHICS_PIPELINES", T("Keep warmed pipelines in RAM","预热管线驻留内存"), "|1|0",
                T("Game default (normally off)|On (64 GB+ RAM advised)|Off","游戏默认（通常关闭）|开启（建议 64 GB 以上内存）|关闭"))
        };

        private Dictionary<string,string> ReadOptions()
        {
            var result = new Dictionary<string,string>(StringComparer.Ordinal);
            if (!File.Exists(OptionsPath)) return result;
            foreach (string line in File.ReadAllLines(OptionsPath))
            {
                int pos = line.IndexOf('=');
                if (pos < 1) continue;
                string key = line.Substring(0,pos), value = line.Substring(pos + 1);
                foreach (Setting option in Options)
                    if (key == option.Key && value.Length != 0 && Array.IndexOf(option.Values, value) >= 0)
                        result[key] = value;
            }
            return result;
        }

        public void Apply(ProcessStartInfo start)
        {
            foreach (var entry in ReadOptions()) start.EnvironmentVariables[entry.Key] = entry.Value;
        }

        private void EditNvidia(Form owner)
        {
            var values = ReadOptions();
            if (!File.Exists(OptionsPath)) values[EnvironmentVariable] = ReadBudget();
            using (var window = new Form { Text = T("Advanced settings","高级设置"), Icon = owner.Icon,
                Font = new Font(LauncherText.FontFamily,10F), AutoScaleDimensions = new SizeF(96,96),
                AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new Size(570,452),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false })
            {
                var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16) };
                var rows = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top,
                    ColumnCount = 2, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var boxes = new List<ComboBox>();
                foreach (Setting option in Options)
                {
                    int row = boxes.Count;
                    var label = new Label { Text = option.Label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0,3,14,3) };
                    var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
                        AccessibleName = option.Label, Margin = new Padding(0,3,0,4) };
                    box.Items.AddRange(option.Captions);
                    string value;
                    box.SelectedIndex = values.TryGetValue(option.Key,out value) ? Math.Max(0, Array.IndexOf(option.Values,value)) : 0;
                    rows.Controls.Add(label,0,row); rows.Controls.Add(box,1,row); boxes.Add(box);
                }
                var hint = new Label { AutoSize=true, Dock=DockStyle.Fill, Margin=new Padding(0,9,0,4),
                    Text=T("Applies on next launch. Select Game / F10 to let the game control an option. Available multipliers depend on your GPU. Streamline requires its DLLs.",
                           "保存后下次启动生效。选「跟随游戏 / F10」可在游戏内调整。可用倍率取决于显卡和运行组件；Streamline 需另备配套 DLL。") };
                rows.Controls.Add(hint,0,boxes.Count); rows.SetColumnSpan(hint,2);
                body.Controls.Add(rows);
                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8), WrapContents = true };
                var cancel = new Button { Text=T("Cancel","取消"), AutoSize=true, DialogResult=DialogResult.Cancel };
                var save = new Button { Text=T("Save","保存"), AutoSize=true, DialogResult=DialogResult.OK };
                var reset = new Button { Text=T("Restore defaults","还原默认"), AutoSize=true };
                reset.Click += delegate { foreach(var box in boxes) box.SelectedIndex=0; };
                footer.Controls.AddRange(new Control[]{cancel,save,reset});
                window.Controls.Add(body); window.Controls.Add(footer); window.AcceptButton=save; window.CancelButton=cancel;
                if (window.ShowDialog(owner) != DialogResult.OK) return;
                var lines = new List<string>();
                for (int i=0; i<boxes.Count; i++)
                {
                    string value=Options[i].Values[boxes[i].SelectedIndex];
                    if (value.Length>0) lines.Add(Options[i].Key+"="+value);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp=OptionsPath+"."+Guid.NewGuid().ToString("N")+".tmp";
                try {
                    File.WriteAllLines(temp,lines);
                    if (File.Exists(OptionsPath)) File.Replace(temp,OptionsPath,null);
                    else File.Move(temp,OptionsPath);
                } finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }
#endif
    }
}
