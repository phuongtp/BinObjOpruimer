using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.VisualBasic.FileIO;

namespace BinObjOpruimer
{
    internal static class Cleaner
    {
        internal static bool IsTarget(string path)
        {
            string name = new DirectoryInfo(path).Name;
            return name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
                || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase);
        }

        internal static string Normalize(string path)
        {
            string full = Path.GetFullPath(path);
            return full.Length > Path.GetPathRoot(full).Length ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : full;
        }

        private static readonly string ApplicationDirectory =
            Normalize(Path.GetDirectoryName(typeof(Cleaner).Assembly.Location));

        private static bool IsSameOrChild(string path, string parent)
        {
            path = Normalize(path); parent = Normalize(parent);
            string prefix = parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            return path.Equals(parent, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsProtected(string path)
        {
            // Protect the running EXE's folder, its children and all its ancestors.
            return IsSameOrChild(path, ApplicationDirectory)
                || IsSameOrChild(ApplicationDirectory, path);
        }

        private static void EnsureNotProtected(string path)
        {
            if (IsProtected(path))
                throw new IOException("Beveiligd: deze map bevat de actieve applicatie of ligt in de programmamap: " + path);
        }

        internal static void CheckAncestors(string path)
        {
            for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
                if ((File.GetAttributes(dir.FullName) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Koppelingen/junctions worden overgeslagen: " + dir.FullName);
        }

        internal static void Scan(string root, bool includeBin, bool includeObj, bool includeNodeModules,
            Action<string> found, Action<string> visited, Action<string> error, CancellationToken token)
        {
            root = Normalize(root);
            CheckAncestors(root);
            var pending = new Stack<string>(); pending.Push(root);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string path = pending.Pop();
                visited(path);
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                    if (IsSameOrChild(path, ApplicationDirectory))
                    {
                        error(path + ": overgeslagen (eigen programmamap beveiligd).");
                        continue;
                    }
                    // The chosen root itself is never a removal candidate.
                    if (!path.Equals(root, StringComparison.OrdinalIgnoreCase) && IsTarget(path))
                    {
                        if (IsProtected(path))
                        {
                            error(path + ": overgeslagen (bevat de actieve applicatie).");
                            continue;
                        }
                        bool bin = new DirectoryInfo(path).Name.Equals("bin", StringComparison.OrdinalIgnoreCase);
                        bool obj = new DirectoryInfo(path).Name.Equals("obj", StringComparison.OrdinalIgnoreCase);
                        bool node= new DirectoryInfo(path).Name.Equals("node_modules", StringComparison.OrdinalIgnoreCase);
                        if ((bin && includeBin) || (obj && includeObj) || (node && includeNodeModules)) { found(path); continue; }
                    }
                    foreach (string child in Directory.GetDirectories(path)) pending.Push(child);
                }
                catch (Exception ex) when (FileError(ex)) { error(path + ": " + ex.Message); }
            }
        }

        internal static void Recycle(string root, string candidate, CancellationToken token)
        {
            root = Normalize(root); candidate = Normalize(candidate);
            string prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !IsTarget(candidate))
                throw new IOException("Map valt buiten de gekozen hoofdmap of heet geen bin/obj.");
            EnsureNotProtected(candidate);
            CheckAncestors(candidate);
            // Do not hand trees containing junctions or symlinks to the shell.
            var pending = new Stack<string>(); pending.Push(candidate);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string dir = pending.Pop();
                foreach (string entry in Directory.EnumerateFileSystemEntries(dir))
                {
                    token.ThrowIfCancellationRequested();
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Map bevat een koppeling/junction; overgeslagen: " + entry);
                    if ((attributes & FileAttributes.Directory) != 0) pending.Push(entry);
                }
            }
            token.ThrowIfCancellationRequested();
            EnsureNotProtected(candidate);
            CheckAncestors(candidate);
            FileSystem.DeleteDirectory(candidate, UIOption.AllDialogs, RecycleOption.SendToRecycleBin,
                UICancelOption.ThrowException);
        }

        internal static bool FileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException
                || ex is NotSupportedException || ex is System.Security.SecurityException
                || ex is System.Runtime.InteropServices.COMException;
        }
    }
}
