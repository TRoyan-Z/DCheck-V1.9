using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("DCheck")]
[assembly: AssemblyProduct("DCheck")]
[assembly: AssemblyCompany("TRoyan_Z")]
[assembly: AssemblyCopyright("Copyright © TRoyan_Z 2026")]
[assembly: AssemblyVersion("1.9.0.0")]

class DriveTarget
{
    public string DisplayName { get; set; }
    public string TargetPath { get; set; }
    public long FreeBytes { get; set; }
    public long TotalBytes { get; set; }
    public string DetectedOS { get; set; }
    public override string ToString() { return DisplayName; }
}

class DCheckForm : Form
{
    public static bool ClassicMode = false;
    const string Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-=!@#$%^&*()_+";
    const int BlockSize = 1024 * 1024;

    ComboBox cmbDrives = new ComboBox { Location = new Point(20, 56), Width = 258, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(245, 247, 250), ForeColor = Color.Black };
    Label lblOsInfo = new Label { Text = "ОС: сканирование...", Location = new Point(20, 86), Width = 392, Height = 20, ForeColor = Color.FromArgb(145, 225, 255), BackColor = Color.Transparent, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
    TextBox txtSize = new TextBox { Text = "130", Location = new Point(20, 114), Width = 85, BackColor = Color.FromArgb(245, 247, 250), ForeColor = Color.Black, BorderStyle = BorderStyle.FixedSingle };
    CheckBox chkSpeed = new CheckBox { Text = "Контроль скорости SSD (<15 МБ/с = фейк)", Checked = true, Location = new Point(20, 149), Width = 392, ForeColor = Color.FromArgb(225, 232, 240), BackColor = Color.Transparent };
    SkeuoProgress bar = new SkeuoProgress { Location = new Point(20, 178), Size = new Size(392, 26) };
    Label lbl = new Label { Text = "Готов к проверке.", Location = new Point(20, 214), Width = 270, ForeColor = Color.FromArgb(215, 225, 235), BackColor = Color.Transparent };

    SkeuoButton btnRefresh, btnVm, btnStart, btnStop, btnMap, btnClose, btnMin;
    SectorMapForm mapWindow;
    volatile bool stop = false;
    bool dragging = false;
    Point dragOffset;

    [STAThread]
    static void Main()
    {
        DCheckLogger.InitCrashHandler();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new DCheckForm());
    }

    public DCheckForm()
    {
        Text = "DCheck v1.9";
        Size = new Size(432, 256);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.5f);
        Icon = CreateAppIcon();

        Beep(600, 60); Beep(900, 80);

        btnMin = new SkeuoButton("—", new Point(362, 8), new Size(28, 26), Color.FromArgb(75, 85, 100));
        btnClose = new SkeuoButton("✕", new Point(395, 8), new Size(28, 26), Color.FromArgb(195, 50, 50));
        btnMin.Click += (s, e) => { WindowState = FormWindowState.Minimized; };
        btnClose.Click += (s, e) => { Close(); };

        MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && e.Y <= 42) { dragging = true; dragOffset = e.Location; } };
        MouseMove += (s, e) => { if (dragging) Location = new Point(Left + e.X - dragOffset.X, Top + e.Y - dragOffset.Y); };
        MouseUp += (s, e) => { dragging = false; };

        btnRefresh = new SkeuoButton("↻", new Point(284, 55), new Size(32, 26), Color.FromArgb(80, 95, 115));
        btnVm = new SkeuoButton("Образ ВМ...", new Point(322, 55), new Size(90, 26), Color.FromArgb(85, 105, 135));
        btnStart = new SkeuoButton("▶ Старт", new Point(115, 111), new Size(142, 30), Color.FromArgb(46, 158, 86));
        btnStop = new SkeuoButton("■ Стоп", new Point(265, 111), new Size(147, 30), Color.FromArgb(196, 58, 58)) { Enabled = false };
        btnMap = new SkeuoButton("Карта секторов", new Point(296, 210), new Size(116, 26), Color.FromArgb(65, 115, 175));

        btnRefresh.Click += (s, e) => { LoadDrives(); lbl.Text = "Список томов обновлён."; };
        cmbDrives.SelectedIndexChanged += (s, e) => OnTargetChanged();
        btnVm.Click += BtnVm_Click;
        txtSize.KeyPress += (s, e) => Beep(750, 15);
        btnStop.Click += (s, e) => { stop = true; };
        btnStart.Click += StartClick;
        btnMap.Click += OpenSectorMap;

        Controls.AddRange(new Control[] { btnMin, btnClose, cmbDrives, btnRefresh, btnVm, lblOsInfo, txtSize, btnStart, btnStop, chkSpeed, bar, lbl, btnMap });
        LoadDrives();
    }

    void OpenSectorMap(object sender, EventArgs e)
    {
        if (mapWindow == null || mapWindow.IsDisposed)
        {
            long gb = 130;
            long.TryParse(txtSize.Text.Trim(), out gb);
            mapWindow = new SectorMapForm(Math.Max(1, gb));
        }
        mapWindow.Show(this);
        mapWindow.BringToFront();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClassicMode) return;

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(62, 70, 82), Color.FromArgb(30, 35, 42), 90f))
            g.FillRectangle(bg, ClientRectangle);

        Rectangle header = new Rectangle(1, 1, ClientSize.Width - 2, 41);
        using (var hb = new LinearGradientBrush(header, Color.FromArgb(95, 108, 126), Color.FromArgb(46, 52, 62), 90f))
            g.FillRectangle(hb, header);
        using (var gloss = new SolidBrush(Color.FromArgb(38, 255, 255, 255)))
            g.FillRectangle(gloss, 1, 1, ClientSize.Width - 2, 20);

        g.DrawLine(new Pen(Color.FromArgb(20, 24, 30)), 0, 42, ClientSize.Width, 42);
        g.DrawLine(new Pen(Color.FromArgb(110, 125, 145)), 1, 43, ClientSize.Width - 2, 43);
        g.DrawRectangle(new Pen(Color.FromArgb(105, 118, 138), 1), 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);

        g.DrawIcon(this.Icon, new Rectangle(12, 9, 24, 24));
        using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            g.DrawString("DCheck v1.9", f, Brushes.White, 42, 11);
    }

    void LoadDrives()
    {
        cmbDrives.Items.Clear();
        foreach (DriveInfo d in DriveInfo.GetDrives())
        {
            if (!d.IsReady) continue;
            long totalGb = d.TotalSize / (1024L * 1024L * 1024L);
            long freeGb = d.AvailableFreeSpace / (1024L * 1024L * 1024L);
            string vol = string.IsNullOrEmpty(d.VolumeLabel) ? "Локальный диск" : d.VolumeLabel;
            string os = DetectOSByRootFolders(d.RootDirectory.FullName);

            cmbDrives.Items.Add(new DriveTarget
            {
                DisplayName = string.Format("{0} [{1}] — Свободно {2} / {3} ГБ ({4})", d.Name, vol, freeGb, totalGb, d.DriveFormat),
                TargetPath = Path.Combine(d.Name, "dcheck_test.txt"),
                FreeBytes = d.AvailableFreeSpace,
                TotalBytes = d.TotalSize,
                DetectedOS = os
            });
        }
        if (cmbDrives.Items.Count > 0)
            cmbDrives.SelectedIndex = cmbDrives.Items.Count - 1;
    }

    static string DetectOSByRootFolders(string rootPath)
    {
        try
        {
            string[] dirs = Directory.GetDirectories(rootPath);
            List<string> found = new List<string>();
            foreach (string fullDir in dirs)
            {
                string name = Path.GetFileName(fullDir);
                string up = name.ToUpperInvariant();
                if (up == "WINDOWS") found.Add("Windows");
                else if (up == "MINT" || up == "LINUXMINT") found.Add("Linux Mint");
                else if (up == "VMNBOOST") found.Add("VMNBoost");
                else if (up == "MACLIN" || up == "N5OS" || up == "UBUNTU" || up == "DEBIAN" || up == "ARCH" || up == "LINUX") found.Add(name);
                else if (up == "ETC" && File.Exists(Path.Combine(fullDir, "os-release")))
                {
                    string text = File.ReadAllText(Path.Combine(fullDir, "os-release"));
                    string pretty = ExtractAttr(text, "PRETTY_NAME=" + (char)34);
                    found.Add(pretty != "" ? pretty : "Linux (RootFS)");
                }
            }
            if (found.Count > 0) return "Обнаружена ОС: " + string.Join(" + ", found.ToArray());
            return "ОС не обнаружена (Том данных / Накопитель)";
        }
        catch { return "ОС: нет доступа к корневым папкам"; }
    }

    void BtnVm_Click(object sender, EventArgs e)
    {
        using (OpenFileDialog ofd = new OpenFileDialog())
        {
            ofd.Title = "Выберите образ виртуального диска (.vmdk, .vdi, .vbox)";
            ofd.Filter = "Виртуальные диски (*.vmdk;*.vdi;*.vbox)|*.vmdk;*.vdi;*.vbox|Все файлы (*.*)|*.*";
            if (ofd.ShowDialog() == DialogResult.OK)
            {
                DriveTarget vmTarget = ParseVirtualImage(ofd.FileName);
                cmbDrives.Items.Add(vmTarget);
                cmbDrives.SelectedIndex = cmbDrives.Items.Count - 1;
            }
        }
    }

    static DriveTarget ParseVirtualImage(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        string name = Path.GetFileName(filePath);
        FileInfo fi = new FileInfo(filePath);
        DriveInfo hostDrive = new DriveInfo(Path.GetPathRoot(filePath));
        string info = "Виртуальный образ (" + ext.ToUpperInvariant() + ")";

        try
        {
            if (ext == ".vbox")
            {
                string xml = File.ReadAllText(filePath);
                string osType = ExtractAttr(xml, "OSType=" + (char)34);
                string diskRef = ExtractAttr(xml, "location=" + (char)34);
info = string.Format("Конфиг ВМ (.vbox) | ОС: {0} | Диск: {1}",
osType != "" ? osType : "Неизвестно",
diskRef != "" ? Path.GetFileName(diskRef) : "не привязан");
}
else if (ext == ".vmdk")
{
byte[] head = new byte[Math.Min(2048, (int)fi.Length)];
using (var fs = fi.OpenRead()) fs.Read(head, 0, head.Length);
string headerText = System.Text.Encoding.ASCII.GetString(head);
if (headerText.Contains("PhysicalDrive"))
info = "RawDisk VMDK-мостик -> Физический диск";
else
info = string.Format("Образ VMDK (Размер файла: {0} МБ)", fi.Length / (1024 * 1024));
}
else if (ext == ".vdi")
{
info = string.Format("Образ VirtualBox VDI (Размер файла: {0} МБ)", fi.Length / (1024 * 1024));
}
}
catch { }
return new DriveTarget
{
DisplayName = string.Format("[ВМ] {0} (На диске {1} свободно {2} ГБ)", name, hostDrive.Name, hostDrive.AvailableFreeSpace / (1024L * 1024L * 1024L)),
TargetPath = Path.Combine(fi.DirectoryName, "dcheck_vm_test.txt"),
FreeBytes = hostDrive.AvailableFreeSpace,
TotalBytes = hostDrive.TotalSize,
DetectedOS = info
};
}
static string ExtractAttr(string text, string prefix)
{
int start = text.IndexOf(prefix);
if (start < 0) return "";
start += prefix.Length;
int end = text.IndexOf((char)34, start);
return end > start ? text.Substring(start, end - start) : "";
}
void OnTargetChanged()
{
DriveTarget dt = cmbDrives.SelectedItem as DriveTarget;
if (dt == null) return;
lblOsInfo.Text = dt.DetectedOS;
long freeGb = Math.Max(1, (dt.FreeBytes / (1024L * 1024L * 1024L)) - 2);
txtSize.Text = Math.Min(130, freeGb).ToString();
}
void StartClick(object s, EventArgs e)
{
string sz = txtSize.Text.Trim();
if (DCheckEffects.CheckEasterEgg(this, sz)) return;
DriveTarget dt = cmbDrives.SelectedItem as DriveTarget;
long gb;
if (dt == null || !long.TryParse(sz, out gb) || gb <= 0)
{
Beep(300, 200);
MessageBox.Show(this, "Выберите диск/образ и укажите корректный объём в ГБ!", "DCheck v1.9", MessageBoxButtons.OK, MessageBoxIcon.Warning);
return;
}
long maxFreeGb = dt.FreeBytes / (1024L * 1024L * 1024L);
if (gb > maxFreeGb)
{
Beep(300, 200);
MessageBox.Show(this, string.Format("Недостаточно свободного места!\nЗапрошено: {0} ГБ, доступно: {1} ГБ.", gb, maxFreeGb), "DCheck v1.9", MessageBoxButtons.OK, MessageBoxIcon.Warning);
return;
}
if (!DCheckEffects.ShowBorderlessWarning(this)) return;
if (mapWindow == null || mapWindow.IsDisposed) mapWindow = new SectorMapForm(gb);
else mapWindow.ResetMap(gb);
btnStart.Enabled = false; btnStop.Enabled = true; cmbDrives.Enabled = false; btnVm.Enabled = false; btnRefresh.Enabled = false;
stop = false; bar.SetProgress(0);
bool checkSpeed = chkSpeed.Checked;
new Thread(() => RunTest(dt, gb, checkSpeed)) { IsBackground = true }.Start();
}
void RunTest(DriveTarget dt, long gb, bool checkSpeed)
{
string path = dt.TargetPath;
long blocks = gb * 1024L, ok = 0;
long driveTotalGb = dt.TotalBytes / (1024L * 1024L * 1024L);
byte[] buf = new byte[BlockSize];
byte[] rBuf = new byte[BlockSize];
var sw = Stopwatch.StartNew();
double lastSpeed = 0;
try
{
using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, BlockSize))
for (long i = 0; i < blocks; i++)
{
if (stop)
{
Del(path);
UI(0, "Остановлено пользователем.");
SaveDebugLog(dt, gb, lastSpeed, "Остановлено пользователем");
End(); return;
}
Fill(buf, (int)i);
fs.Write(buf, 0, BlockSize);
ok = i + 1;
lastSpeed = ok / Math.Max(sw.Elapsed.TotalSeconds, 0.1);
int pct = (int)Math.Max(1, (ok * 50L) / blocks);
int sectorState = (ok >= 200 && driveTotalGb >= 500 && lastSpeed < 15.0) ? 2 : 1;
UpdateSector(i, blocks, sectorState);
UI(pct, string.Format("Запись: {0}/{1} МБ ({2:F1} МБ/с)", ok, blocks, lastSpeed));
if (checkSpeed && ok >= 250 && driveTotalGb >= 500 && lastSpeed < 15.0)
{
fs.Close(); Del(path); Beep(300, 180); Beep(200, 300);
MarkRemainingSuspect(i, blocks);
string verdict = string.Format("ПОДДЕЛКА ПО СКОРОСТИ ({0:F1} МБ/с)", lastSpeed);
string speedMsg = string.Format("Диск или флешка не прошёл проверку на скорость передачи данных!\nК сожалению, этот диск или флешка является подделкой.\n\nФактическая скорость: {0:F1} МБ/с.", lastSpeed);
UI(100, verdict);
SaveDebugLog(dt, gb, lastSpeed, verdict);
Invoke((Action)(() => MessageBox.Show(this, speedMsg, "DCheck v1.9 — Подделка!", MessageBoxButtons.OK, MessageBoxIcon.Error)));
End(); return;
}
}
using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, BlockSize))
for (long i = 0; i < blocks; i++)
{
if (stop)
{
Del(path);
UI(0, "Остановлено пользователем.");
SaveDebugLog(dt, gb, lastSpeed, "Остановлено пользователем");
End(); return;
}
int n = fs.Read(rBuf, 0, BlockSize);
Fill(buf, (int)i);
if (n < BlockSize || !Eq(rBuf, buf))
{
Del(path); Beep(300, 180); Beep(200, 300);
MarkRemainingSuspect(i, blocks);
string verdict = string.Format("ПОДДЕЛКА! Реально ~{0:F2} ГБ", i / 1024.0);
string msg = string.Format("Не удалось записать указанный размер: скорее всего, ваша флешка или диск имеют меньший ресурс записи или у вас стоит китайский чип-обманка.\n\nРеальный объём: {0} МБ (~{1:F2} ГБ).", i, i / 1024.0);
UI(100, verdict);
SaveDebugLog(dt, gb, lastSpeed, verdict);
Invoke((Action)(() => MessageBox.Show(this, msg, "DCheck v1.9 — Подделка!", MessageBoxButtons.OK, MessageBoxIcon.Error)));
End(); return;
}
UpdateSector(i, blocks, 1);
int pct = 50 + (int)(((i + 1) * 50L) / blocks);
UI(pct, string.Format("Проверка: {0}/{1} МБ", i + 1, blocks));
}
Del(path); Beep(784, 90); Beep(1046, 160);
string okVerdict = "УСПЕХ! Все " + gb + " ГБ исправны.";
UI(100, okVerdict);
SaveDebugLog(dt, gb, lastSpeed, okVerdict);
Invoke((Action)(() => MessageBox.Show(this, "Все " + gb + " ГБ прошли проверку без ошибок!", "DCheck v1.9", MessageBoxButtons.OK, MessageBoxIcon.Information)));
}
catch (Exception ex)
{
Beep(300, 180); Beep(200, 300);
MarkRemainingSuspect(ok, blocks);
DCheckLogger.WriteCrash("DISK_IO_EXCEPTION", ex);
string errVerdict = string.Format("Сбой записи! Реально ~{0:F2} ГБ", ok / 1024.0);
string msg = string.Format("Ошибка: {0}\n\nНе удалось записать указанный размер: скорее всего, ваша флешка или диск имеют меньший ресурс записи или у вас стоит китайский чип-обманка.\n\nРеальный объём: {1} МБ (~{2:F2} ГБ).", ex.Message, ok, ok / 1024.0);
UI(bar.Value, errVerdict);
SaveDebugLog(dt, gb, lastSpeed, errVerdict + " (" + ex.Message + ")");
Invoke((Action)(() => MessageBox.Show(this, msg, "DCheck v1.9 — Сбой", MessageBoxButtons.OK, MessageBoxIcon.Error)));
}
End();
}
void SaveDebugLog(DriveTarget dt, long gb, double avgSpeed, string verdict)
{
int[] snapshot = (mapWindow != null && !mapWindow.IsDisposed) ? mapWindow.Cells : new int[240];
DCheckLogger.SaveSectorReport(dt.DisplayName, dt.DetectedOS, gb, avgSpeed, snapshot, verdict);
}
void UpdateSector(long blockIdx, long totalBlocks, int state)
{
if (mapWindow != null && !mapWindow.IsDisposed)
mapWindow.UpdateBlock(blockIdx, totalBlocks, state);
}
void MarkRemainingSuspect(long fromBlock, long totalBlocks)
{
if (mapWindow != null && !mapWindow.IsDisposed)
mapWindow.MarkSuspectFrom(fromBlock, totalBlocks);
}
void UI(int v, string t) { if (!IsDisposed) Invoke((Action)(() => { bar.SetProgress(v); lbl.Text = t; })); }
void End() { if (!IsDisposed) Invoke((Action)(() => { btnStart.Enabled = true; btnStop.Enabled = false; cmbDrives.Enabled = true; btnVm.Enabled = true; btnRefresh.Enabled = true; })); }
static void Fill(byte[] b, int idx) { var r = new Random(idx ^ 0x5F3759DF); for (int i = 0; i < b.Length; i++) b[i] = (byte)Chars[r.Next(Chars.Length)]; }
static bool Eq(byte[] a, byte[] b) { for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
public static void Beep(int f, int d) { try { Console.Beep(f, d); } catch { } }
static void Del(string p) { try { if (File.Exists(p)) File.Delete(p); } catch { } }
static Icon CreateAppIcon()
{
Bitmap bmp = new Bitmap(32, 32);
using (Graphics g = Graphics.FromImage(bmp))
{
g.SmoothingMode = SmoothingMode.AntiAlias;
using (var br = new LinearGradientBrush(new Rectangle(2, 2, 28, 28), Color.FromArgb(70, 160, 235), Color.FromArgb(25, 75, 130), 45f))
g.FillEllipse(br, 2, 2, 28, 28);
g.DrawEllipse(new Pen(Color.White, 2f), 2, 2, 28, 28);
Point[] pts = new Point[] { new Point(9, 16), new Point(14, 21), new Point(23, 11) };
g.DrawLines(new Pen(Color.FromArgb(110, 255, 130), 3.2f), pts);
}
return Icon.FromHandle(bmp.GetHicon());
}
}