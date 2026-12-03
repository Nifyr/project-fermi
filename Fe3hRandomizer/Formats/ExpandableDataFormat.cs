using System.Buffers.Binary;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

/// <summary>
/// Parser for the common expandable data-file container used by patch4/nx/data files.
/// A file starts with a table count, followed by (offset, length) uint32 directory entries.
/// Each table has a 64-byte header whose offsets 4 and 8 contain its entry count and entry length.
/// </summary>
public sealed class ExpandableDataFormat
{
    public const int FileHeaderLength = 4;
    public const int DirectoryEntryLength = 8;

    public ValidationResult Validate(ReadOnlySpan<byte> bytes)
    {
        try { ReadTables(bytes); return ValidationResult.Success; }
        catch (InvalidDataException exception) { return new([new(DiagnosticSeverity.Error, "EXPAND001", exception.Message)]); }
    }

    public IReadOnlyList<ExpandableTable> ReadTables(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < FileHeaderLength) throw new InvalidDataException("Expandable data is missing its table-count header.");
        var tableCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        var directoryLength = checked((long)tableCount * DirectoryEntryLength);
        if (directoryLength > bytes.Length - FileHeaderLength) throw new InvalidDataException("Expandable data's table directory extends beyond the file.");
        if (tableCount > int.MaxValue) throw new InvalidDataException("Expandable data has too many tables to represent safely.");

        var tables = new ExpandableTable[(int)tableCount];
        for (var index = 0; index < tables.Length; index++)
        {
            var directoryOffset = FileHeaderLength + (index * DirectoryEntryLength);
            var tableOffset = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(directoryOffset, 4));
            var tableLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(directoryOffset + 4, 4));
            var tableEnd = (long)tableOffset + tableLength;
            if (tableOffset < FileHeaderLength + directoryLength || tableLength < ExpandableTable.HeaderLength || tableEnd > bytes.Length)
                throw new InvalidDataException($"Expandable table {index} has invalid bounds.");

            var header = bytes.Slice((int)tableOffset, ExpandableTable.HeaderLength);
            var entryCount = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));
            var entryLength = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(8, 4));
            var entriesLength = (long)entryCount * entryLength;
            if (entriesLength > tableLength - ExpandableTable.HeaderLength)
                throw new InvalidDataException($"Expandable table {index}'s entries exceed its declared table length.");
            tables[index] = new(index, tableOffset, tableLength, entryCount, entryLength);
        }
        return tables;
    }

    /// <summary>Reads one table without requiring unrelated tables to be characterized.</summary>
    public ExpandableTable ReadTable(ReadOnlySpan<byte> bytes, int index)
    {
        if (bytes.Length < FileHeaderLength) throw new InvalidDataException("Expandable data is missing its table-count header.");
        var tableCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        if (index < 0 || (uint)index >= tableCount) throw new ArgumentOutOfRangeException(nameof(index));
        var directoryLength = checked((long)tableCount * DirectoryEntryLength);
        if (directoryLength > bytes.Length - FileHeaderLength) throw new InvalidDataException("Expandable data's table directory extends beyond the file.");
        var directoryOffset = FileHeaderLength + checked(index * DirectoryEntryLength);
        var tableOffset = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(directoryOffset, 4));
        var tableLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(directoryOffset + 4, 4));
        var tableEnd = (long)tableOffset + tableLength;
        if (tableOffset < FileHeaderLength + directoryLength || tableLength < ExpandableTable.HeaderLength || tableEnd > bytes.Length)
            throw new InvalidDataException($"Expandable table {index} has invalid bounds.");
        var header = bytes.Slice((int)tableOffset, ExpandableTable.HeaderLength);
        var entryCount = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));
        var entryLength = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(8, 4));
        if ((long)entryCount * entryLength > tableLength - ExpandableTable.HeaderLength)
            throw new InvalidDataException($"Expandable table {index}'s entries exceed its declared table length.");
        return new(index, tableOffset, tableLength, entryCount, entryLength);
    }

    public ValidationResult ValidateTable(ReadOnlySpan<byte> bytes, int index, uint expectedEntryCount, uint expectedEntryLength)
    {
        try
        {
            var table = ReadTable(bytes, index);
            return table.EntryCount == expectedEntryCount && table.EntryLength == expectedEntryLength
                ? ValidationResult.Success
                : new([new(DiagnosticSeverity.Error, "EXPAND002", $"Expandable table {index} has {table.EntryCount} entries of {table.EntryLength} bytes; expected {expectedEntryCount} entries of {expectedEntryLength} bytes.")]);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentOutOfRangeException)
        {
            return new([new(DiagnosticSeverity.Error, "EXPAND001", exception.Message)]);
        }
    }

    internal ValidationResult ValidateTables(ReadOnlySpan<byte> bytes, ReadOnlySpan<ExpandableTableShape> tables,
        ValidationResult? documentValidation = null)
    {
        if (documentValidation is { IsValid: false }) return documentValidation;
        var diagnostics = new List<Diagnostic>(documentValidation?.Diagnostics ?? []);
        foreach (var table in tables)
            diagnostics.AddRange(ValidateTable(bytes, table.Index, table.EntryCount, table.EntryLength).Diagnostics);
        return new(diagnostics);
    }

    public ReadOnlySpan<byte> GetEntry(ReadOnlySpan<byte> bytes, ExpandableTable table, uint entryIndex)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (entryIndex >= table.EntryCount) throw new ArgumentOutOfRangeException(nameof(entryIndex));
        var offset = checked(table.EntriesOffset + ((long)entryIndex * table.EntryLength));
        return bytes.Slice(checked((int)offset), checked((int)table.EntryLength));
    }
}

internal readonly record struct ExpandableTableShape(int Index, uint EntryCount, uint EntryLength);
