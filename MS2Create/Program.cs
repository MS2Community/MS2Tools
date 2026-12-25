using System.Text;
using MiscUtils.Logging;
using MS2Lib;
using Logger = MiscUtils.Logging.SimpleLogger;
using LogMode = MiscUtils.Logging.LogMode;

namespace MS2Create;

internal class Program {
    private const int MinNumberArgs = 4;
    private const int OptionalNumberArgLog = 5;

    // An archive of 144,000 files takes this much memory in all, and nearly everything that is still in use at any time
    // stays so until the end. Collecting would stop every thread to find next to nothing. Past it that works as usual.
    private const long MemoryBeforeCollecting = 512L << 20;

    // args
    private static string _sourcePath;
    private static string _destinationPath;
    private static string _archiveName;
    private static MS2CryptoMode _cryptoMode;
    private static LogMode? _argsLogMode;

#if DEBUG
    private static readonly StreamWriter StreamWriter = new StreamWriter("output.log");
#endif

    private static async Task<int> Main(string[] commandLineArgs) {
#if DEBUG
        static void Out(string format, object[] args) {
            StreamWriter.WriteLine(args == null ? format : string.Format(format, args));
        }

        Logger.Out = DebugLogger.Out = Out;
        Logger.LoggingLevel = LogMode.Debug;
#else
        Logger.LoggingLevel = LogMode.Warning;
#endif

        bool succeeded = await RunAsync(commandLineArgs);

#if DEBUG
        StreamWriter.Dispose();
        Console.WriteLine("Press any key to close...");
        Console.ReadKey();
#endif

        // Scripts go by this. They cannot see an error message.
        return succeeded ? 0 : 1;
    }

    private static async Task<bool> RunAsync(string[] args) {
        if (!ParseArgs(args)) {
            DisplayArgsHelp();
            return false;
        }

        if (_argsLogMode.HasValue) {
            Logger.LoggingLevel = _argsLogMode.Value;
        }

        Logger.Verbose($"Archiving folder \"{_sourcePath}\" to \"{_destinationPath}\".");
        PostponeCollecting();
        try {
            await CreateArchive(_sourcePath, _destinationPath);
            return true;
        } catch (Exception ex) {
            Logger.Error(ex);
            return false;
        }
    }

    private static void PostponeCollecting() {
        // Where a good part of all there is goes to this, as in a small container, the rest does not do for the packing.
        if (GC.GetGCMemoryInfo().TotalAvailableMemoryBytes < 4 * MemoryBeforeCollecting) {
            return;
        }
        try {
            GC.TryStartNoGCRegion(MemoryBeforeCollecting);
        } catch (ArgumentOutOfRangeException) {
            // A runtime that is set up in another way may allow less. Then it simply collects as usual.
        }
    }

    private static async Task CreateArchive(string sourcePath, string destinationPath) {
        Directory.CreateDirectory(destinationPath);
        string dstArchive = Path.Combine(destinationPath, _archiveName);
        string headerPath = Path.ChangeExtension(dstArchive, "m2h");
        string dataPath = Path.ChangeExtension(dstArchive, "m2d");
        Logger.Info($"Archiving folder \"{_sourcePath}\" into \"{headerPath}\" and \"{dataPath}\"");

        if (!Directory.Exists(sourcePath)) {
            throw new Exception($"Directory doesn't exist \"{sourcePath}\".");
        }

        MS2SourceFile[] files = GetSourceFiles(sourcePath);

        await MS2Archive.CreateAsync(Repositories.Repos[_cryptoMode], files, headerPath, dataPath);
    }

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase) {
        ".xml", ".json", ".xblock", ".yml", ".yaml", ".txt", ".cs", ".cfg", ".ini",
        ".bat", ".sh", ".md", ".csv", ".html", ".htm", ".lua", ".ifl",
    };

    private static MS2SourceFile[] GetSourceFiles(string path) {
        if (!path.EndsWith(Path.DirectorySeparatorChar)) {
            path += Path.DirectorySeparatorChar;
        }

        return FolderScan.Run(path, (filePath, name, length) => {
            string extension = Path.GetExtension(filePath);
            return new MS2SourceFile(filePath, name, GetCompressionType(extension), TextExtensions.Contains(extension), length);
        });
    }

    private static CompressionType GetCompressionType(string extension) {
        return extension switch {
            ".png" => CompressionType.Png,
            ".usm" => CompressionType.Usm,
            _ => CompressionType.Zlib,
        };
    }

    private static void DisplayArgsHelp() {
        var sb = new StringBuilder();

        sb.AppendLine();
        sb.AppendLine("MS2Create - Thanks Miyu for this tool");
        sb.AppendLine("Description: ");
        sb.AppendLine("Creates a MapleStory2 archive from a given folder.");
        sb.AppendLine();
        sb.AppendLine("Usage: ");
        sb.AppendLine("MS2Create.exe <source> <destination> <archive name> <mode> [syncMode = Async] [logMode = Warning]");
        sb.AppendLine("<source> - the folder to be archived.");
        sb.AppendLine("<destination> - the folder where the archive will be created.");
        sb.AppendLine("<archive name> - the name of the resulting archive.");
        sb.AppendLine("<mode> - the mode to use to encrypt the archive.");
        sb.AppendLine("List of available modes: MS2F, NS2F, OS2F, PS2F");
        sb.AppendLine("<logMode> - optional; Debug, Verbose, Info, Warning or Error");

        Console.WriteLine(sb.ToString());
    }

    private static bool ParseArgs(string[] args) {
        if (args.Length < MinNumberArgs) {
            Logger.Error("not enough args");
            return false;
        }

        if (args.Any(string.IsNullOrWhiteSpace)) {
            Logger.Error("one or more of the args is not valid");
            return false;
        }

        _sourcePath = Path.GetFullPath(args[0]);
        _destinationPath = Path.GetFullPath(args[1]);
        _archiveName = args[2];
        _cryptoMode = (MS2CryptoMode) Enum.Parse(typeof(MS2CryptoMode), args[3]);

        if (args.Length >= OptionalNumberArgLog) {
            _argsLogMode = (LogMode) Enum.Parse(typeof(LogMode), args[OptionalNumberArgLog - 1]);
        }

        return true;
    }
}
