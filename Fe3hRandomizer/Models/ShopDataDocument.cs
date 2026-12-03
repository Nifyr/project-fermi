namespace Fe3hRandomizer.Models;
public sealed record ShopDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_shopdata.bin";
    public const int ExpectedLength = 18_676;
}
