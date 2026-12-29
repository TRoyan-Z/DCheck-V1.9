using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class MakeIcon
{
    static void Main()
    {
        int[] sizes = new int[] { 16, 32, 48, 64, 128, 256 };
        List<byte[]> pngImages = new List<byte[]>();

        foreach (int s in sizes)
        {
            using (Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float pad = Math.Max(1f, s * 0.06f);
                RectangleF rect = new RectangleF(pad, pad, s - pad * 2, s - pad * 2);

                // Объёмный синий корпус диска
                using (var bg = new LinearGradientBrush(rect, Color.FromArgb(85, 180, 250), Color.FromArgb(20, 65, 125), 45f))
                    g.FillEllipse(bg, rect);

                // Стеклянный верхний блик
                RectangleF glossRect = new RectangleF(pad + s * 0.12f, pad + s * 0.05f, s - pad * 2 - s * 0.24f, s * 0.42f);
                using (var gloss = new LinearGradientBrush(glossRect, Color.FromArgb(140, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90f))
                    g.FillEllipse(gloss, glossRect);

                // Металлическая окантовка
                using (var pen = new Pen(Color.FromArgb(230, 240, 250), Math.Max(1.2f, s * 0.05f)))
                    g.DrawEllipse(pen, rect);

                // Яркая зелёная галочка с тенью
                PointF[] check = new PointF[]
                {
                    new PointF(s * 0.27f, s * 0.52f),
                    new PointF(s * 0.44f, s * 0.69f),
                    new PointF(s * 0.74f, s * 0.34f)
                };
                PointF[] shadow = new PointF[]
                {
                    new PointF(s * 0.27f, s * 0.55f),
                    new PointF(s * 0.44f, s * 0.72f),
                    new PointF(s * 0.74f, s * 0.37f)
                };
                float stroke = Math.Max(1.8f, s * 0.11f);
                using (var pShadow = new Pen(Color.FromArgb(110, 0, 0, 0), stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pShadow, shadow);
                using (var pCheck = new Pen(Color.FromArgb(110, 255, 130), stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pCheck, check);

                using (var ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngImages.Add(ms.ToArray());
                }
            }
        }

        // Собираем стандартный заголовок .ICO с поддержкой всех размеров до 256x256
        using (var fs = new FileStream("dcheck.ico", FileMode.Create))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write((short)0);
            bw.Write((short)1);
            bw.Write((short)sizes.Length);

            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
                bw.Write(dim);
                bw.Write(dim);
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write(pngImages[i].Length);
                bw.Write(offset);
                offset += pngImages[i].Length;
            }

            foreach (byte[] data in pngImages)
                bw.Write(data);
        }
    }
}
