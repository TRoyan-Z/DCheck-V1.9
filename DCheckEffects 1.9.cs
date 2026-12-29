using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class SectorMapForm : Form
{
    const int CellCount = 240;
    public int[] Cells = new int[CellCount];
    long targetGb;
    bool dragging = false;
    Point dragOffset;

    public SectorMapForm(long gb)
    {
        targetGb = gb;
        Size = new Size(440, 315);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(32, 37, 45);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9f);

        SkeuoButton btnClose = new SkeuoButton("✕", new Point(404, 7), new Size(28, 24), Color.FromArgb(195, 50, 50));
        btnClose.Click += (s, e) => { Hide(); };
        Controls.Add(btnClose);

        MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && e.Y <= 38) { dragging = true; dragOffset = e.Location; } };
        MouseMove += (s, e) => { if (dragging) Location = new Point(Left + e.X - dragOffset.X, Top + e.Y - dragOffset.Y); };
        MouseUp += (s, e) => { dragging = false; };
    }

    public void ResetMap(long gb)
    {
        targetGb = gb;
        Array.Clear(Cells, 0, Cells.Length);
        if (!IsDisposed) Invalidate();
    }

    public void UpdateBlock(long blockIdx, long totalBlocks, int state)
    {
        if (totalBlocks <= 0) return;
        int idx = (int)Math.Min(CellCount - 1, (blockIdx * CellCount) / totalBlocks);
        if (Cells[idx] != state)
        {
            Cells[idx] = state;
            if (!IsDisposed && Visible) Invoke((Action)(() => Invalidate()));
        }
    }

    public void MarkSuspectFrom(long fromBlock, long totalBlocks)
    {
        if (totalBlocks <= 0) return;
        int startIdx = (int)Math.Min(CellCount - 1, (fromBlock * CellCount) / totalBlocks);
        for (int i = startIdx; i < CellCount; i++)
            Cells[i] = 2;
        if (!IsDisposed) Invoke((Action)(() => Invalidate()));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle header = new Rectangle(1, 1, Width - 2, 36);
        using (var hb = new LinearGradientBrush(header, Color.FromArgb(85, 98, 115), Color.FromArgb(44, 50, 60), 90f))
            g.FillRectangle(hb, header);
        g.DrawRectangle(new Pen(Color.FromArgb(105, 118, 138)), 0, 0, Width - 1, Height - 1);

        using (var f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            g.DrawString(string.Format("Карта секторов диска (Объём теста: {0} ГБ)", targetGb), f, Brushes.White, 12, 9);

        int cols = 20, padX = 18, padY = 48, cellW = 19, cellH = 16, gap = 1;
        for (int i = 0; i < CellCount; i++)
        {
            int r = i / cols, c = i % cols;
            Rectangle rect = new Rectangle(padX + c * (cellW + gap), padY + r * (cellH + gap), cellW, cellH);

            Color fill = Color.FromArgb(200, 55, 55);
            if (Cells[i] == 1) fill = Color.FromArgb(55, 195, 95);
            else if (Cells[i] == 2) fill = Color.FromArgb(235, 190, 40);

            using (var br = new SolidBrush(fill)) g.FillRectangle(br, rect);
            g.DrawRectangle(new Pen(Color.FromArgb(25, 28, 34)), rect);
        }

        int ly = 266;
        g.FillRectangle(new SolidBrush(Color.FromArgb(55, 195, 95)), 18, ly, 14, 14);
        g.DrawString("Заполнено", Font, Brushes.White, 36, ly - 1);

        g.FillRectangle(new SolidBrush(Color.FromArgb(200, 55, 55)), 125, ly, 14, 14);
        g.DrawString("Не заполнено", Font, Brushes.White, 143, ly - 1);

        g.FillRectangle(new SolidBrush(Color.FromArgb(235, 190, 40)), 250, ly, 14, 14);
        g.DrawString("Подозрение на подделку", Font, Brushes.White, 268, ly - 1);
    }
}

class SkeuoButton : Button
{
    Color baseColor;
    bool hover = false;
    bool pressed = false;

    public SkeuoButton(string text, Point loc, Size sz, Color color)
    {
        Text = text; Location = loc; Size = sz; baseColor = color;
        ForeColor = Color.White; FlatStyle = FlatStyle.Flat;
        Font = new Font("Segoe UI", 9f, FontStyle.Bold);

        MouseEnter += (s, e) => { hover = true; Invalidate(); };
        MouseLeave += (s, e) => { hover = false; pressed = false; Invalidate(); };
        MouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                pressed = true;
                Invalidate();
                ThreadPool.QueueUserWorkItem(_ => { DCheckForm.Beep(520, 14); DCheckForm.Beep(880, 12); });
            }
        };
        MouseUp += (s, e) =>
        {
            if (pressed)
            {
                pressed = false;
                Invalidate();
                ThreadPool.QueueUserWorkItem(_ => { DCheckForm.Beep(1150, 10); });
            }
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (DCheckForm.ClassicMode) { base.OnPaint(e); return; }

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color top = pressed ? ControlPaint.Dark(baseColor, 0.35f) : ControlPaint.Light(baseColor, hover ? 0.35f : 0.2f);
        Color bot = pressed ? ControlPaint.Light(baseColor, 0.1f) : ControlPaint.Dark(baseColor, 0.25f);
        if (!Enabled) { top = Color.Gray; bot = Color.DimGray; }

        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var br = new LinearGradientBrush(r, top, bot, 90f)) g.FillRectangle(br, r);

        if (!pressed)
        {
            using (var gloss = new LinearGradientBrush(new Rectangle(0, 0, Width, Height / 2), Color.FromArgb(80, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90f))
                g.FillRectangle(gloss, 1, 1, Width - 2, Height / 2);
        }
        else
        {
            using (var shadow = new LinearGradientBrush(new Rectangle(0, 0, Width, 8), Color.FromArgb(120, 0, 0, 0), Color.Transparent, 90f))
                g.FillRectangle(shadow, 1, 1, Width - 2, 8);
        }

        g.DrawRectangle(new Pen(Color.FromArgb(20, 24, 28)), r);
        Rectangle textRect = pressed ? new Rectangle(2, 2, Width - 1, Height - 1) : r;
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? ForeColor : Color.LightGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

class SkeuoProgress : Control
{
    int val = 0;
    public int Value { get { return val; } }
    public SkeuoProgress() { DoubleBuffered = true; }
    public void SetProgress(int v) { val = Math.Min(100, Math.Max(0, v)); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (DCheckForm.ClassicMode) { base.OnPaint(e); return; }

        Graphics g = e.Graphics;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var bg = new LinearGradientBrush(r, Color.FromArgb(22, 25, 30), Color.FromArgb(45, 50, 58), 90f))
            g.FillRectangle(bg, r);

        int fillW = (int)((Width - 2) * (val / 100.0));
        if (fillW > 0)
        {
            Rectangle fr = new Rectangle(1, 1, fillW, Height - 2);
            using (var fg = new LinearGradientBrush(fr, Color.FromArgb(95, 235, 130), Color.FromArgb(28, 155, 65), 90f))
                g.FillRectangle(fg, fr);
            using (var gloss = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                g.FillRectangle(gloss, 1, 1, fillW, (Height - 2) / 2);
        }
        g.DrawRectangle(new Pen(Color.FromArgb(90, 100, 115)), r);
        TextRenderer.DrawText(g, val + "%", new Font("Segoe UI", 9f, FontStyle.Bold), r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

class OverlayForm : Form
{
    public bool FadingOut = false;
    public double FadeAlpha = 1.0;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        BackColor = Color.Black;
        Opacity = 0.85;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) FadingOut = true; };
    }
}

static class DCheckEffects
{
    static bool coffeeAsked = false;

    public static bool ShowBorderlessWarning(Form owner)
    {
        DCheckForm.Beep(440, 120); DCheckForm.Beep(330, 180);
        Form w = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            Size = new Size(480, 235),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Color.FromArgb(0, 102, 180),
            ForeColor = Color.White,
            ShowInTaskbar = false
        };

        w.Paint += (s, e) =>
        {
            using (var p = new Pen(Color.FromArgb(120, 195, 255), 2))
                e.Graphics.DrawRectangle(p, 1, 1, w.Width - 3, w.Height - 3);
        };

        Label title = new Label { Text = "ВНИМАНИЕ!", Font = new Font("Segoe UI", 16f, FontStyle.Bold), Location = new Point(25, 22), AutoSize = true };
        Label desc = new Label { Text = "Будет выполнено форматирование диска для выявления скорости передачи данных и размера диска!", Font = new Font("Segoe UI", 10.5f), Location = new Point(25, 65), Size = new Size(430, 75) };

        bool allow = false;
        Button btnRun = new Button { Text = "Выполнить в любом случае", Location = new Point(105, 168), Size = new Size(220, 36), BackColor = Color.FromArgb(0, 72, 130), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        btnRun.Click += (s, e) => { DCheckForm.Beep(950, 40); allow = true; w.Close(); };
Button btnCancel = new Button { Text = "Не выполнять", Location = new Point(335, 168), Size = new Size(120, 36), BackColor = Color.White, ForeColor = Color.Black, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
btnCancel.Click += (s, e) => { DCheckForm.Beep(500, 40); w.Close(); };
w.Controls.Add(title); w.Controls.Add(desc); w.Controls.Add(btnRun); w.Controls.Add(btnCancel);
w.ShowDialog(owner);
return allow;
}
public static bool CheckEasterEgg(Form owner, string input)
{
string c = input.ToUpperInvariant().Trim();
if (c == "HESOYAM") { PlayHesoyamAnimation(); return true; }
if (c == "42") { Play42Animation(); return true; }
if (coffeeAsked && (c.Contains("СОРТ") || c.Contains("КАКОЙ") || c.Contains("FAVORITE") || c.Contains("BLEND") || c.Contains("JAVA")))
{
PlayJavaCoffeeAnswer();
return true;
}
if (c.Contains("КОФЕ") || c.Contains("COFFEE") || c.Contains("DONATE")) { PlayDonateAnimation(); return true; }
if (c.Contains("ОТКЛЮЧАЮ СТИЛ") || c.Contains("ОТКЛЮЧИТЬ СТИЛ") || c.Contains("DISABLE STYLE") || c.Contains("NO STYLE")) { PlayKillStylesCrash(owner); return true; }
if (c == "67") { Play67StretchAnimation(owner); return true; }
if (c.Contains("ДРУГАЯ ОС") || c.Contains("ANOTHER OS") || c.Contains("OTHER OS") || c.Contains("DIFFERENT OS"))
{
DCheckForm.Beep(320, 160);
MessageBox.Show(owner, "Мне пофиг, я уже всё отрендерил — заново рендерить не буду!", "DCheck v1.9 — Ошибка рендера ОС", MessageBoxButtons.OK, MessageBoxIcon.Error);
return true;
}
return false;
}
static void PlayKillStylesCrash(Form owner)
{
DCheckForm.ClassicMode = true;
owner.BackColor = SystemColors.Control;
foreach (Control ctrl in owner.Controls)
{
ctrl.BackColor = SystemColors.Control;
ctrl.ForeColor = Color.Black;
ctrl.Invalidate();
}
owner.Invalidate();
int tick = 0;
Point startLoc = owner.Location;
System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 45 };
t.Tick += (s, e) =>
{
tick++;
owner.Location = new Point(startLoc.X + tick * 6, startLoc.Y + tick * 4);
using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
{
g.DrawRectangle(Pens.Red, owner.Bounds);
g.DrawString("GDI+ RENDER ERROR 0x80004005", new Font("Courier New", 10f, FontStyle.Bold), Brushes.Red, owner.Left + 10, owner.Top + 15);
}
DCheckForm.Beep(250 + tick * 20, 25);
if (tick == 12)
MessageBox.Show("Критическая ошибка GDI+: потерян контекст скевоморфизма!", "Render Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
if (tick >= 22)
{
t.Stop();
DCheckLogger.WriteCrash("EASTER_EGG_STYLE_DISABLED", new Exception("Пользователь отключил стили. Имитация вылета рендерера."));
MessageBox.Show("Программа DCheck.exe не отвечает и будет закрыта.\n(Стили вернутся при следующем запуске).", "Ошибка приложения", MessageBoxButtons.OK, MessageBoxIcon.Stop);
Environment.Exit(0);
}
};
t.Start();
}
static void Play67StretchAnimation(Form owner)
{
DCheckForm.Beep(660, 70); DCheckForm.Beep(770, 90);
Bitmap snap = new Bitmap(owner.Width, owner.Height);
owner.DrawToBitmap(snap, new Rectangle(0, 0, owner.Width, owner.Height));
OverlayForm ov = new OverlayForm { Opacity = 0.92 };
Point origLoc = owner.Location;
owner.Hide();
int step = 0;
System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 16 };
ov.Paint += (s, e) =>
{
Graphics g = e.Graphics;
g.SmoothingMode = SmoothingMode.AntiAlias;
g.InterpolationMode = InterpolationMode.HighQualityBicubic;
double wave = Math.Sin(step * 0.25);
int halfW = snap.Width / 2;
int h = snap.Height;
int leftY = origLoc.Y + (int)(wave * 55);
int rightY = origLoc.Y - (int)(wave * 55);
int leftStretch = (int)(wave * 35);
int rightStretch = -(int)(wave * 35);
g.DrawImage(snap,
new Rectangle(origLoc.X - 18, leftY - leftStretch / 2, halfW, h + leftStretch),
new Rectangle(0, 0, halfW, h),
GraphicsUnit.Pixel);
g.DrawImage(snap,
new Rectangle(origLoc.X + halfW + 18, rightY - rightStretch / 2, halfW, h + rightStretch),
new Rectangle(halfW, 0, halfW, h),
GraphicsUnit.Pixel);
using (var f = new Font("Impact", 34f))
{
g.DrawString("6", f, Brushes.Cyan, origLoc.X + halfW / 2 - 30, leftY - leftStretch / 2 - 55);
g.DrawString("7", f, Brushes.LimeGreen, origLoc.X + halfW + halfW / 2 - 5, rightY - rightStretch / 2 - 55);
}
};
t.Tick += (s, e) =>
{
step++;
ov.Invalidate();
if (step >= 65 || ov.FadingOut)
{
t.Stop();
ov.Close();
snap.Dispose();
owner.Show();
owner.Location = origLoc;
}
};
t.Start();
ov.ShowDialog();
}
static void PlayHesoyamAnimation()
{
DCheckForm.Beep(523, 80); DCheckForm.Beep(659, 80); DCheckForm.Beep(1046, 200);
OverlayForm ov = new OverlayForm();
int step = 0;
System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 16 };
StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
ov.Paint += (s, e) =>
{
Graphics g = e.Graphics;
g.SmoothingMode = SmoothingMode.AntiAlias;
float p = Math.Min(1f, step / 45f);
int rx = ov.Width - 290;
using (var fMoney = new Font("Impact", 26f))
g.DrawString("$" + ((int)(250000 * p)).ToString("D8"), fMoney, Brushes.LimeGreen, rx, 25);
g.FillRectangle(Brushes.Black, rx, 75, 244, 22);
g.FillRectangle(Brushes.Crimson, rx + 2, 77, (int)(240 * p), 18);
g.FillRectangle(Brushes.Black, rx, 104, 244, 22);
g.FillRectangle(Brushes.WhiteSmoke, rx + 2, 106, (int)(240 * p), 18);
using (var fCenter = new Font("Impact", 38f))
g.DrawString("СИЛА ГАЗЯВЫ!", fCenter, Brushes.Lime, ov.ClientRectangle, sf);
};
t.Tick += (s, e) =>
{
step++;
if (step > 120) ov.FadingOut = true;
if (ov.FadingOut) { ov.FadeAlpha -= 0.05; if (ov.FadeAlpha <= 0) { t.Stop(); ov.Close(); return; } ov.Opacity = 0.85 * ov.FadeAlpha; }
ov.Invalidate();
};
t.Start();
ov.ShowDialog();
}
static void Play42Animation()
{
DCheckForm.Beep(880, 90); DCheckForm.Beep(1174, 150);
        OverlayForm ov = new OverlayForm();
        Random rnd = new Random();
        List<PointF> stars = new List<PointF>();
        List<float> speeds = new List<float>();
        int sw = Screen.PrimaryScreen.Bounds.Width;
        int sh = Screen.PrimaryScreen.Bounds.Height;

        for (int i = 0; i < 140; i++)
        {
            stars.Add(new PointF(rnd.Next(sw), rnd.Next(sh)));
            speeds.Add(2.5f + (float)rnd.NextDouble() * 6f);
        }
int step = 0;
System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 16 };
StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
ov.Paint += (s, e) =>
{
Graphics g = e.Graphics;
g.SmoothingMode = SmoothingMode.AntiAlias;
int alpha = (int)(255 * Math.Max(0, Math.Min(1, ov.FadeAlpha)));
using (var sb = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
{
for (int i = 0; i < stars.Count; i++) g.FillEllipse(sb, stars[i].X, stars[i].Y, 4, 4);
using (var f = new Font("Segoe UI", 22f, FontStyle.Bold))
g.DrawString("42 — Ответ на главный вопрос жизни, вселенной\nи реального объёма диска.", f, sb, ov.ClientRectangle, sf);
}
};
t.Tick += (s, e) =>
{
step++;
for (int i = 0; i < stars.Count; i++) { float nx = stars[i].X + speeds[i]; if (nx > ov.Width) nx = 0; stars[i] = new PointF(nx, stars[i].Y); }
if (step > 110) ov.FadingOut = true;
if (ov.FadingOut) { ov.FadeAlpha -= 0.04; if (ov.FadeAlpha <= 0) { t.Stop(); ov.Close(); return; } ov.Opacity = 0.88 * ov.FadeAlpha; }
ov.Invalidate();
};
t.Start();
ov.ShowDialog();
}
static void PlayDonateAnimation()
{
coffeeAsked = true;
DCheckForm.Beep(587, 80); DCheckForm.Beep(784, 80); DCheckForm.Beep(1174, 180);
string url = string.Concat("https://", "dalink.to/", "troyan_z");
OverlayForm ov = new OverlayForm();
int step = 0;
System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 16 };
StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
ov.Paint += (s, e) =>
{
Graphics g = e.Graphics;
g.SmoothingMode = SmoothingMode.AntiAlias;
int cx = ov.Width / 2, cy = ov.Height / 2;
float raw = Math.Min(1f, step / 22f);
float scale = 1f - (float)Math.Pow(1f - raw, 3);
int w = (int)(540 * scale), h = (int)(270 * scale);
if (w < 20 || h < 20) return;
Rectangle card = new Rectangle(cx - w / 2, cy - h / 2, w, h);
using (var br = new LinearGradientBrush(card, Color.FromArgb(255, 155, 10), Color.FromArgb(225, 80, 0), 45f)) g.FillRectangle(br, card);
using (var pen = new Pen(Color.White, 3f)) g.DrawRectangle(pen, card);
if (scale >= 0.85f)
{
g.FillEllipse(Brushes.White, cx - 30, card.Y + 18, 60, 60);
using (var fLogo = new Font("Impact", 21f)) g.DrawString("DA", fLogo, Brushes.DarkOrange, cx - 20, card.Y + 30);
string txt = "Окей, хорошо, можешь задонатить мне на кофе — я этого ждал!\nА после тебя, возможно, я выпущу новую версию:\n" + url + "\n\n[ Кликни по карточке для перехода или нажми ESC ]";
using (var fTxt = new Font("Segoe UI", 10.5f, FontStyle.Bold))
g.DrawString(txt, fTxt, Brushes.White, new Rectangle(card.X + 18, card.Y + 88, card.Width - 36, 165), sf);
}
};
ov.Click += (s, e) => { t.Stop(); ov.Close(); try { Process.Start(url); } catch { } };
t.Tick += (s, e) =>
{
step++;
if (step > 160) ov.FadingOut = true;
if (ov.FadingOut) { ov.FadeAlpha -= 0.05; if (ov.FadeAlpha <= 0) { t.Stop(); ov.Close(); return; } ov.Opacity = 0.85 * ov.FadeAlpha; }
ov.Invalidate();
};
t.Start();
ov.ShowDialog();
}
static void PlayJavaCoffeeAnswer()
{
DCheckForm.Beep(659, 80); DCheckForm.Beep(880, 90); DCheckForm.Beep(1174, 180);
OverlayForm ov = new OverlayForm();
int step = 0;
System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 16 };
StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
ov.Paint += (s, e) =>
{
Graphics g = e.Graphics;
g.SmoothingMode = SmoothingMode.AntiAlias;
int cx = ov.Width / 2, cy = ov.Height / 2;
int w = 520, h = 230;
Rectangle card = new Rectangle(cx - w / 2, cy - h / 2, w, h);
using (var br = new LinearGradientBrush(card, Color.FromArgb(110, 65, 35), Color.FromArgb(55, 30, 15), 45f))
g.FillRectangle(br, card);
using (var pen = new Pen(Color.FromArgb(245, 200, 140), 3f))
g.DrawRectangle(pen, card);
using (var fTitle = new Font("Impact", 28f))
g.DrawString("☕ JAVA (ДЖАВА)!", fTitle, Brushes.Gold, new Rectangle(card.X, card.Y + 25, w, 55), sf);
string msg = "Мой любимый сорт — конечно же JAVA!\n(Правда, сама программа написана на C#, потому что Java\nслишком долго прогревает кофемашину перед стартом 😄)\n\n[ Нажми ESC или кликни, чтобы закрыть ]";
using (var fTxt = new Font("Segoe UI", 10.5f, FontStyle.Bold))
g.DrawString(msg, fTxt, Brushes.WhiteSmoke, new Rectangle(card.X + 20, card.Y + 90, w - 40, 120), sf);
};
ov.Click += (s, e) => { ov.FadingOut = true; };
t.Tick += (s, e) =>
{
step++;
if (step > 170) ov.FadingOut = true;
if (ov.FadingOut) { ov.FadeAlpha -= 0.05; if (ov.FadeAlpha <= 0) { t.Stop(); ov.Close(); return; } ov.Opacity = 0.85 * ov.FadeAlpha; }
ov.Invalidate();
};
t.Start();
ov.ShowDialog();
}
}
static class DCheckLogger
{
static string DebugDir
{
get
{
string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Debug");
if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
return dir;
}
}
public static void InitCrashHandler()
{
AppDomain.CurrentDomain.UnhandledException += (s, e) =>
WriteCrash("CRITICAL_UNHANDLED_EXCEPTION", e.ExceptionObject as Exception);
Application.ThreadException += (s, e) =>
WriteCrash("UI_THREAD_CRASH", e.Exception);
}
public static void WriteCrash(string source, Exception ex)
{
try
{
string file = Path.Combine(DebugDir, string.Format("crash_{0:yyyyMMdd_HHmmss}.txt", DateTime.Now));
string text = string.Format(
"=== DCheck v1.9 CRASH REPORT ===\r\nВремя: {0}\r\nИсточник: {1}\r\nОшибка: {2}\r\nСтек вызовов:\r\n{3}\r\n",
DateTime.Now, source, ex != null ? ex.Message : "Unknown", ex != null ? ex.StackTrace : "No trace");
File.WriteAllText(file, text, Encoding.UTF8);
}
catch { }
}
public static void SaveSectorReport(string driveName, string osInfo, long gb, double avgSpeed, int[] cells, string verdict)
{
try
{
string file = Path.Combine(DebugDir, string.Format("log_{0:yyyyMMdd_HHmmss}.txt", DateTime.Now));
var sb = new StringBuilder();
sb.AppendLine("=======================================================");
sb.AppendLine("   DCheck v1.9 — ОТЧЁТ ПРОВЕРКИ СЕКТОРОВ НАКОПИТЕЛЯ   ");
sb.AppendLine("=======================================================");
sb.AppendLine("Дата и время: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"));
sb.AppendLine("Проверен диск: " + driveName);
sb.AppendLine("Информация об ОС: " + osInfo);
sb.AppendLine(string.Format("Объём теста: {0} ГБ | Средняя скорость: {1:F1} МБ/с", gb, avgSpeed));
sb.AppendLine("Итоговый вердикт: " + verdict);
sb.AppendLine("-------------------------------------------------------");
sb.AppendLine("ДЕТАЛИЗАЦИЯ ПО СЕКТОРАМ:");
for (int i = 0; i < cells.Length; i++)
{
string status = "неисправно / не заполнено (КРАСНЫЙ)";
if (cells[i] == 1) status = "исправно (ЗЕЛЁНЫЙ)";
else if (cells[i] == 2) status = "под подозрением на подделку (ЖЁЛТЫЙ)";
sb.AppendLine(string.Format("Сектор {0:D3}: {1}", i + 1, status));
}
File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
}
catch { }
}
}