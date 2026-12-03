namespace Fe3hRandomizer.Models;
public sealed record GroupWorkDataDocument(string SourcePath, byte[] Bytes) { public const string ExpectedFileName="fixed_groupworkdata.bin"; public const int ExpectedLength=4_432; }
