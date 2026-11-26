namespace RamCleaner.Tests;

internal sealed class TemporaryIni : IDisposable
{
    internal TemporaryIni(string content)
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".ini");
        File.WriteAllText(Path, content);
    }

    internal string Path { get; }

    public void Dispose()
    {
        if (File.Exists(Path))
            File.Delete(Path);
    }

    internal static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(System.IO.Path.Combine(directory.FullName, "RamCleaner.slnx")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "RamCleaner repository root could not be found.");
    }
}
