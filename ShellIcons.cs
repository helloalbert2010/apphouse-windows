using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AppHouse
{
    internal static class ShellIcons
    {
        // Keep COM objects local to this call. Only immutable WPF pixels leave the worker.
        internal static BitmapSource Load(string path, int size)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            size = Math.Max(16, Math.Min(size, 256));
            BitmapSource image = null;
            try
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension == ".lnk") image = ReadLink(path, size);
                else if (extension == ".url") image = ReadInternetShortcut(path);
                else if (extension == ".exe" || extension == ".ico" || extension == ".cpl")
                    image = Extract(path, 0);
            }
            catch (Exception)
            {
                // A stale or nonstandard shortcut may still have a valid Shell icon.
            }
            try
            {
                if (image == null) image = ShellImage(path, size);
                if (image == null) return null;
                double scale = (double)size / Math.Max(image.PixelWidth, image.PixelHeight);
                if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
                image.Freeze();
                return image;
            }
            catch (Exception) { return null; }
        }

        private static BitmapSource ReadLink(string path, int size)
        {
            IShellLinkW link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 0); // STGM_READ, no Resolve or activation.
                var buffer = new StringBuilder(4096);
                int index;
                // A custom icon takes precedence over the executable (e.g. a script host).
                if (link.GetIconLocation(buffer, buffer.Capacity, out index) >= 0)
                {
                    var custom = Extract(buffer.ToString(), index);
                    if (custom != null) return custom;
                }
                buffer.Clear();
                const uint RawPath = 4;
                if (link.GetPath(buffer, buffer.Capacity, IntPtr.Zero, RawPath) >= 0)
                {
                    var target = Extract(buffer.ToString(), 0);
                    if (target != null) return target;
                }

                // Store applications have an app ID instead of an executable. Reopen
                // through AppsFolder to avoid a generic white document for stale PIDLs.
                IntPtr pidl;
                if (link.GetIDList(out pidl) < 0 || pidl == IntPtr.Zero) return null;
                try
                {
                    string name;
                    const uint DesktopAbsoluteParsing = 0x80028000;
                    if (SHGetNameFromIDList(pidl, DesktopAbsoluteParsing, out name) < 0 ||
                        String.IsNullOrEmpty(name)) return null;
                    if (name.StartsWith("::", StringComparison.Ordinal)) return ShellImage(name, size);
                    if (name.IndexOfAny(new[] { ':', '\\', '/' }) < 0)
                        return ShellImage(@"shell:AppsFolder\" + name, size);
                    return null;
                }
                finally { Marshal.FreeCoTaskMem(pidl); }
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        private static BitmapSource ReadInternetShortcut(string path)
        {
            // The profile API handles both legacy Windows code pages and UTF-16.
            var value = new StringBuilder(4096);
            if (GetPrivateProfileString("InternetShortcut", "IconFile", null, value, value.Capacity, path) == 0)
                return null;
            string icon = Environment.ExpandEnvironmentVariables(value.ToString());
            GetPrivateProfileString("InternetShortcut", "IconIndex", "0", value, value.Capacity, path);
            int index;
            Int32.TryParse(value.ToString(), out index);

            // Steam sometimes supplies only a 32/48 px shortcut icon. If this game
            // also has a matching local executable, prefer its high-resolution icon.
            if (index == 0 && icon.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) &&
                icon.IndexOf(@"\steam\games\", StringComparison.OrdinalIgnoreCase) >= 0 &&
                Path.IsPathRooted(icon) && !icon.StartsWith(@"\\", StringComparison.Ordinal))
            {
                var games = new FileInfo(icon).Directory;
                string game = Path.GetFileNameWithoutExtension(path);
                if (games != null && games.Parent != null && games.Parent.Parent != null &&
                    !String.IsNullOrWhiteSpace(game) && game != "." && game != "..")
                {
                    string exe = Path.Combine(games.Parent.Parent.FullName, "steamapps", "common", game, game + ".exe");
                    if (File.Exists(exe) && IsSmallIcon(icon))
                    {
                        var highResolution = Extract(exe, 0);
                        if (highResolution != null) return highResolution;
                    }
                }
            }
            return Extract(icon, index);
        }

        private static bool IsSmallIcon(string path)
        {
            if (!File.Exists(path)) return true;
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                if (reader.ReadUInt32() != 0x00010000) return false;
                int count = reader.ReadUInt16();
                if (count < 1 || reader.BaseStream.Length < 6 + 16 * count) return false;
                for (int i = 0; i < count; ++i)
                {
                    reader.BaseStream.Position = 6 + 16 * i;
                    int width = reader.ReadByte(); // Zero represents 256 in an ICO directory.
                    if (width == 0 || width > 48) return false;
                }
                return true;
            }
        }

        private static BitmapSource Extract(string path, int index)
        {
            if (String.IsNullOrWhiteSpace(path)) return null;
            path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            if (!Path.IsPathRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
                !File.Exists(path)) return null;
            // Asking directly for 96/128 can make Windows upscale the 48 px frame
            // even when a full 256 px PNG is embedded in the same icon group.
            IntPtr icon = IntPtr.Zero;
            try
            {
                if (PrivateExtractIcons(path, index, 256, 256, out icon, IntPtr.Zero, 1, 0) != 1 ||
                    icon == IntPtr.Zero) return null;
                return Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
            finally { if (icon != IntPtr.Zero) DestroyIcon(icon); }
        }

        private static BitmapSource ShellImage(string name, int size)
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            IShellItemImageFactory factory;
            if (SHCreateItemFromParsingName(name, IntPtr.Zero, ref iid, out factory) < 0) return null;
            IntPtr bitmap = IntPtr.Zero;
            try
            {
                const uint IconOnly = 4, BiggerSizeOk = 1;
                if (factory.GetImage(new NativeSize { Width = size, Height = size },
                                     IconOnly | BiggerSizeOk, out bitmap) < 0 || bitmap == IntPtr.Zero)
                    return null;
                return Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty,
                                                            BitmapSizeOptions.FromEmptyOptions());
            }
            finally
            {
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                Marshal.ReleaseComObject(factory);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize { public int Width, Height; }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,
                                      int count, IntPtr data, uint flags);
            [PreserveSig] int GetIDList(out IntPtr pidl);
            // Unused vtable slots up to GetIconLocation.
            void SetIDList();
            void GetDescription();
            void SetDescription();
            void GetWorkingDirectory();
            void SetWorkingDirectory();
            void GetArguments();
            void SetArguments();
            void GetHotkey();
            void SetHotkey();
            void GetShowCmd();
            void SetShowCmd();
            [PreserveSig] int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,
                                              int count, out int index);
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(NativeSize size, uint flags, out IntPtr bitmap);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetPrivateProfileString(string section, string key, string fallback,
                                                           StringBuilder value, int capacity, string file);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr bind, ref Guid iid,
                                                              out IShellItemImageFactory item);
        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdn,
                                                       [MarshalAs(UnmanagedType.LPWStr)] out string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint PrivateExtractIcons(string file, int index, int width, int height,
                                                        out IntPtr icon, IntPtr id, uint count, uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr bitmap);
    }
}
