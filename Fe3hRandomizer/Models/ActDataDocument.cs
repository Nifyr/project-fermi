namespace Fe3hRandomizer.Models;

/// <summary>Opaque fixed_act_data.bin representation with characterized class animation-set fields.</summary>
public sealed record ActDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_act_data.bin";
    public const int ExpectedLength = 172_732;
}
