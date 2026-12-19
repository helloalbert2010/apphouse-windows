using System;
using System.IO;
using System.Text;

namespace AppHouse
{
    internal sealed class AppSettings
    {
        private const string FolderPreference = "apps-folder.txt";
        private const string ViewPreference = "list-view";
        private readonly string storageDirectory;

        internal AppSettings() : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppHouse")) { }

        internal AppSettings(string storageDirectory)
        {
            this.storageDirectory = storageDirectory;
        }

        internal string DefaultAppsFolder { get { return Path.Combine(storageDirectory,"Apps"); } }
        private string FolderPath { get { return Path.Combine(storageDirectory,FolderPreference); } }
        private string ViewPath { get { return Path.Combine(storageDirectory,ViewPreference); } }

        internal string ReadAppsFolder()
        {
            try
            {
                // Keep a valid path even if the drive or share is currently disconnected.
                if (File.Exists(FolderPath)) return NormalizeFolder(File.ReadAllText(FolderPath).TrimEnd('\r','\n'));
            }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            try { Directory.CreateDirectory(DefaultAppsFolder); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return DefaultAppsFolder;
        }

        internal string SetAppsFolder(string path)
        {
            path = NormalizeFolder(path);
            if (StringComparer.OrdinalIgnoreCase.Equals(path,DefaultAppsFolder)) return RestoreDefaultAppsFolder();
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException(path);

            Directory.CreateDirectory(storageDirectory);
            string temp = Path.Combine(storageDirectory,Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temp,path + Environment.NewLine,new UTF8Encoding(false));
                if (File.Exists(FolderPath)) File.Replace(temp,FolderPath,null);
                else File.Move(temp,FolderPath);
            }
            finally
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return path;
        }

        internal string RestoreDefaultAppsFolder()
        {
            Directory.CreateDirectory(DefaultAppsFolder);
            File.Delete(FolderPath);
            return DefaultAppsFolder;
        }

        internal bool ReadListView() { return File.Exists(ViewPath); }

        internal void SetListView(bool list)
        {
            if (list)
            {
                Directory.CreateDirectory(storageDirectory);
                File.WriteAllText(ViewPath,"1");
            }
            else if (File.Exists(ViewPath)) File.Delete(ViewPath);
        }

        private static string NormalizeFolder(string path)
        {
            bool drive = path.Length >= 3 && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
            bool unc = path.StartsWith(@"\\",StringComparison.Ordinal);
            if (!drive && !unc) throw new ArgumentException("Expected an absolute folder path.");
            string full = Path.GetFullPath(path);
            if (full.Length == Path.GetPathRoot(full).Length) return full;
            return full.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        }
    }
}
