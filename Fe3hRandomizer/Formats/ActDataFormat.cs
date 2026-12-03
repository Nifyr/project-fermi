using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

public sealed class ActDataFormat
{
    public const int ClassBaseAnimationOffset = 2_784;
    public const int ClassBaseAnimationRecordLength = 10;
    public const int ClassBaseAnimationRecordCount = 35;
    public const int ClassAnimationSetOffset = 4_216;
    public const int ClassAnimationSetRecordLength = 2;
    public const int ClassAnimationSetRecordCount = 100;

    public ValidationResult Validate(ActDataDocument document)
    {
        if (document.Bytes.Length != ActDataDocument.ExpectedLength)
            return new([new Diagnostic(DiagnosticSeverity.Error, "ACT001", $"Invalid fixed_act_data.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {ActDataDocument.ExpectedLength:N0} bytes.")]);
        return AnimationSetPosition(ClassAnimationSetRecordCount - 1, 1) < document.Bytes.Length
            && ClassBaseAnimationPosition(ClassBaseAnimationRecordCount - 1, ClassBaseAnimationRecordLength - 1) < document.Bytes.Length
            ? ValidationResult.Success
            : new([new Diagnostic(DiagnosticSeverity.Error, "ACT002", "The characterized class animation-set table does not fit inside this file version.")]);
    }

    public static int AnimationSetPosition(int classIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(classIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(fieldOffset);
        if (classIndex >= ClassAnimationSetRecordCount || fieldOffset >= ClassAnimationSetRecordLength) throw new ArgumentOutOfRangeException();
        return ClassAnimationSetOffset + classIndex * ClassAnimationSetRecordLength + fieldOffset;
    }

    public static int ClassBaseAnimationPosition(int entryIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(fieldOffset);
        if (entryIndex >= ClassBaseAnimationRecordCount || fieldOffset >= ClassBaseAnimationRecordLength) throw new ArgumentOutOfRangeException();
        return ClassBaseAnimationOffset + entryIndex * ClassBaseAnimationRecordLength + fieldOffset;
    }
}
