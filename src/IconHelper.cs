using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace SteamAccountSwitcher
{
    public static class IconHelper
    {
        public static string IconsDir
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icons"); }
        }

        public static string AppIconPath
        {
            get { return Path.Combine(IconsDir, "app.ico"); }
        }

        public static void EnsureAppIcon()
        {
            try
            {
                if (!Directory.Exists(IconsDir))
                    Directory.CreateDirectory(IconsDir);

                if (File.Exists(AppIconPath))
                {
                    FileInfo fi = new FileInfo(AppIconPath);
                    if (fi.Length > 0) return;
                }

                using (Bitmap bmp = DrawAppIconBitmap(256))
                {
                    SavePngIcoAtomic(bmp, AppIconPath, new int[] { 16, 32, 48, 256 });
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Impossibile generare app.ico", ex);
            }
        }

        public static Bitmap DrawAppIconBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);

                float pad = size * 0.05f;
                float r = size * 0.22f;
                RectangleF rect = new RectangleF(pad, pad, size - pad * 2, size - pad * 2);

                using (GraphicsPath path = RoundedRect(rect, r))
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    rect,
                    Color.FromArgb(255, 29, 46, 66),
                    Color.FromArgb(255, 17, 25, 34),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(bg, path);
                    using (Pen border = new Pen(Color.FromArgb(140, 102, 192, 244), Math.Max(1.5f, size * 0.025f)))
                    {
                        g.DrawPath(border, path);
                    }
                }

                float stroke = Math.Max(2f, size * 0.085f);
                Color topColor = Color.FromArgb(255, 102, 192, 244);
                Color botColor = Color.FromArgb(255, 164, 208, 7);

                float yTop = size * 0.36f;
                float xLeft = size * 0.22f;
                float xRight = size * 0.78f;
                float head = size * 0.14f;

                using (Pen p = new Pen(topColor, stroke))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawLine(p, xLeft, yTop, xRight, yTop);
                    g.DrawLine(p, xRight - head, yTop - head * 0.78f, xRight, yTop);
                    g.DrawLine(p, xRight - head, yTop + head * 0.78f, xRight, yTop);
                }

                float yBot = size * 0.64f;
                using (Pen p = new Pen(botColor, stroke))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawLine(p, xRight, yBot, xLeft, yBot);
                    g.DrawLine(p, xLeft + head, yBot - head * 0.78f, xLeft, yBot);
                    g.DrawLine(p, xLeft + head, yBot + head * 0.78f, xLeft, yBot);
                }
            }
            return bmp;
        }

        public static string ResolveGameIcon(string steamPath, SteamGame game)
        {
            if (game == null) return AppIconPath;

            // 1. Check matching Desktop .url (and backup_url\ so moved shortcuts keep official Steam .ico!)
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string fromUrl = FindIconInUrlFolder(desktop, game.AppId);
            if (!string.IsNullOrEmpty(fromUrl) && File.Exists(fromUrl))
                return fromUrl;

            string fromBackup = FindIconInUrlFolder(ShortcutHelper.BackupUrlDir, game.AppId);
            if (!string.IsNullOrEmpty(fromBackup) && File.Exists(fromBackup))
                return fromBackup;

            // 2. Check steam\games\<hash>.ico matching square librarycache image filename
            if (!string.IsNullOrEmpty(steamPath) && !string.IsNullOrEmpty(game.SquareImagePath))
            {
                string hash = Path.GetFileNameWithoutExtension(game.SquareImagePath);
                string steamIco = Path.Combine(steamPath, "steam", "games", hash + ".ico");
                if (File.Exists(steamIco))
                    return steamIco;
            }

            // 3. Generate cached .ico from square librarycache jpg (or header image), trying each independently
            string cachedIco = Path.Combine(IconsDir, game.AppId + ".ico");
            if (File.Exists(cachedIco))
            {
                try
                {
                    if (new FileInfo(cachedIco).Length > 0)
                        return cachedIco;
                }
                catch { }
            }

            string[] candidates = new string[] { game.SquareImagePath, game.HeaderImagePath };
            foreach (string srcImage in candidates)
            {
                if (string.IsNullOrEmpty(srcImage) || !File.Exists(srcImage)) continue;
                try
                {
                    if (!Directory.Exists(IconsDir))
                        Directory.CreateDirectory(IconsDir);

                    using (Bitmap loaded = LoadBitmapUnlocked(srcImage))
                    using (Bitmap square = MakeSquareIcon(loaded, 256))
                    {
                        SavePngIcoAtomic(square, cachedIco, new int[] { 16, 32, 48, 256 });
                    }
                    if (File.Exists(cachedIco))
                        return cachedIco;
                }
                catch (Exception ex)
                {
                    Logger.Error("Errore conversione icona da " + srcImage + " per " + game.AppId, ex);
                }
            }

            // 4. Fallback to app icon
            EnsureAppIcon();
            return File.Exists(AppIconPath) ? AppIconPath : null;
        }

        private static string FindIconInUrlFolder(string folder, string appId)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return null;

            string[] files;
            try
            {
                files = Directory.GetFiles(folder, "*.url");
            }
            catch
            {
                return null;
            }

            string needle = "steam://rungameid/" + appId;
            foreach (string file in files)
            {
                try
                {
                    string[] lines = File.ReadAllLines(file);
                    bool matches = false;
                    string iconFile = null;
                    foreach (string line in lines)
                    {
                        if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                        {
                            string val = line.Substring(4).Trim();
                            if (string.Equals(val, needle, StringComparison.OrdinalIgnoreCase))
                                matches = true;
                        }
                        else if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                        {
                            iconFile = line.Substring(9).Trim();
                        }
                    }
                    if (matches && !string.IsNullOrEmpty(iconFile))
                        return iconFile;
                }
                catch
                {
                    // Skip unreadable .url and continue scanning others
                }
            }
            return null;
        }

        public static Bitmap LoadBitmapUnlocked(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image img = Image.FromStream(ms))
            {
                return new Bitmap(img);
            }
        }

        private static Bitmap MakeSquareIcon(Bitmap src, int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);

                int side = Math.Min(src.Width, src.Height);
                int sx = (src.Width - side) / 2;
                int sy = (src.Height - side) / 2;

                using (GraphicsPath path = RoundedRect(new RectangleF(0, 0, size, size), size * 0.14f))
                {
                    g.SetClip(path);
                    g.DrawImage(src, new Rectangle(0, 0, size, size), new Rectangle(sx, sy, side, side), GraphicsUnit.Pixel);
                }
            }
            return bmp;
        }

        public static void SavePngIcoAtomic(Bitmap source, string outPath, int[] sizes)
        {
            string tempPath = outPath + ".tmp." + Guid.NewGuid().ToString("N");
            try
            {
                SavePngIco(source, tempPath, sizes);
                if (File.Exists(outPath))
                    File.Replace(tempPath, outPath, null, true);
                else
                    File.Move(tempPath, outPath);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch { }
            }
        }

        public static void SavePngIco(Bitmap source, string outPath, int[] sizes)
        {
            List<byte[]> pngChunks = new List<byte[]>();
            foreach (int sz in sizes)
            {
                using (Bitmap resized = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(resized))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    g.DrawImage(source, 0, 0, sz, sz);

                    using (MemoryStream ms = new MemoryStream())
                    {
                        resized.Save(ms, ImageFormat.Png);
                        pngChunks.Add(ms.ToArray());
                    }
                }
            }

            using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)sizes.Length);

                int offset = 6 + (16 * sizes.Length);
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    byte[] data = pngChunks[i];
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
                    bw.Write((uint)data.Length);
                    bw.Write((uint)offset);
                    offset += data.Length;
                }

                for (int i = 0; i < pngChunks.Count; i++)
                {
                    bw.Write(pngChunks[i]);
                }
                fs.Flush(true);
            }
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
