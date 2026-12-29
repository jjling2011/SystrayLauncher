using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace SystrayLauncher.Services
{
    internal class TrayIconFactory : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private sealed class IconEntry : IDisposable
        {
            public IntPtr HIcon;
            public Icon Icon;

            public void Dispose()
            {
                if (Icon != null)
                {
                    Icon.Dispose();
                    Icon = null;
                }

                if (HIcon != IntPtr.Zero)
                {
                    DestroyIcon(HIcon);
                    HIcon = IntPtr.Zero;
                }
            }
        }

        private readonly Dictionary<Tuple<bool, bool, int>, IconEntry> cache =
            new Dictionary<Tuple<bool, bool, int>, IconEntry>();

        private bool isDisposed;

        public Icon GetIcon(bool capsOn, bool lightTheme, int sizePx)
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException("TrayIconFactory");
            }

            if (sizePx <= 0)
            {
                sizePx = 16;
            }

            var key = Tuple.Create(capsOn, lightTheme, sizePx);

            IconEntry entry;
            if (cache.TryGetValue(key, out entry))
            {
                return entry.Icon;
            }

            entry = CreateIconEntry(capsOn, lightTheme, sizePx);
            cache[key] = entry;
            return entry.Icon;
        }

        public void ClearCache()
        {
            foreach (var pair in cache)
            {
                pair.Value.Dispose();
            }

            cache.Clear();
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            ClearCache();
        }

        private static IconEntry CreateIconEntry(bool capsOn, bool lightTheme, int sizePx)
        {
            Color fgColor = Color.FromArgb(250, 250, 250);
            Color bgColor = Color.FromArgb(45, 45, 45);
            Color borderColor = Color.FromArgb(160, 160, 160);

            if (lightTheme)
            {
                fgColor = Color.FromArgb(250, 250, 250);
                bgColor = Color.FromArgb(190, 190, 190);
                borderColor = Color.FromArgb(80, 80, 80);
            }

            using (var bmp = new Bitmap(sizePx, sizePx, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;

                float borderWidth = Math.Max(1f, sizePx / 12f);
                float radius = Math.Max(1f, sizePx / 4f);

                var borderRect = new RectangleF(0, 0, sizePx, sizePx);
                using (var roundRect = CreateRoundRect(borderRect, radius))
                {
                    using (var brush = new SolidBrush(capsOn ? fgColor : bgColor))
                    {
                        g.FillPath(brush, roundRect);
                    }

                    using (var pen = new Pen(borderColor, borderWidth))
                    {
                        g.DrawPath(pen, roundRect);
                    }
                }

                if (capsOn)
                {
                    DrawLetterA(g, bgColor, sizePx, borderWidth * 2f);
                }
                else
                {
                    DrawLetterALower(g, fgColor, sizePx, borderWidth * 1.4f);
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon icon = Icon.FromHandle(hIcon);

                return new IconEntry { HIcon = hIcon, Icon = icon };
            }
        }

        private static GraphicsPath CreateRoundRect(RectangleF rect, float radius)
        {
            float maxRadius = Math.Min(rect.Width, rect.Height) / 2f;
            if (radius > maxRadius)
            {
                radius = maxRadius;
            }

            float d = radius * 2f;

            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// 绘制挖空的大写 A。
        /// </summary>
        private static void DrawLetterA(Graphics g, Color color, int sizePx, float penWidth)
        {
            float topX = sizePx * 0.49f;
            float topY = sizePx * 0.18f;
            float blX = sizePx * 0.18f;
            float brX = sizePx * 0.78f;
            float bY = sizePx * 0.79f;

            float ratio = 0.7f;
            float mY = topY + ratio * (bY - topY);
            float mlX = blX + ratio * (topX - blX);
            float mrX = brX - ratio * (brX - topX);

            using (var path = new GraphicsPath())
            {
                path.AddLine(blX, bY, topX, topY);
                path.AddLine(topX, topY, brX, bY);
                path.StartFigure(); // 显式开新子路径
                path.AddLine(mrX, mY, mlX, mY);

                using (var pen = new Pen(color, penWidth))
                {
                    pen.LineJoin = LineJoin.Round;
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawPath(pen, path);
                }
            }
        }

        /// <summary>
        /// 绘制实心的小写 a（椭圆 + 右侧竖线）。
        /// </summary>
        private static void DrawLetterALower(Graphics g, Color color, int sizePx, float penWidth)
        {
            // circle
            float cx = sizePx * 0.45f;
            float cy = sizePx * 0.56f;
            float rx = sizePx * 0.22f;
            float ry = sizePx * 0.22f;

            // line
            float stemX = sizePx * 0.7f;
            float stemTopY = sizePx * 0.40f;
            float stemBottomY = sizePx * 0.8f;

            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                path.StartFigure();
                path.AddLine(stemX, stemTopY, stemX, stemBottomY);

                using (var pen = new Pen(color, penWidth))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
