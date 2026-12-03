namespace Fe3hRandomizer.Models;

/// <summary>Opaque class-data representation until individual class fields are characterized by fixture tests.</summary>
public sealed record ClassDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_classdata.bin";
    public const int ExpectedLength = 23_812;
}
