namespace Fe3hRandomizer.Models;
public sealed record ItemDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_data.bin";
    public const int ExpectedLength = 39_000;
}
