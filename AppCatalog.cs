using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace AppHouse
{
    internal sealed class AppEntry
    {
        internal readonly string Path;
        internal readonly string Name;
        internal readonly Lazy<string[]> Keywords;

        internal AppEntry(string path, string name)
        {
            Path = path;
            Name = name;
            // Keep the system transliterator off the startup path.
            Keywords = new Lazy<string[]>(() => AppCatalog.KeywordsFor(name));
        }
    }

    internal static class AppCatalog
    {
        private static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".lnk", ".url", ".exe", ".appref-ms", ".bat", ".cmd", ".com", ".msc", ".cpl"
        };
        private static readonly Regex ShortcutSuffix = new Regex(
            @"\s*[-–—]\s*(?:快捷方式|shortcut)(?:\s*\(\d+\))?$", RegexOptions.IgnoreCase);
        private static readonly Regex Han = new Regex(@"[\u3400-\u9FFF]+");
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "百度网盘", "baidunetdisk bdywp" }, { "钉钉", "dingtalk" },
            { "夸克", "quark" }, { "飞书", "lark" },
            { "回收站", "recyclebin trash" }, { "剪映专业版", "capcut jianyingpro" },
            { "扣子", "coze" }, { "网易发烧游戏", "fevergames" },
            { "网易云音乐", "cloudmusic netease" }, { "微信", "wechat" },
            { "我的世界", "minecraft mc" }, { "Bambu Studio", "拓竹 tuozhu" },
            { "Counter-Strike 2", "cs2 反恐精英" }, { "Google Chrome", "谷歌 谷歌浏览器 guge" },
            { "Plain Craft Launcher 2", "pcl pcl2" }, { "Portal 2", "传送门" },
            { "Unreal Engine", "虚幻引擎 ue ue5" }, { "UU远程", "gameviewer" }
        };

        internal static List<AppEntry> Scan(string directory)
        {
            var apps = new List<AppEntry>();
            if (!Directory.Exists(directory)) return apps;
            var pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(directory));
            while (pending.Count > 0)
            {
                FileSystemInfo[] contents;
                try { contents = pending.Pop().GetFileSystemInfos(); }
                catch (UnauthorizedAccessException) { continue; }
                catch (IOException) { continue; }

                // Keep the original in preference to a numbered copy. Only collapse
                // shortcuts with the same label and identical bytes in one folder.
                var links = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in contents.OrderBy(x => x.Name.Length))
                {
                    if ((item.Attributes & (FileAttributes.System | FileAttributes.Hidden)) != 0) continue;
                    if (item is DirectoryInfo)
                    {
                        if ((item.Attributes & FileAttributes.ReparsePoint) == 0)
                            pending.Push((DirectoryInfo)item);
                        continue;
                    }
                    if (!Extensions.Contains(item.Extension)) continue;
                    string name = Path.GetFileNameWithoutExtension(item.Name);
                    if (item.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                        item.Extension.Equals(".url", StringComparison.OrdinalIgnoreCase))
                    {
                        name = ShortcutSuffix.Replace(name, "").Trim();
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            name = name.Substring(0, name.Length - 4);
                        string original;
                        if (links.TryGetValue(name, out original) && SameShortcut(original, (FileInfo)item))
                            continue;
                        links[name] = item.FullName;
                    }
                    if (name.Length > 0) apps.Add(new AppEntry(item.FullName, name));
                }
            }

            // Chinese labels first, then other labels, with Explorer's numeric ordering.
            apps.Sort((a, b) =>
            {
                int group = IsHan(b.Name[0]).CompareTo(IsHan(a.Name[0]));
                if (group != 0) return group;
                int order = StrCmpLogicalW(a.Name, b.Name);
                return order != 0 ? order : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
            });
            return apps;
        }

        private static bool IsHan(char c) { return c >= '\u3400' && c <= '\u9FFF'; }

        private static bool SameShortcut(string path, FileInfo other)
        {
            try
            {
                return other.Length <= 1024 * 1024 && new FileInfo(path).Length == other.Length &&
                       File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(other.FullName));
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static List<AppEntry> Search(List<AppEntry> all, string query)
        {
            string key = Compact(query ?? "");
            if (key.Length == 0) return new List<AppEntry>(all);
            // Stable ordering preserves the catalog order within each match rank.
            return all.Select(app => new { App = app, Rank = Rank(app.Keywords.Value, key) })
                      .Where(x => x.Rank < 9).OrderBy(x => x.Rank).Select(x => x.App).ToList();
        }

        private static int Rank(string[] keywords, string key)
        {
            int best = 9;
            for (int i = 0; i < keywords.Length; i++)
            {
                int pos = keywords[i].IndexOf(key, StringComparison.Ordinal);
                if (pos < 0) continue;
                int rank = keywords[i].Length == key.Length ? 0 : (pos == 0 ? 2 : 4);
                best = Math.Min(best, rank + (i == 0 ? 0 : 1));
            }
            return best;
        }

        private static string Compact(string value)
        {
            // Preserve '+' so Codex and Codex++ are independently searchable.
            return new string(value.Normalize(NormalizationForm.FormKC).ToLowerInvariant()
                .Where(c => Char.IsLetterOrDigit(c) || c == '+' || c == '#').ToArray());
        }

        internal static string[] KeywordsFor(string name)
        {
            var words = new List<string> { Compact(name) };
            string aliases;
            if (Aliases.TryGetValue(name, out aliases)) words.AddRange(aliases.Split(' '));
            if (Han.IsMatch(name))
            {
                // Keep Latin portions of mixed names verbatim, e.g. UU远程 -> uuyc.
                var full = new StringBuilder();
                var initials = new StringBuilder();
                int start = 0;
                foreach (Match run in Han.Matches(name))
                {
                    string prefix = name.Substring(start, run.Index - start);
                    string latin = Romanize(run.Value);
                    if (run.Value.Contains("音乐")) latin = latin.Replace("yin le", "yin yue");
                    if (run.Value.Contains("银行")) latin = latin.Replace("yin xing", "yin hang");
                    full.Append(prefix).Append(latin);
                    initials.Append(prefix);
                    foreach (string part in latin.Split(' '))
                        if (part.Length > 0) initials.Append(part[0]);
                    start = run.Index + run.Length;
                }
                words.Add(Compact(full.Append(name.Substring(start)).ToString()));
                words.Add(Compact(initials.Append(name.Substring(start)).ToString()));
            }
            return words.ToArray();
        }

        // ICU ships with Windows 11. The native handle is local to each lazy index
        // operation so overlapping refreshes do not share transliterator state.
        private static string Romanize(string name)
        {
            const string id = "Han-Latin; Latin-ASCII";
            int error = 0;
            IntPtr trans = IntPtr.Zero;
            try
            {
                trans = utrans_openU(id, id.Length, 0, IntPtr.Zero, 0, IntPtr.Zero, ref error);
                if (trans == IntPtr.Zero || error > 0) return name;
                var text = new StringBuilder(name, name.Length * 12 + 16);
                int length = name.Length, limit = length;
                utrans_transUChars(trans, text, ref length, text.Capacity, 0, ref limit, ref error);
                return error > 0 ? name : text.ToString();
            }
            catch (DllNotFoundException) { return name; }
            catch (EntryPointNotFoundException) { return name; }
            finally { if (trans != IntPtr.Zero) utrans_close(trans); }
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StrCmpLogicalW(string left, string right);

        [DllImport("icu.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern IntPtr utrans_openU(string id, int length, int direction, IntPtr rules,
            int rulesLength, IntPtr parseError, ref int error);
        [DllImport("icu.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern void utrans_transUChars(IntPtr trans, StringBuilder text, ref int length,
            int capacity, int start, ref int limit, ref int error);
        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern void utrans_close(IntPtr trans);
    }
}
