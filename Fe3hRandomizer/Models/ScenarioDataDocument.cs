namespace Fe3hRandomizer.Models;
public sealed record ScenarioDataDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_scenario.bin";
    public const int ExpectedLength = 4_784;
}
