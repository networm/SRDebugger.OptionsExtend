using System;
using System.Collections.Generic;

namespace SRDebugger.OptionsExtend
{
    /// <summary>
    /// Parses Option Category strings that use '/' as a parent/child path,
    /// e.g. "活动/卡牌活动".
    /// </summary>
    public static class CategoryPath
    {
        public const char Separator = '/';

        public static string GetRootSegment(string category)
        {
            if (string.IsNullOrEmpty(category))
            {
                return category;
            }

            var index = category.IndexOf(Separator);
            return index < 0 ? category : category.Substring(0, index);
        }

        public static string GetDisplayName(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return path;
            }

            var index = path.LastIndexOf(Separator);
            return index < 0 ? path : path.Substring(index + 1);
        }

        public static string GetParent(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            var index = path.LastIndexOf(Separator);
            return index < 0 ? null : path.Substring(0, index);
        }

        public static bool IsUnder(string category, string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return true;
            }

            if (string.IsNullOrEmpty(category))
            {
                return false;
            }

            if (category == path)
            {
                return true;
            }

            return category.StartsWith(path + Separator, StringComparison.Ordinal);
        }

        public static string GetChildSegment(string category, string path)
        {
            if (string.IsNullOrEmpty(category))
            {
                return null;
            }

            if (string.IsNullOrEmpty(path))
            {
                return GetRootSegment(category);
            }

            if (category == path)
            {
                return null;
            }

            var prefix = path + Separator;
            if (!category.StartsWith(prefix, StringComparison.Ordinal))
            {
                return null;
            }

            var remainder = category.Substring(prefix.Length);
            if (remainder.Length == 0)
            {
                return null;
            }

            var index = remainder.IndexOf(Separator);
            return index < 0 ? remainder : remainder.Substring(0, index);
        }

        public static string Combine(string parent, string child)
        {
            if (string.IsNullOrEmpty(parent))
            {
                return child;
            }

            if (string.IsNullOrEmpty(child))
            {
                return parent;
            }

            return parent + Separator + child;
        }

        public static List<string> CollectChildSegments(IEnumerable<string> categories, string path)
        {
            var set = new HashSet<string>();

            foreach (var category in categories)
            {
                var child = GetChildSegment(category, path);
                if (!string.IsNullOrEmpty(child))
                {
                    set.Add(child);
                }
            }

            var list = new List<string>(set);
            list.Sort(StringComparer.Ordinal);
            return list;
        }
    }
}
