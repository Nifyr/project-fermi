namespace Fe3hRandomizer.Models;

/// <summary>Characterized fixed_lobby_common.bin payload containing recruitment requirements.</summary>
public sealed record LobbyCommonDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_lobby_common.bin";
    public const int ExpectedLength = 44_616;
}
