namespace Fe3hRandomizer.Models;
public sealed record PresentDataDocument(string SourcePath, byte[] Bytes){public const string ExpectedFileName="fixed_presentdata.bin";public const int ExpectedLength=6_180;}
