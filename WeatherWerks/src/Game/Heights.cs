using System;
using Vintagestory.API.Common;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>The height of the land as the map generator made it, from what the game keeps for every chunk: no trees and no houses. Where the chunk is not loaded the coarse map steps in.</summary>
    sealed class Heights : IHeights
    {
        readonly IBlockAccessor blocks; readonly ILand coarse; readonly int sea;
        public Heights(IBlockAccessor blocks, ILand coarse, int sea) { this.blocks = blocks; this.coarse = coarse; this.sea = sea; }
        public double Top(int x, int z, out bool sure)
        {
            if (blocks.GetMapChunk(x, z)?.WorldGenTerrainHeightMap is { Length: 1024 } map) { int sum = 0; for (int i = 4; i < 32; i += 8) for (int j = 4; j < 32; j += 8) sum += map[j * 32 + i]; sure = true; return Math.Max(0, sum / 16.0 + 1 - sea); }
            sure = false; if (coarse == null) return double.NaN; coarse.At(x * 32 + 16, z * 32 + 16, out double top, out _); return Math.Max(0, top);
        }
    }
}
