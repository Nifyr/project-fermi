namespace Fe3hRandomizer.Models;

/// <summary>Characterized fixed_lobby_activity.bin payload for monastery activity rewards.</summary>
public sealed record LobbyActivityDocument(string SourcePath, byte[] Bytes)
{
    public const string ExpectedFileName = "fixed_lobby_activity.bin";
    public const int ExpectedLength = 16_504;
}
