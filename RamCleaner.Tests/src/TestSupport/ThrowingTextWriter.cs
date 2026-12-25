using System.Text;

namespace RamCleaner.Tests;

internal sealed class ThrowingTextWriter : TextWriter
{
    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) =>
        throw new IOException("output writer failure");

    public override void Write(string? value) =>
        throw new IOException("output writer failure");

    public override void WriteLine(string? value) =>
        throw new IOException("output writer failure");
}
