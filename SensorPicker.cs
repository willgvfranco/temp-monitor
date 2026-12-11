using LibreHardwareMonitor.Hardware;

namespace TempMonitor;

/// <summary>Sensor selection rules, kept apart from the UI so they can be unit tested.</summary>
public static class SensorPicker
{
    public static readonly HardwareType[] Cpu = [HardwareType.Cpu];

    // Dedicated GPUs first, so a laptop with NVIDIA/AMD + integrated graphics shows the dedicated one.
    public static readonly HardwareType[] Gpus = [HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel];

    /// <summary>
    /// Finds a sensor by name, trying each hardware type in order. With <paramref name="fallbackMax"/>,
    /// when no name matches it takes the hottest sensor of that kind (covers chips with unknown names).
    /// </summary>
    public static ISensor? Pick(IEnumerable<IHardware> hardware, HardwareType[] types, SensorType sensorType, bool fallbackMax, params string[] names)
    {
        foreach (var type in types)
        {
            var sensors = hardware.Where(h => h.HardwareType == type)
                .SelectMany(h => h.Sensors.Concat(h.SubHardware.SelectMany(s => s.Sensors)))
                .Where(s => s.SensorType == sensorType && s.Value.HasValue)
                // Without the PawnIO driver, CPU power reads as a fake 0 W: treat it as missing.
                .Where(s => sensorType != SensorType.Power || s.Value > 0)
                // Intel's "Distance to TjMax" is a margin, not a temperature.
                .Where(s => !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var name in names)
            {
                var hit = sensors.FirstOrDefault(s => s.Name == name);
                if (hit != null) return hit;
            }
            if (fallbackMax && sensors.Count > 0)
                return sensors.MaxBy(s => s.Value);
        }
        return null;
    }
}
