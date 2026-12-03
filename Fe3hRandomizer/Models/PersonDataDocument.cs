namespace Fe3hRandomizer.Models;

/// <summary>Opaque initial representation; every byte is preserved until field-level support is characterized by tests.</summary>
public sealed record PersonDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_persondata.bin";
    public const int ExpectedLength = 139_456;
}
