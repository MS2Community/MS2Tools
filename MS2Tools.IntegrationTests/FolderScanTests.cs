using Microsoft.VisualStudio.TestTools.UnitTesting;
using MS2Create;
using MS2Lib;

namespace MS2Tools.IntegrationTests;

// The order decides the ids and offsets of the files, so a mistake in it changes the archive.
[TestClass]
public class FolderScanTests {
    private string _folder = "";

    [TestInitialize]
    public void Initialize() {
        _folder = Directory.CreateTempSubdirectory("ms2create").FullName;
    }

    [TestCleanup]
    public void Cleanup() {
        Directory.Delete(_folder, true);
    }

    private void AddFile(string name, int length = 0) {
        string path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[length]);
    }

    /// <summary>Checks the scan against a sort of the complete relative paths, which is what it stands in for.</summary>
    private void AssertScan(int expectedCount) {
        string root = _folder + Path.DirectorySeparatorChar;
        (string Path, string Name, long Length)[] expected = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => (path, path[root.Length..].Replace('\\', '/'), new FileInfo(path).Length))
            .OrderBy(file => file.Item2, StringComparer.Ordinal)
            .ToArray();
        Assert.AreEqual(expectedCount, expected.Length);

        MS2SourceFile[] files = FolderScan.Run(root, (path, name, length) => new MS2SourceFile(path, name, CompressionType.Zlib, false, length));

        CollectionAssert.AreEqual(expected, files.Select(file => (file.FilePath, file.Name, file.LengthHint ?? -1)).ToArray());
    }

    [TestMethod]
    public void Run_NamesAroundTheSlash_SortsByWholePath() {
        // '-' and '.' come before the slash and '0' after it, so a folder sorts differently with and without one
        string[] names = { "a/c", "a/z/1", "a-b", "a-b2/c", "a.b", "a.b2/c", "a0", "a b/c", "ab/c", "a!", "Z", "Z1/a", "\u00e9/x", "\uac00", ".hidden", ".hidden2/x", "b/b/b/b/x", "b/b.x" };
        for (int i = 0; i < names.Length; i++) {
            AddFile(names[i], i);
        }

        AssertScan(names.Length);
    }

    [TestMethod]
    public void Run_ManyFolders_ListsEveryFile() {
        for (int i = 0; i < 300; i++) {
            AddFile($"{i % 7}/{i % 31}/{i % 3}/{i}", i);
        }

        AssertScan(300);
    }

    [TestMethod]
    public void Run_BackslashInName_SortsItAsSlash() {
        if (OperatingSystem.IsWindows()) {
            Assert.Inconclusive("Names cannot hold one there.");
        }
        string[] names = { "b\\c", "b\\0", "b/a", "b/d", "b/1/q", "b\\1\\a", "b-", "b0" };
        foreach (string name in names) {
            AddFile(name);
        }

        AssertScan(names.Length);
    }

    [TestMethod]
    public void Run_EmptyFolder_ReturnsNothing() {
        Directory.CreateDirectory(Path.Combine(_folder, "a", "b"));

        AssertScan(0);
    }

    [TestMethod]
    public void Run_FactoryFails_ThrowsThat() {
        AddFile("a/b/c");

        Assert.ThrowsException<InvalidDataException>(() => FolderScan.Run(_folder + Path.DirectorySeparatorChar, (_, _, _) => throw new InvalidDataException()));
    }
}
