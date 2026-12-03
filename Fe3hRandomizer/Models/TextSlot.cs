namespace Fe3hRandomizer.Models;

internal class TextSlot(string text)
{
    public string OriginalText { get; } = text;
    public string Text { get; set; } = text;
    public bool IsChanged => Text != OriginalText;
}
