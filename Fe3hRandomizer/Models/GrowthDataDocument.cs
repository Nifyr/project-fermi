namespace Fe3hRandomizer.Models;
public sealed record GrowthDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_growthdata.bin";
    public const int ExpectedLength = 1_404;
}
