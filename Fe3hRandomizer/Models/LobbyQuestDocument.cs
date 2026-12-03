namespace Fe3hRandomizer.Models;

/// <summary>Characterized fixed_lobby_quest.bin payload containing quest reward records.</summary>
public sealed record LobbyQuestDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_lobby_quest.bin";
    public const int ExpectedLength = 8_672;
}
