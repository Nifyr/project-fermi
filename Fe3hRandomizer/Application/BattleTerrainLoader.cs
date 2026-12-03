using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed class BattleTerrainLoader(ExportFileLoader files)
{
    private const int FirstTerrainIndex = 365;
    private const int TerrainIdOffset = 32;
    private readonly Dictionary<ulong, ushort[]> grids = new();
    private byte[]? scenarioData;
    private ushort[]? terrainMasks;

    public async Task<MapBattlePlacementRules?> LoadAsync(ulong mapIndex, ClassDataDocument classes)
    {
        if (mapIndex is < 83 or > 253 || (mapIndex - 83) % 2 != 0) return null;
        var data0 = await files.ReadData0Async();
        if (data0.Length / Data0Format.EntryLength <= FirstTerrainIndex) return null;

        if (scenarioData is null)
        {
            var scenario = await files.LoadAsync(GameFileId.ScenarioData);
            if (!new ScenarioDataFormat().ValidateScenarioTable(new(scenario.SourceDescription, scenario.Bytes)).IsValid)
                throw new InvalidDataException("The scenario table could not be used to find battle terrain grids.");
            scenarioData = scenario.Bytes;
        }

        var scenarioIndex = (int)(mapIndex - 83) / 2;
        var position = ScenarioDataFormat.TableOffset + scenarioIndex * ScenarioDataFormat.RecordLength;
        var terrainIndex = (ulong)(FirstTerrainIndex + scenarioData[position + TerrainIdOffset]);
        if (terrainIndex >= (ulong)(data0.Length / Data0Format.EntryLength)) return null;
        if (!grids.TryGetValue(terrainIndex, out var grid))
        {
            var terrain = await files.LoadAsync(new GameFileDescriptor(GameFileId.BattleTerrain, terrainIndex, string.Empty));
            if (terrain.Bytes.Length == 0) return null;
            terrainMasks ??= BattleTerrainFormat.ReadMovementMasks((await files.LoadAsync(GameFileId.StageData)).Bytes);
            grid = BattleTerrainFormat.ReadGrid(terrain.Bytes, terrainMasks);
            grids.Add(terrainIndex, grid);
        }

        return new(grid, classes, runtimeClasses: scenarioIndex >= 61);
    }
}
