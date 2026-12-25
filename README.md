# MS2Tools
Each tool has a help text showing up when ran with no arguments, check it out!

MS2Create reads files only when their turn comes, so its memory does not grow with the archive but with the number of CPU threads and with big files. With 12 threads, the archives of the game take up to about 800 MB. A single file can have at most 1.6 GB. MS2Extract holds the file list of the archive in memory and one file at a time, or one per CPU thread with Async. I cannot help with anything related to "OutOfMemoryException" errors.

MS2Create writes `<name>.m2h.partial` and `<name>.m2d.partial`, then renames them once the archive is complete. So it has to be allowed to create files in the destination, which needs room for the old and the new archive at the same time, and a hard link to the old archive keeps the old contents. The new archive takes over the file mode of the old one on Linux, and gets the permissions of its folder on Windows. During the renames, the previous archive is called `<name>.m2h.replaced` and `<name>.m2d.replaced`.

A run that fails leaves the previous archive as it was and exits with a code other than 0. One that is killed leaves its `.partial` files, and if that happened during the renames, the previous archive may still have its `.replaced` names. The next run for the same archive that succeeds removes all of these.

I recommend to use the provided powershell scripts (.ps1 files) (with the necessary personal edits) for each tool.
By default the scripts are made to use syncMode 0 (Sync) so if you want faster extraction/creation you must set it to Async or 1.

# Building

```sh
dotnet build MS2Tools.sln -c Release
```

That produces framework-dependent output and needs a .NET 8 runtime installed to run.

To produce standalone binaries that carry their own runtime, use `publish.sh`:

```sh
./publish.sh                          # publishes for the current machine
./publish.sh --rid linux-x64          # publishes for another architecture
./publish.sh --rid win-x64 --out dist
```

The binaries land in `publish/<rid>/` and need no installed .NET runtime.

## Why the publish is self-contained

So that the binaries run on machines without .NET 8. It has nothing to do with the bytes
of an archive.

## Why MS2Lib has its own compressor

Archive bytes have to stay reproducible: a client is served archives built on whichever
machine happened to run the build, and the server ingests the same output. What
`System.IO.Compression` writes depends on the machine, even in a self-contained publish:

* On Linux, .NET 8 loads the system's `libz.so.1`, so the bytes depend on what the
  distribution ships. Stock zlib 1.2.11, 1.2.13 and 1.3.1 give the same ones.
* On Windows x64, .NET 8 brings a fork of zlib that finds other matches. Archives that
  older Windows builds of MS2Create packed differ from the Linux ones for that reason.
* Microsoft's .NET 9 and 10 use zlib-ng, which gives different bytes again.

`Zlib9Compressor` in MS2Lib is plain C# and writes what stock zlib writes at level 9, byte
for byte, so `linux-x64`, `linux-arm64` and `win-x64` builds of MS2Create give the same
`.m2d` and `.m2h` files. Nothing that writes an archive may use `ZLibStream` or
`DeflateStream`, and a test in MS2Lib.Tests checks that. Reading an archive still uses
`ZLibStream`, because every zlib decompresses to the same bytes.

## Checking that archive bytes still match

`determinism-check.sh` builds a few folders from a LithMS2-XML checkout and
compares the result against recorded sha256 hashes:

```sh
./determinism-check.sh                       # uses publish/<rid>/MS2Create and ../LithMS2-XML
./determinism-check.sh --xml-repo /path/to/LithMS2-XML
```

It exits non-zero when the bytes differ, which means output from that build must not be
deployed. Each case is pinned to the commit that last changed its source folder, and a
case whose folder has moved on or has uncommitted edits is skipped rather than reported
as a mismatch. A run that skips every case fails, because it has checked nothing.

# MS2Extract
This is what you need if you want to extract the files from the MapleStory 2 game archives!

```
Usage: MS2Extract.exe <source> <destination> [syncMode = Async] [logMode = Warning]
```

`<source>` and `<destination>` are required arguments while `[syncMode]` and `[logMode]` are optional and default to Async and Warning respectively.

`<source>` can be either:
* a directory: it will extract all MapleStory 2 game archives from that folder and all subfolders
* a file: it will extract only the specified file, you are not required to specify the extension so you can use either "Image", "Image.m2h" or "Image.m2d"

`<destination>` must be a folder, this is where the extracted files will be placed.

`[syncMode]` by default is Async. This has 2 different modes, Sync or Async or you can use 0 and 1 respectively. Sync will try to use less resources (CPU and RAM) while Async will use everything that it can get.

`[logMode]` is the logging level of the output produced by the application, you can use either names or numbers, the following are valid: Debug, Verbose, Info, Warning, Error; in the same order are also for the numbers: 0, 1, 2, 3, 4.

# MS2Create
This tool is for creating your own MapleStory 2 game archive!

```
Usage: MS2Create.exe <source> <destination> <archive name> <mode> [syncMode = Async] [logMode = Warning]
```

`<source>`, `<destination>`, `<archive name>` and <mode> are required arguments while `[syncMode]` and `[logMode]` are optional and default to Async and Warning respectively.

`<source>` must be a folder, all the files, folders and subfolders from the given folder will be in the archive.

`<destination>` must be a folder, this is where the created archive will be placed.

`<archive name>` is the name you want to give to the archive.

`<mode>` is the encryption mode for the archive. The supported modes are MS2F, NS2F, OS2F and PS2F or you can use 1177703245, 1177703246, 1177703247, 1177703248 respectively.

`[syncMode]` by default is Async. This has 2 different modes, Sync or Async or you can use 0 and 1 respectively. Sync will try to use less resources (CPU and RAM) while Async will use everything that it can get.

`[logMode]` is the logging level of the output produced by the application, you can use either names or numbers, the following are valid: Debug, Verbose, Info, Warning, Error; in the same order are also for the numbers: 0, 1, 2, 3, 4.


# MS2FileHeaderExporter
This is not important, it's just there for exporting some heading data of the archives. (debug stuff)
