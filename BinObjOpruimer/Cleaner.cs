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
                || name.Equals("obj", StringComparison.OrdinalIgnoreCase);
        }

        internal static string Normalize(string path)
        {
            string full = Path.GetFullPath(path);
            return full.Length > Path.GetPathRoot(full).Length ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : full;
        }

        internal static void CheckAncestors(string path)
        {
            for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
                if ((File.GetAttributes(dir.FullName) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Koppelingen/junctions worden overgeslagen: " + dir.FullName);
        }

        internal static void Scan(string root, bool includeBin, bool includeObj,
            Action<string> found, Action<string> visited, Action<string> error, CancellationToken token)
        {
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
                    // The chosen root itself is never a removal candidate.
                    if (!path.Equals(root, StringComparison.OrdinalIgnoreCase) && IsTarget(path))
                    {
                        bool bin = new DirectoryInfo(path).Name.Equals("bin", StringComparison.OrdinalIgnoreCase);
                        if ((bin && includeBin) || (!bin && includeObj)) { found(path); continue; }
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
