using System;
using System.Reflection;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace WeatherWerks
{
    /// <summary>
    /// Tells Atlas Core what air a ship is in: the pressure and the water vapour of this place. What that does to lift and drag is worked out there. Without Atlas Core, or with one that does not ask yet, nothing happens.
    /// There is one place to put the answer for server and player, which share a process when somebody plays alone. The world that asks says which side it is.
    /// </summary>
    public static class Flying
    {
        static readonly System.Func<IWorldAccessor, Vec3d, (double SeaPressure, double Vapour)> mine = Here; static readonly object gate = new(); static FieldInfo place; static int users;
        /// <summary>Atlas Core asks here.</summary>
        public static bool Asked => place != null;

        public static void In(ICoreAPI api)
        {
            lock (gate)
            {
                users++; if (place != null) return; var field = api.ModLoader.GetModSystem("AtlasCore.AtlasPhysicsModSystem")?.GetType().Assembly.GetType("AtlasCore.Api.AtlasAir")?.GetField("Local", BindingFlags.Public | BindingFlags.Static);
                if (field == null || !field.FieldType.IsInstanceOfType(mine) || field.GetValue(null) != null) return; field.SetValue(null, mine); place = field;
            }
        }
        public static void Out() { lock (gate) { if (--users > 0) return; users = 0; if (place != null && ReferenceEquals(place.GetValue(null), mine)) place.SetValue(null, null); place = null; } }

        static (double, double) Here(IWorldAccessor world, Vec3d at) { if ((world.Side == EnumAppSide.Client ? Weather.Client : Weather.Server) is not { } w) return (101325, 0); w.Air(at.X, at.Y, at.Z, out double sea, out double vapour); return (sea, vapour); }
    }
}
