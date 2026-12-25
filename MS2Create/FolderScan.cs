using System.IO.Enumeration;
using System.Runtime.ExceptionServices;
using MS2Lib;

namespace MS2Create;

/// <summary>
///     Lists every file below a folder, the same ones as <see cref="Directory.GetFiles(string, string, SearchOption)" />,
///     in the order an archive holds them: by their path inside the folder, compared character by character.
///     <para>
///         With 100,000 files, asking for their lengths and sorting them on one thread takes a good part of the whole
///         run, so the folders are shared out between threads and each one is sorted by itself. Putting the folders
///         together again is then only a walk through the tree.
///     </para>
/// </summary>
internal sealed class FolderScan {
    /// <summary>Makes the archive's entry for a file from where it is, its path inside the archive and its length.</summary>
    public delegate MS2SourceFile FileFactory(string filePath, string name, long length);

    private static readonly EnumerationOptions Options = new() {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
    };

    /// <param name="Name">Its path inside the archive, with a slash at the end unless it is the folder being listed.</param>
    private sealed record Folder(string Path, string Name) {
        public Entry[] Entries { get; set; }
    }

    /// <summary>A file, or a folder with more of them.</summary>
    private sealed record Entry(string Name, MS2SourceFile File, Folder Folder);

    private readonly FileFactory _toFile;
    private readonly Stack<Folder> _folders = new();
    private int _fileCount;
    private int _busyThreads;
    private bool _hasBackslash;
    private Exception _failure;

    private FolderScan(FileFactory toFile) {
        _toFile = toFile;
    }

    public static MS2SourceFile[] Run(string path, FileFactory toFile) {
        var scan = new FolderScan(toFile);
        var root = new Folder(path, string.Empty);
        scan.ScanFolder(root);

        // most archives have no folders inside, and then there is nothing to share
        var threads = new Thread[Math.Min(Environment.ProcessorCount, scan._folders.Count)];
        for (int i = 0; i < threads.Length; i++) {
            // in the background, so that they do not keep the process alive if a later one cannot be started
            threads[i] = new Thread(scan.ScanFolders) { IsBackground = true };
            threads[i].Start();
        }
        foreach (Thread thread in threads) {
            thread.Join();
        }
        if (scan._failure != null) {
            ExceptionDispatchInfo.Throw(scan._failure);
        }

        var files = new MS2SourceFile[scan._fileCount];
        int count = 0;
        Collect(root, files, ref count);
        if (scan._hasBackslash) {
            // On Linux this can be part of a file's name. It becomes a slash, and then the folders are not in order.
            Array.Sort(files, (a, b) => string.CompareOrdinal(a.Name, b.Name));
        }

        return files;
    }

    private void ScanFolders() {
        while (TakeFolder() is { } folder) {
            Exception failure = null;
            try {
                ScanFolder(folder);
            } catch (Exception ex) {
                failure = ex;
            }

            lock (_folders) {
                _failure ??= failure;
                _busyThreads--;
                Monitor.PulseAll(_folders);
            }
        }
    }

    private Folder TakeFolder() {
        lock (_folders) {
            // a thread that is still busy may find more folders
            while (_folders.Count == 0 && _busyThreads > 0 && _failure == null) {
                Monitor.Wait(_folders);
            }
            if (_folders.Count == 0 || _failure != null) {
                return null;
            }

            _busyThreads++;
            return _folders.Pop();
        }
    }

    private void ScanFolder(Folder folder) {
        bool hasBackslash = false;
        Entry[] entries = new FileSystemEnumerable<Entry>(folder.Path, ToEntry, Options).ToArray();

        // Folders already end in a slash here, which puts "a-b" before "a/c", as in the complete paths.
        int start = folder.Name.Length;
        Array.Sort(entries, (a, b) => a.Name.AsSpan(start).SequenceCompareTo(b.Name.AsSpan(start)));
        folder.Entries = entries;

        lock (_folders) {
            foreach (Entry entry in entries) {
                if (entry.Folder != null) {
                    _folders.Push(entry.Folder);
                } else {
                    _fileCount++;
                }
            }
            _hasBackslash |= hasBackslash;
        }

        Entry ToEntry(ref FileSystemEntry entry) {
            string name = string.Concat(folder.Name, entry.FileName);
            if (name.Contains('\\')) {
                name = name.Replace('\\', '/');
                hasBackslash = true;
            }

            if (entry.IsDirectory) {
                name += '/';
                return new Entry(name, null, new Folder(entry.ToFullPath(), name));
            }

            return new Entry(name, _toFile(entry.ToFullPath(), name, entry.Length), null);
        }
    }

    private static void Collect(Folder folder, MS2SourceFile[] files, ref int count) {
        foreach (Entry entry in folder.Entries) {
            if (entry.File != null) {
                files[count++] = entry.File;
            } else {
                Collect(entry.Folder, files, ref count);
            }
        }
    }
}
